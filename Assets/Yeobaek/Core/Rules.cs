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
        public Cell Offset(int dx, int dy, int n = 1) => new Cell(side, x + dx * n, y + dy * n);
        public int Distance(Cell other) => Math.Abs(x - other.x) + Math.Abs(y - other.y);
        public bool Equals(Cell other) => side == other.side && x == other.x && y == other.y;
        public override bool Equals(object other) => other is Cell cell && Equals(cell);
        public override int GetHashCode() => HashCode.Combine(side, x, y);
        public static bool operator ==(Cell a, Cell b) => a.Equals(b);
        public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
        public string Key => $"{side}:{x}:{y}";
        public static string SideName(int side) => side == 0 ? "앞면" : "뒷면";
        public override string ToString() => $"{SideName(side)} ({x + 1}, {y + 1})";
    }

    public enum CardAction { Move, Attack, Guard, Flip, Heal, Reroll, Adjust, Invert, Erase }
    public enum DieCondition { Any, AtLeast, AtMost, Exact, Odd, Even }
    public enum DamageBoost { Fixed, DieFace, HalfDieFace }
    public enum EffectBonus { Distance, Damage, Shield, Heal, Push, Counter, ExtraRoll, Adjust, ExtraTarget, Range }

    [Serializable]
    public class Card
    {
        public string id, name, type, description;
        public CardAction action;
        public DieCondition boostCondition;
        public int boostFace;
        public EffectBonus boostEffect;
        public int boostValue;
        public DamageBoost damageBoost;
        public int distance, damage, range, shield, heal, push, counterDamage, adjust;
        public int pierceDamage, pierceBoost, lowHpBonus, afterFlipBonus;
        public int precisionMaxFace, shieldBypass, echoFace, echoDamage;
        public DamageBoost pierceDamageBoost;
        public int usesPerTurn = 1, usesPerBattle;
        public bool Cross => action == CardAction.Flip;

        public int BonusDamage(int die, bool pierce)
        {
            if (!pierce && boostEffect != EffectBonus.Damage) return 0;
            return (pierce ? pierceDamageBoost : damageBoost) switch
            {
                DamageBoost.DieFace => die,
                DamageBoost.HalfDieFace => (die + 1) / 2,
                _ => pierce ? pierceBoost : boostValue
            };
        }

        public bool BoostedBy(int die, bool pierce = false) => BoostedBy(die, (boostCondition, boostFace), pierce);

        internal bool BoostedBy(int die, (DieCondition kind, int face) condition, bool pierce)
            => die >= 1 && die <= 6 && (pierce ? pierceDamageBoost != DamageBoost.Fixed || pierceBoost > 0 :
            boostEffect == EffectBonus.Damage && damageBoost != DamageBoost.Fixed || boostValue > 0) && (condition.kind switch
        {
            DieCondition.AtLeast => die >= condition.face,
            DieCondition.AtMost => die <= condition.face,
            DieCondition.Exact => die == condition.face,
            DieCondition.Odd => die % 2 == 1,
            DieCondition.Even => die % 2 == 0,
            _ => true
        });
    }

    public enum AugmentEffect
    {
        None, AttackDamage, HighDieDamage, FirstAttack, LowHpDamage, MaxHealth, GuardShield, StartShield,
        VictoryHeal, MoveDistance, LowDieMove, MoveShield, AfterMoveDamage, FreeFlip, AfterFlipDamage,
        FlipShield, CrossDamage, LuckShift, GoldShift, FirstTurnDie, PeriodicDie
    }

    [Serializable]
    public class Augment
    {
        public string id, name, description;
        public AugmentEffect effect;
        public int value, threshold;
        public int echoDamage, crossAssistDamage, crossAssistRange;
    }

    [Serializable] public class Terrain { public string id, name, description, mark; public int value; }
    [Serializable]
    public class EnemyType
    {
        public string id, name, pattern, ai, description;
        public int hp, damage, movement, range, shield, charge, sweep, pulse, push, stormExposureBonus;
        public int supportShield, supportRange;
        public bool crossMovement, crossAttack, sharedBoss, preferPressureEcho;
        public string Ai => string.IsNullOrEmpty(ai) ? id : ai;
        public bool CanCross => string.IsNullOrEmpty(ai) ? id is "ghost" or "tracker" : crossMovement;
        public bool CanPierce => string.IsNullOrEmpty(ai) ? id is "eye" or "tracker" or "keeper" : crossAttack;
    }
    [Serializable] public class Placement
    {
        public const int DefaultLayoutRadius = 3;
        public string kind;
        public Cell at;
        public int layoutRadius = DefaultLayoutRadius;
    }
    [Serializable] public class Tile { public string id; public Cell at; }
    public enum BossActionLock { None, Flip, Guard }

    [Serializable] public class BossPattern
    {
        public string id, name, shape, description;
        public string frontShape, backShape;
        public int targetCount, drain, attackBonus;
        public int damage, radius = 1, center = 3, backCenter = 3;
        public BossActionLock actionLock;
        public bool interruptOnBothFaces, opensFoldPassages;
    }
    [Serializable] public class RewardGroup { public string label; public string[] cards; }
    [Serializable] public sealed class PageLink { public int x, y, shield = 3; }
    [Serializable] public sealed class BossWave { public Placement[] foes = Array.Empty<Placement>(); }
    public enum EncounterGoal { DefeatAll, Survive, Escape }
    [Serializable] public class CommandPhase
    {
        public int maxHp, moveInterval;
        public string[] sequence = Array.Empty<string>();
    }

    [Serializable] public class Stage
    {
        public string name, subtitle;
        public int width = 7, height = 7;
        public Cell start;
        public Cell[] allyStarts;
        public Placement[] foes;
        public Tile[] map;
        public string[] rewards;
        public MapEffectRules mapEffect, secondEffect;
        public Cell[] strongholds = Array.Empty<Cell>();
        public CommandPhase[] commandPhases = Array.Empty<CommandPhase>();
        public PageLink pageLink;
        public int flipAttackBonus;
        public int summonInterval, summonLimit;
        public BossWave[] bossWaves = Array.Empty<BossWave>();
        public EncounterGoal goal;
        public int survivalRounds = 1;
        public Cell escape;
    }

    [Serializable] public class AllyType
    {
        public string id, name, role, description;
        public int hp;
        public string[] cards;
    }

    [Serializable] public class CampaignStage
    {
        public string name;
        public int maxAllies = 2;
        public int diceRollCount, diceKeepCount, flipAttackBonus;
        public Stage[] pages;
        public AllyType[] recruits;
        public BossPattern[] patterns;
    }

    [Serializable]
    public class TacticalRules
    {
        public bool rotateStarterConditions = true;
        public bool freeMove = true;
        public int freeMoveDistance = 2;
        public bool dieAdjustment = true;
        public int adjustmentsPerTurn = 1, adjustmentStep = 1;
        public int flipsPerTurn = 1, flipCooldown = 1;
        public int pursuitDelay = 2;

        public int AdjustmentLimit => dieAdjustment ? Math.Max(0, adjustmentsPerTurn) : 0;
        public int AdjustmentStep => Math.Max(1, Math.Min(5, adjustmentStep));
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
        public CampaignStage[] chapters;
        public int extraRollPerAlly = 2, extraKeepPerAlly = 2;
        public int revivalPercent = 50;
        public string[] starter, bossPhaseOne, bossPhaseTwo;
        public BossPattern[] bossPatterns;
        public RewardGroup[] openingRewards;
        public int bossWeakness, playerHp, dicePerTurn, loadoutLimit, augmentLimit;
        public int diceRollCount = 5, extraDiceRolled = 1, extraDiceKept = 1;
        public int bossPhaseTwoPercent = 50;

        public Card Card(string id) => cards.FirstOrDefault(c => c.id == id);
        public Augment Augment(string id) => augments.FirstOrDefault(a => a.id == id);
        public Terrain Terrain(string id) => terrain.FirstOrDefault(t => t.id == id);
        public EnemyType Enemy(string id) => enemies.First(e => e.id == id);

#if UNITY_EDITOR
        public AllyType[] DeveloperRecruits(int chapterIndex)
        {
            if (chapters == null || chapterIndex < 1 || chapterIndex > chapters.Length ||
                chapters[chapterIndex - 1].maxAllies < 2) return Array.Empty<AllyType>();
            return chapters.Take(chapterIndex).SelectMany(chapter => chapter.recruits ?? Array.Empty<AllyType>())
                .GroupBy(ally => ally.id).Select(group => group.First()).ToArray();
        }
#endif
    }

    public enum Phase { Title, Battle, Enemy, Reward, Loadout, Won, Lost, Recruit }

    public class Unit
    {
        public Cell At;
        public int Hp, Max, Shield;
    }

    public sealed class Ally : Unit
    {
        public int Id;
        public AllyType Type;
        public string Name => Type?.name ?? "주인공";
        public readonly List<string> Collection = new List<string>(), Loadout = new List<string>();
        public readonly HashSet<string> Used = new HashSet<string>();
        internal readonly Dictionary<string, int> TurnUses = new Dictionary<string, int>(), BattleUses = new Dictionary<string, int>();
        internal int LastFlip = int.MinValue, Flips, Counter;
        internal bool Switched, FlipAttackSpent, Momentum, Bleed, TearUsed, FoldRewarded;
    }

    public class Enemy : Unit
    {
        public EnemyType Type;
        public Cell Home;
        public int Id, PatternIndex, BossPhase = 1, GuardExpires, LastRetreat = -1;
        public bool Done;
        internal Plan Intent;
        public int ExposedTurn;
        public bool Summoned;
        public bool MirrorBoss => Type.Ai == "keeper" || Type.sharedBoss;
        public bool Twin => Type.Ai == "twin";
        public bool Commander => Type.Ai == "commander";
        public bool Boss => MirrorBoss || Twin || Commander;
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
        public Cell[] EchoTiles;
        public List<Hit> EchoHits;
        public bool AugmentEcho;
        public Enemy Swap;
        public int Die = -1, Value;
    }

    public class ActionPreview
    {
        public Card Card;
        public int Die, MaxDistance, Shield, CardShield, Heal, Damage, Push, Counter, RangeLimit, Rolls, ExtraTargets;
        public bool Pierce, Boosted, FreeMove, FreeFlip;
        public bool Free => FreeMove || FreeFlip;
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
        public int Base, CardBonus, SituationBonus, FlipBonus, Weakness, Total, Absorbed, Lost, ShieldBypass;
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
        public bool Stain, Resonance;
        public BossPattern Pattern;
        public int LockedSide = -1;
    }

    internal class Plan
    {
        public Cell Origin;
        public Cell[] Path = Array.Empty<Cell>();
        public Cell At => Path.Length > 0 ? Path[Path.Length - 1] : Origin;
        public Attack Attack;
        public int Guard;
        public Enemy GuardTarget;
        public string Movement = "접근";
    }
}
