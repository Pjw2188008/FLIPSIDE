using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    // 전투 설정과 실행 중인 상태, UI에 전달할 결과의 공통 자료형을 정의한다.

    /// <summary>판정 좌표는 0부터 시작하고 화면 표시는 1부터 시작한다. Reverse는 좌표를 유지하고 면만 바꾼다.</summary>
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

    /// <summary>카드의 이름과 독립적으로 실제 실행할 행동을 구분한다.</summary>
    public enum CardAction { Move, Attack, Guard, Flip, Heal, Reroll, Adjust, Invert, Erase }

    /// <summary>주사위의 강화 조건이다. 기본 사용 가능 여부는 별도로 검사한다.</summary>
    public enum DieCondition { Any, AtLeast, AtMost, Exact, Odd, Even }

    /// <summary>피해 보너스의 계산 방식을 구분한다.</summary>
    public enum DamageBoost { Fixed, DieFace, HalfDieFace }

    /// <summary>조건을 만족했을 때 증가할 효과의 종류다.</summary>
    public enum EffectBonus { Distance, Damage, Shield, Heal, Push, Counter, ExtraRoll, Adjust, ExtraTarget, Range }

    /// <summary>카드의 기본 수치와 강화 조건을 정의한다. 사용 횟수는 각 아군이 따로 기록한다.</summary>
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

    /// <summary>이름이나 설명을 번역해도 효과를 찾을 수 있도록 발동 규칙을 식별한다.</summary>
    public enum AugmentEffect
    {
        None, AttackDamage, HighDieDamage, FirstAttack, LowHpDamage, MaxHealth, GuardShield, StartShield,
        VictoryHeal, MoveDistance, LowDieMove, MoveShield, AfterMoveDamage, FreeFlip, AfterFlipDamage,
        FlipShield, CrossDamage, LuckShift, GoldShift, FirstTurnDie, PeriodicDie
    }

    /// <summary>증강의 발동 기준과 효과 크기를 보관한다.</summary>
    [Serializable]
    public class Augment
    {
        public string id, name, description;
        public AugmentEffect effect;
        public int value, threshold;
        public int echoDamage, crossAssistDamage, crossAssistRange;
        public int attackShield;

        // 보상 추첨과 화면의 유형 표시가 같은 발동 조건을 기준으로 분류한다.
        public string Category => effect switch
        {
            AugmentEffect.AttackDamage or AugmentEffect.HighDieDamage or AugmentEffect.FirstAttack
                or AugmentEffect.LowHpDamage => "공격 증강",
            AugmentEffect.MaxHealth or AugmentEffect.GuardShield or AugmentEffect.StartShield
                or AugmentEffect.VictoryHeal => "생존 증강",
            AugmentEffect.MoveDistance or AugmentEffect.LowDieMove or AugmentEffect.MoveShield
                or AugmentEffect.AfterMoveDamage => "이동 증강",
            AugmentEffect.FreeFlip or AugmentEffect.AfterFlipDamage or AugmentEffect.FlipShield
                or AugmentEffect.CrossDamage => "양면 증강",
            AugmentEffect.LuckShift or AugmentEffect.GoldShift or AugmentEffect.FirstTurnDie
                or AugmentEffect.PeriodicDie => "주사위 증강",
            _ => "패시브 증강"
        };
    }

    /// <summary>지형 종류별 이름과 기호, 효과 수치다.</summary>
    [Serializable] public class Terrain { public string id, name, description, mark; public int value; }

    /// <summary>같은 종류의 적이 공유하는 능력치와 이동·공격 방식이다.</summary>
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

    /// <summary>배치 기준점과 랜덤 배치를 허용할 반경이다.</summary>
    [Serializable] public class Placement
    {
        public const int DefaultLayoutRadius = 3;
        public string kind;
        public Cell at;
        public int layoutRadius = DefaultLayoutRadius;
    }

    /// <summary>특정 좌표에 설치할 지형의 ID다.</summary>
    [Serializable] public class Tile { public string id; public Cell at; }

    /// <summary>보스가 봉인할 수 있는 행동을 구분한다.</summary>
    public enum BossActionLock { None, Flip, Guard }

    /// <summary>공격 범위와 피해, 봉인 등 한 패턴의 설정을 묶는다.</summary>
    [Serializable] public class BossPattern
    {
        public string id, name, shape, description;
        public string frontShape, backShape;
        public int targetCount, drain, attackBonus;
        public int damage, radius = 1, center = 3, backCenter = 3;
        public BossActionLock actionLock;
        public bool interruptOnBothFaces, opensFoldPassages;
    }

    /// <summary>같은 카드 보상 묶음에 속하는 후보 ID 목록이다.</summary>
    [Serializable] public class RewardGroup { public string label; public string[] cards; }

    /// <summary>양면에서 같은 좌표를 쓰는 연결 지점과 보호막 수치다.</summary>
    [Serializable] public sealed class PageLink { public int x, y, shield = 3; }

    /// <summary>한 차례에 소환할 적의 종류와 좌표다.</summary>
    [Serializable] public sealed class BossWave { public Placement[] foes = Array.Empty<Placement>(); }

    /// <summary>한 페이지를 끝내는 조건이다.</summary>
    public enum EncounterGoal { DefeatAll, Survive, Escape }

    /// <summary>지배자의 페이즈별 체력과 명령 순서, 거점 이동 설정이다.</summary>
    [Serializable] public class CommandPhase
    {
        public int maxHp, moveInterval;
        public string[] sequence = Array.Empty<string>();
    }

    /// <summary>전투 한 페이지에 필요한 양면 배치와 목표, 효과, 보상이다.</summary>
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

    /// <summary>영입 전 아군의 기본 체력과 시작 카드 구성이다.</summary>
    [Serializable] public class AllyType
    {
        public string id, name, role, description;
        public int hp;
        public string[] cards;
    }

    /// <summary>여러 전투 페이지를 하나의 스테이지로 묶고 파티와 보스 설정을 공유한다.</summary>
    [Serializable] public class CampaignStage
    {
        public string name;
        public int maxAllies = 2;
        public int diceRollCount, diceKeepCount, flipAttackBonus;
        public Stage[] pages;
        public AllyType[] recruits;
        public BossPattern[] patterns;
    }

    /// <summary>무료 이동과 주사위 보정 등 여러 카드가 공유하는 전술 설정이다.</summary>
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

    /// <summary>한 판에서 사용할 콘텐츠 목록과 ID 조회 함수다.</summary>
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

    /// <summary>현재 입력이 허용되는지 판단할 때 사용하는 진행 상태다.</summary>
    public enum Phase { Title, Battle, Enemy, Reward, Loadout, Won, Lost, Recruit }

    /// <summary>전장에 놓인 아군과 적의 공통 상태다.</summary>
    public class Unit
    {
        public Cell At;
        public int Hp, Max, Shield;
    }

    /// <summary>한 아군의 장착 카드와 사용 기록을 보관해 조작 대상을 바꿔도 상태가 유지된다.</summary>
    public sealed class Ally : Unit
    {
        public int Id;
        public AllyType Type;
        public string Name => Type?.name ?? "주인공";
        public readonly List<string> Collection = new List<string>(), Loadout = new List<string>();
        public readonly HashSet<string> Used = new HashSet<string>();
        internal bool FollowUp;
        internal readonly Dictionary<string, int> TurnUses = new Dictionary<string, int>(), BattleUses = new Dictionary<string, int>();
        internal int LastFlip = int.MinValue, Flips, Counter;
        internal bool Switched, FlipAttackSpent, Momentum, Bleed, TearUsed, FoldRewarded;
    }

    /// <summary>같은 적 종류라도 개별적으로 달라지는 현재 상태를 보관한다.</summary>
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

    /// <summary>결과 화면에 전달할 전투 집계다.</summary>
    public class Statistics
    {
        public DateTime Start, End;
        public int Turns, Kills, Dice, Flips, Dealt, Taken, Shield;
        public readonly Dictionary<string, int> Cards = new Dictionary<string, int>();
    }

    /// <summary>전투에서 발생한 한 가지 변화를 화면과 사운드에 전달한다.</summary>
    public class BattleEvent
    {
        public string Kind, Detail;
        public Cell? At, From;
        public Cell[] Tiles;
        public int Amount;
    }

    /// <summary>적의 턴을 순서대로 재생하기 위한 한 단계다.</summary>
    public class TurnFrame
    {
        public string Kind, Action, Style;
        public Cell? At, From;
        public Cell[] Tiles;
        public Enemy Enemy;
        public int Index, Total;
    }

    /// <summary>플레이어가 선택할 수 있는 후보 하나다. 칸, 범위, 명중 목록 또는 주사위 인덱스를 담는다.</summary>
    public class Target
    {
        public Cell? At;
        public Cell[] Path, Tiles;
        public List<Hit> Hits;
        // 한 공격에서 여러 대상이나 증강이 조건을 만족해도 가장 큰 보호막만 받는다.
        public int AttackShield => Hits == null || Hits.Count == 0 ? 0 : Hits.Max(hit => hit.AttackShield);
        public Cell[] EchoTiles;
        public List<Hit> EchoHits;
        public bool AugmentEcho;
        public bool ExactFinish;
        public Enemy Swap;
        public int Die = -1, Value;
    }

    /// <summary>카드의 예상 수치, 가능한 대상과 실행할 수 없는 사유를 함께 돌려준다.</summary>
    public class ActionPreview
    {
        public Card Card;
        public int Die, MaxDistance, Shield, CardShield, Heal, Damage, Push, Counter, RangeLimit, Rolls, ExtraTargets;
        public bool Pierce, Boosted, FreeMove, FreeFlip;
        public bool Free => FreeMove || FreeFlip;
        public string Reason = "";
        public readonly List<Target> Options = new List<Target>();
        public readonly List<Cell> Range = new List<Cell>(), Blocked = new List<Cell>();
        // 직접 지정된 칸을 먼저 찾고, 없으면 해당 칸을 포함하는 범위 공격 후보를 찾는다.
        public int Match(Cell q)
        {
            int exact = Options.FindIndex(o => o.At == q);
            return exact >= 0 ? exact : Options.FindIndex(o => o.Tiles?.Contains(q) == true);
        }
    }

    /// <summary>적 하나에 대한 피해 내역이다. 보호막 흡수와 체력 손실을 구분한다.</summary>
    public class Hit
    {
        public Enemy Enemy;
        public Cell At;
        public int Base, CardBonus, SituationBonus, FlipBonus, ComboBonus, Weakness, Total, Absorbed, Lost, ShieldBypass;
        public bool Kill => Lost >= Enemy.Hp;
        public readonly List<(string id, int value)> Bonuses = new List<(string, int)>();
        public int AttackShield;
    }

    /// <summary>이동 목적지와 그곳까지의 경로를 연결한다.</summary>
    public class Step
    {
        public Cell At;
        public Cell[] Path;
        public int Distance => Path.Length;
    }

    /// <summary>현재 공격과 이동 후 공격 등 위협 표시를 위한 칸 목록이다.</summary>
    public class Danger
    {
        public Step[] Walk = Array.Empty<Step>(), Charge = Array.Empty<Step>();
        public Cell[] Cross = Array.Empty<Cell>(), Now = Array.Empty<Cell>(), After = Array.Empty<Cell>();
        public bool Piercing;
    }

    /// <summary>적이 공격할 위치와 효과를 담는 내부 자료형이다.</summary>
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

    /// <summary>적이 선택한 행동과 경로를 턴 실행부에 넘긴다.</summary>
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
