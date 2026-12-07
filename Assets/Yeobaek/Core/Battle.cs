using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    public sealed partial class Battle
    {
        public readonly Rules Rules;
        public readonly Unit Player;
        public readonly Statistics Stats = new Statistics();
        public readonly List<string> Collection, Loadout, Augments = new List<string>(), Logs = new List<string>();
        public readonly List<BattleEvent> Events = new List<BattleEvent>();
        public readonly List<Enemy> Enemies = new List<Enemy>();
        public readonly Dictionary<Cell, string> Map = new Dictionary<Cell, string>();
        public readonly HashSet<string> Used = new HashSet<string>();
        public readonly List<string> Choices = new List<string>();
        public int[] Dice { get; private set; } = Array.Empty<int>();
        public int StageIndex { get; private set; }
        public int Turn { get; private set; }
        public Phase Phase { get; private set; }
        public string RewardType { get; private set; }
        public IEnumerable<Enemy> Alive => Enemies.Where(e => e.Hp > 0);
        public Stage Stage => Rules.stages[StageIndex];
        public int AdjustmentsLeft { get; private set; }
        public string FlipRestriction
        {
            get
            {
                if (flipsThisTurn >= Math.Max(1, Rules.tactics.flipsPerTurn)) return "이번 턴 양면 전환 완료";
                if (lastFlip != int.MinValue && lastFlip < Turn && Turn - lastFlip <= Math.Max(0, Rules.tactics.flipCooldown))
                    return "이전 턴에 전환하여 현재 사용 불가";
                return "";
            }
        }

        public string ReverseBlocker => FoeAt(Player.At.Reverse) != null ? "반대 면에 적 존재" :
            Blocked(Player.At.Reverse) ? "반대 면에 장애물 존재" : "";

        private uint seed;
        private readonly Func<int> injectedDie;
        private readonly Queue<string> rewards = new Queue<string>();
        private int lastFlip = int.MinValue, flipsThisTurn, activeEnemy = -1;
        private Dictionary<int, Cell> reserved;
        private HashSet<int> trackerFallback;
        private bool first, switched, momentum, bleed, counter, tearUsed, foldRewarded;
        private readonly Dictionary<string, int> turnUses = new Dictionary<string, int>();
        private readonly Dictionary<string, int> battleUses = new Dictionary<string, int>();

        public bool UsedUp(string id)
        {
            var card = Rules.Card(id);
            return TurnUsesExhausted(card) ||
                card.usesPerBattle > 0 && CountUses(battleUses, id) >= card.usesPerBattle;
        }

        private bool TurnUsesExhausted(Card card)
        {
            int limit = card.id == "move" && Rules.tactics.freeMove ? 1 : card.usesPerTurn;
            return limit > 0 && CountUses(turnUses, card.id) >= limit;
        }

        public bool CanAdjustDie(int index, int direction)
        {
            if (Phase != Phase.Battle || AdjustmentsLeft == 0 || index < 0 || index >= Dice.Length ||
                Dice[index] == 0 || (direction != -1 && direction != 1)) return false;
            int adjusted = Dice[index] + direction * Rules.tactics.AdjustmentStep;
            return adjusted >= 1 && adjusted <= 6;
        }

        public bool AdjustDie(int index, int direction)
        {
            if (!CanAdjustDie(index, direction)) return false;
            int before = Dice[index];
            Dice[index] += direction * Rules.tactics.AdjustmentStep;
            AdjustmentsLeft--;
            Log($"주사위 보정 · {before} → {Dice[index]}.");
            return true;
        }

        private static int CountUses(Dictionary<string, int> uses, string id)
            => uses.TryGetValue(id, out int count) ? count : 0;

        public Battle(Rules rules, uint? seed = null, Func<int> injectedDie = null)
        {
            Rules = rules;
            this.seed = seed ?? unchecked((uint)DateTime.UtcNow.Ticks);
            this.injectedDie = injectedDie;
            Player = new Unit { At = new Cell(0, 2, 4), Hp = rules.playerHp, Max = rules.playerHp };
            Collection = rules.starter.ToList();
            Loadout = rules.starter.ToList();
        }

        private double Random()
        {
            seed = unchecked(1664525u * seed + 1013904223u);
            return seed / 4294967296d;
        }

        private int Roll()
        {
            int die = injectedDie == null ? 1 + (int)(Random() * 6) : injectedDie();
            if (die < 1 || die > 6) throw new InvalidOperationException("주사위는 1~6이어야 합니다.");
            return die;
        }

        public bool Has(string id) => Augments.Contains(id);
        private int Value(string id) => Rules.Augment(id).value;
        private void Log(string message) => Logs.Add(message);
        private void Emit(string kind, Cell? at = null, int amount = 0, string detail = null, Cell? from = null, Cell[] tiles = null)
            => Events.Add(new BattleEvent { Kind = kind, At = at, Amount = amount, Detail = detail, From = from, Tiles = tiles });

        private void Aug(string id, string detail)
        {
            Log($"[증강] {Rules.Augment(id).name} · {detail}");
            Emit("augment", detail: id);
        }

        public Enemy Spawn(string kind, Cell at, int id)
        {
            var type = Rules.Enemy(kind);
            return new Enemy { At = at, Home = at, Id = id, Type = type, Max = type.hp, Hp = type.hp, Shield = type.shield };
        }

        public void StartStage(int index = 0)
        {
            if (Stats.Start == default) Stats.Start = DateTime.UtcNow;
            StageIndex = index;
            Turn = 0;
            Phase = Phase.Battle;
            Events.Clear();
            Map.Clear();
            battleUses.Clear();
            lastFlip = int.MinValue;
            Player.At = Stage.start;
            Player.Shield = 0;
            foreach (var tile in Stage.map) Map[tile.at] = tile.id;
            Enemies.Clear();
            Enemies.AddRange(Stage.foes.Select((foe, id) => Spawn(foe.kind, foe.at, id)));
            Log($"[PAGE {index + 1:00}] {Stage.name} 시작.");
            if (Enemies.Any(e => e.Boss)) Emit("boss", Enemies.First(e => e.Boss).At);
            BeginTurn();
        }

        private void BeginTurn()
        {
            reserved = null;
            activeEnemy = -1;
            trackerFallback = null;
            Turn++;
            Stats.Turns++;
            Used.Clear();
            turnUses.Clear();
            AdjustmentsLeft = Rules.tactics.AdjustmentLimit;
            flipsThisTurn = 0;
            tearUsed = foldRewarded = false;
            first = true;
            switched = momentum = bleed = counter = false;
            foreach (var enemy in Alive)
            {
                enemy.Done = false;
                if (enemy.Boss) enemy.Intent = MakePlan(enemy.At, attack: BossAttack(enemy));
            }

            int count = Rules.dicePerTurn + (Has("extra") ? Value("extra") : 0) +
                (Turn == 1 && Has("chance") ? Value("chance") : 0);
            Dice = Enumerable.Range(0, count).Select(_ => Roll()).ToArray();
            Log($"[TURN {Turn:00}] 주사위 {string.Join(", ", Dice)}을 굴렸습니다.");
            AdjustDie("luck", 1);
            AdjustDie("gold", 5);
            if (Has("extra")) Aug("extra", $"주사위 {Value("extra")}개 추가");
            if (Turn == 1 && Has("chance")) Aug("chance", $"주사위 {Value("chance")}개 추가");
            if (Has("safe")) { Aug("safe", $"보호막 +{Value("safe")}"); GainShield(Value("safe")); }
            Emit("roll");
        }

        private void AdjustDie(string id, int from)
        {
            int index = Array.IndexOf(Dice, from);
            if (!Has(id) || index < 0) return;
            Dice[index] = Value(id);
            Aug(id, $"{from} → {Dice[index]}");
        }

        public void InjectDice(params int[] dice)
        {
            if (Phase != Phase.Battle || dice.Any(n => n < 0 || n > 6))
                throw new InvalidOperationException("플레이어 턴에 유효한 주사위만 주입할 수 있습니다.");
            Dice = (int[])dice.Clone();
        }

        public void SetAugment(string id, bool add)
        {
            if (Rules.Augment(id) == null || Has(id) == add) return;
            if (add) Augments.Add(id);
            else Augments.Remove(id);
            if (id != "thick") return;
            int delta = add ? Value(id) : -Value(id);
            Player.Max += delta;
            Player.Hp = Math.Max(1, Math.Min(Player.Max, Player.Hp + delta));
            Player.Shield = Math.Min(Player.Shield, Player.Max);
        }

        private void GainShield(int amount)
        {
            int gain = Math.Min(amount, Player.Max - Player.Shield);
            if (gain == 0) return;
            Player.Shield += gain;
            Stats.Shield += gain;
            Log($"보호막 {gain} 획득. 현재 {Player.Shield}.");
            Emit("shield", Player.At, gain);
        }

        private void Heal(int amount)
        {
            int gain = Math.Min(amount, Player.Max - Player.Hp);
            if (gain == 0) return;
            Player.Hp += gain;
            Log($"체력 {gain} 회복.");
            Emit("heal", Player.At, gain);
        }

        private bool CheckResult()
        {
            if (Player.Hp <= 0)
            {
                Phase = Phase.Lost;
                Stats.End = DateTime.UtcNow;
                Log("[패배] 기록이 여기서 끝났습니다.");
                return true;
            }
            if (Alive.Any()) return false;
            if (Has("recovery")) { Aug("recovery", $"체력 +{Value("recovery")}"); Heal(Value("recovery")); }
            Log("[승리] 이 페이지의 모든 적을 처치했습니다.");
            Emit("clear", Player.At);
            if (StageIndex == Rules.stages.Length - 1)
            {
                Phase = Phase.Won;
                Stats.End = DateTime.UtcNow;
            }
            else
            {
                rewards.Clear();
                foreach (string reward in Stage.rewards) rewards.Enqueue(reward);
                NextReward();
            }
            return true;
        }

        private void NextReward()
        {
            Choices.Clear();
            while (rewards.Count > 0)
            {
                RewardType = rewards.Dequeue();
                bool card = RewardType == "card";
                if (!card && Augments.Count >= Rules.augmentLimit) continue;
                var pool = (card ? Rules.cards.Select(c => c.id) : Rules.augments.Select(a => a.id))
                    .Except(card ? Collection : Augments).ToList();
                if (pool.Count == 0) continue;
                if (card && StageIndex == 0)
                {
                    foreach (var group in Rules.openingRewards)
                    {
                        var candidates = group.cards.Where(pool.Contains).ToArray();
                        if (candidates.Length == 0) continue;
                        string id = candidates[(int)(Random() * candidates.Length)];
                        Choices.Add(id);
                        pool.Remove(id);
                    }
                }
                while (Choices.Count < 3 && pool.Count > 0)
                {
                    int i = (int)(Random() * pool.Count);
                    Choices.Add(pool[i]);
                    pool.RemoveAt(i);
                }
                Phase = Phase.Reward;
                return;
            }
            RewardType = null;
            Phase = Phase.Loadout;
        }

        public bool ChooseReward(string id)
        {
            if (Phase != Phase.Reward || !Choices.Contains(id)) return false;
            if (RewardType == "card")
            {
                Collection.Add(id);
                if (Loadout.Count < Rules.loadoutLimit) Loadout.Add(id);
                Log($"[보상] {Rules.Card(id).name} 획득.");
            }
            else
            {
                SetAugment(id, true);
                Log($"[보상] {Rules.Augment(id).name} 획득.");
            }
            NextReward();
            return true;
        }

        public string LoadoutError()
        {
            if (Loadout.Count > Rules.loadoutLimit || Loadout.Distinct().Count() != Loadout.Count || Loadout.Except(Collection).Any())
                return $"보유 카드 중 중복 없이 {Rules.loadoutLimit}장까지 장착하세요.";
            var cards = Loadout.Select(Rules.Card).ToArray();
            if (!cards.Any(c => c.type == "move" && c.condition == "any") ||
                !cards.Any(c => c.type == "attack" && c.condition == "any") || !cards.Any(c => c.cross))
                return "모든 눈금을 받는 이동·공격 카드와 양면 전환 카드를 각각 한 장 이상 장착하세요.";
            return "";
        }

        public bool ToggleCard(string id)
        {
            if (Phase != Phase.Loadout || !Collection.Contains(id)) return false;
            if (Loadout.Remove(id)) return true;
            if (Loadout.Count == Rules.loadoutLimit) return false;
            Loadout.Add(id);
            return true;
        }

        public bool NextStage()
        {
            if (Phase != Phase.Loadout || LoadoutError().Length > 0) return false;
            StartStage(StageIndex + 1);
            return true;
        }
    }
}
