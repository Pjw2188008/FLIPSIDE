using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    [Serializable]
    public struct Cell : IEquatable<Cell>
    {
        public int side, x, y;
        public Cell(int side, int x, int y) { this.side = side; this.x = x; this.y = y; }
        public Cell Reverse => new Cell(1 - side, x, y);
        public bool Inside => x >= 0 && x < 7 && y >= 0 && y < 7;
        public Cell Offset(int dx, int dy, int n = 1) => new Cell(side, x + dx * n, y + dy * n);
        public int Distance(Cell other) => Math.Abs(x - other.x) + Math.Abs(y - other.y);
        public bool Equals(Cell other) => side == other.side && x == other.x && y == other.y;
        public override bool Equals(object other) => other is Cell cell && Equals(cell);
        public override int GetHashCode() => (side * 7 + y) * 7 + x;
        public static bool operator ==(Cell a, Cell b) => a.Equals(b);
        public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
        public string Key => $"{side}:{x}:{y}";
        public static string SideName(int side) => side == 0 ? "앞면" : "뒷면";
        public override string ToString() => $"{SideName(side)} ({x + 1}, {y + 1})";
    }

    [Serializable]
    public class Card
    {
        public string id, name, type, condition, description;
        // Negative values use the selected die.
        public int distance, damage, range, shield, heal;
        public int finishDamage = 8, counterDamage = 4;
        public bool cross;
        public int usesPerTurn = 1, usesPerBattle;
        public string ConditionName => condition switch
        {
            "low" => "2 이하", "even" => "짝수", "odd" => "홀수", "three" => "3 이상",
            "four" => "4 이상", "five" => "5 이상", "six" => "6", _ => "모든 숫자"
        };
        public bool Accepts(int die) => condition switch
        {
            "low" => die <= 2, "even" => die % 2 == 0, "odd" => die % 2 == 1,
            "three" => die >= 3, "four" => die >= 4, "five" => die >= 5, "six" => die == 6,
            _ => true
        };
        public static int Amount(int value, int die) => value < 0 ? die : value;
    }

    [Serializable] public class Augment { public string id, name, description; public int value; }
    [Serializable] public class Terrain { public string id, name, description, mark; public int value; }
    [Serializable]
    public class EnemyType
    {
        public string id, name, pattern, ai;
        public int hp, damage, movement, range, shield, charge, sweep, pulse;
        public bool crossMovement, crossAttack;
        public string Ai => string.IsNullOrEmpty(ai) ? id : ai;
        public bool CanCross => string.IsNullOrEmpty(ai) ? id is "ghost" or "tracker" : crossMovement;
        public bool CanPierce => string.IsNullOrEmpty(ai) ? id is "eye" or "tracker" or "keeper" : crossAttack;
    }
    [Serializable] public class Placement { public string kind; public Cell at; }
    [Serializable] public class Tile { public string id; public Cell at; }
    [Serializable] public class BossPattern { public string id, name, shape; public int damage, radius = 1, center = 3; }
    [Serializable] public class RewardGroup { public string label; public string[] cards; }
    [Serializable] public class Stage { public string name, subtitle; public Cell start; public Placement[] foes; public Tile[] map; public string[] rewards; }

    [Serializable]
    public class TacticalRules
    {
        public bool freeMove = true;
        public int freeMoveDistance = 2;
        public bool dieAdjustment = true;
        public int adjustmentsPerTurn = 1, adjustmentStep = 1;
        public bool useAttackTable = true, useGuardTable = true;
        public int[] attackByDie = { 3, 3, 4, 4, 5, 5 };
        public int[] guardByDie = { 3, 3, 4, 4, 5, 5 };
        public int flipMinimumDie = 1, flipsPerTurn = 1, flipCooldown = 1;

        public int FlipMinimum => Math.Max(1, Math.Min(6, flipMinimumDie));
        public int AdjustmentLimit => dieAdjustment ? Math.Max(0, adjustmentsPerTurn) : 0;
        public int AdjustmentStep => Math.Max(1, Math.Min(5, adjustmentStep));
        public int Damage(Card card, int die) => card.id == "attack" && useAttackTable
            ? FromTable(attackByDie, die, card.damage) : Card.Amount(card.damage, die);
        public int Shield(Card card, int die) => card.id == "guard" && useGuardTable
            ? FromTable(guardByDie, die, card.shield) : Card.Amount(card.shield, die);

        private static int FromTable(int[] table, int die, int original)
            => table != null && die >= 1 && die <= table.Length ? Math.Max(0, table[die - 1]) : Card.Amount(original, die);
    }

    [Serializable]
    public class Rules
    {
        public TacticalRules tactics = new TacticalRules();
        public Card[] cards;
        public Augment[] augments;
        public Terrain[] terrain;
        public EnemyType[] enemies;
        public Stage[] stages;
        public string[] starter, bossPhaseOne, bossPhaseTwo;
        public BossPattern[] bossPatterns;
        public RewardGroup[] openingRewards;
        public int bossWeakness, playerHp, dicePerTurn, loadoutLimit, augmentLimit;
        public int bossPhaseTwoPercent = 50;

        public Card Card(string id) => cards.FirstOrDefault(c => c.id == id);
        public Augment Augment(string id) => augments.FirstOrDefault(a => a.id == id);
        public Terrain Terrain(string id) => terrain.FirstOrDefault(t => t.id == id);
        public EnemyType Enemy(string id) => enemies.First(e => e.id == id);
    }

    public enum Phase { Title, Battle, Enemy, Reward, Loadout, Won, Lost }

    public class Unit
    {
        public Cell At;
        public int Hp, Max, Shield;
    }

    public class Enemy : Unit
    {
        public EnemyType Type;
        public Cell Home;
        public int Id, PatternIndex, BossPhase = 1, GuardExpires, LastRetreat = -1;
        public bool Done;
        internal Plan Intent;
        public bool Boss => Type.Ai == "keeper";
    }

    public class Statistics
    {
        public DateTime Start, End;
        public int Turns, Kills, Dice, Flips, Dealt, Taken, Shield;
        public readonly Dictionary<string, int> Cards = new Dictionary<string, int>();
    }

    public class BattleEvent
    {
        public string Kind, Detail;
        public Cell? At, From;
        public Cell[] Tiles;
        public int Amount;
    }

    public class TurnFrame
    {
        public string Kind, Action, Style;
        public Cell? At, From;
        public Cell[] Tiles;
        public Enemy Enemy;
        public int Index, Total;
    }

    public class Target
    {
        public Cell? At;
        public Cell[] Path, Tiles;
        public List<Hit> Hits;
        public Enemy Swap;
        public int Die = -1, Value;
    }

    public class ActionPreview
    {
        public Card Card;
        public int Die, MaxDistance, Shield, Heal;
        public bool Pierce, Free, FreeMove;
        public string Reason = "";
        public readonly List<Target> Options = new List<Target>();
        public readonly List<Cell> Range = new List<Cell>(), Blocked = new List<Cell>();
        public int Match(Cell q)
        {
            int exact = Options.FindIndex(o => o.At == q);
            return exact >= 0 ? exact : Options.FindIndex(o => o.Tiles?.Contains(q) == true);
        }
    }

    public class Hit
    {
        public Enemy Enemy;
        public Cell At;
        public int Base, Weakness, Total, Absorbed, Lost;
        public bool Kill => Lost >= Enemy.Hp;
        public readonly List<(string id, int value)> Bonuses = new List<(string, int)>();
    }

    public class Step
    {
        public Cell At;
        public Cell[] Path;
        public int Distance => Path.Length;
    }

    public class Danger
    {
        public Step[] Walk = Array.Empty<Step>(), Charge = Array.Empty<Step>();
        public Cell[] Cross = Array.Empty<Cell>(), Now = Array.Empty<Cell>(), After = Array.Empty<Cell>();
        public bool Piercing;
    }

    internal class Attack
    {
        public string Name, Style;
        public int Damage;
        public Cell[] Tiles;
        public Cell? Target;
    }

    internal class Plan
    {
        public Cell Origin;
        public Cell[] Path = Array.Empty<Cell>();
        public Cell At => Path.Length > 0 ? Path[Path.Length - 1] : Origin;
        public Attack Attack;
        public int Guard;
        public string Movement = "접근";
    }
}
