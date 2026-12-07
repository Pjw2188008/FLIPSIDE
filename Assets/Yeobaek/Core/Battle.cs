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
        private int[] rolledDice = Array.Empty<int>();
        public IReadOnlyList<int> RolledDice => rolledDice;
        public int DiceToKeep { get; private set; }
        public bool DraftPending => rolledDice.Length > 0;
        public bool CanPlay => Phase == Phase.Battle && !DraftPending && !ChoosingReroll;

        public bool ConfirmDice(IEnumerable<int> selected)
        {
            if (Phase != Phase.Battle || !DraftPending || selected == null) return false;
            int[] indices = selected.OrderBy(i => i).ToArray();
            if (indices.Length != DiceToKeep || indices.Distinct().Count() != indices.Length ||
                indices.Any(i => i < 0 || i >= rolledDice.Length)) return false;
            Dice = indices.Select(i => rolledDice[i]).ToArray();
            rolledDice = Array.Empty<int>();
            return true;
        }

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
        private bool first, switched, momentum, bleed, tearUsed, foldRewarded, cardFlipUsed;
        private int counterDamage, rerollIndex = -1;
        private readonly List<int> rerollOptions = new List<int>();
        private readonly HashSet<AugmentEffect> usedShifts = new HashSet<AugmentEffect>();
        public IReadOnlyList<int> RerollOptions => rerollOptions;
        public bool ChoosingReroll => rerollIndex >= 0;
        public bool CanFreeFlip => !cardFlipUsed && Value(AugmentEffect.FreeFlip) > 0;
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
            int limit = card.id == "move" && Rules.tactics.freeMove || card.action == CardAction.Reroll && card.usesPerTurn <= 0 ? 1 : card.usesPerTurn;
            return limit > 0 && CountUses(turnUses, card.id) >= limit;
        }

        public bool CanAdjustDie(int index, int direction)
        {
            if (!CanPlay || AdjustmentsLeft == 0 || index < 0 || index >= Dice.Length ||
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
        private Augment Effect(AugmentEffect effect) => Rules.augments.FirstOrDefault(a => a.effect == effect && Has(a.id));
        public bool HasEffect(AugmentEffect effect) => Effect(effect) != null;
        private int Value(AugmentEffect effect) => Effect(effect)?.value ?? 0;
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
            switched = momentum = bleed = cardFlipUsed = false;
            counterDamage = 0;
            rerollIndex = -1;
            rerollOptions.Clear();
            usedShifts.Clear();
            foreach (var enemy in Alive)
            {
                enemy.Done = false;
                if (enemy.Boss) enemy.Intent = MakePlan(enemy.At, attack: BossAttack(enemy));
            }

            var periodic = Effect(AugmentEffect.PeriodicDie);
            int extra = periodic != null && Turn % Math.Max(1, periodic.threshold) == 0 ? periodic.value : 0;
            int chance = Turn == 1 ? Value(AugmentEffect.FirstTurnDie) : 0;
            int bonus = extra + chance;
            int rolled = Math.Max(1, Rules.diceRollCount + bonus * Math.Max(0, Rules.extraDiceRolled));
            int keep = Math.Max(1, Math.Min(rolled, Rules.dicePerTurn + bonus * Math.Max(0, Rules.extraDiceKept)));
            OpenDraft(Enumerable.Range(0, rolled).Select(_ => Roll()).ToArray(), keep);
            Log($"[TURN {Turn:00}] 주사위 {string.Join(", ", RolledDice)}을 굴렸습니다.");
            if (extra > 0) Aug(periodic.id, "주사위 선택 확장");
            if (chance > 0) Aug(Effect(AugmentEffect.FirstTurnDie).id, "주사위 선택 확장");
            if (Effect(AugmentEffect.StartShield) is Augment safe)
            {
                Aug(safe.id, $"보호막 +{safe.value}");
                GainShield(safe.value);
            }
            Emit("roll");
        }

        public bool CanShiftDie(AugmentEffect effect, int index)
        {
            if (!CanPlay || index < 0 || index >= Dice.Length || usedShifts.Contains(effect) ||
                (effect != AugmentEffect.LuckShift && effect != AugmentEffect.GoldShift)) return false;
            var aug = Effect(effect);
            return aug != null && Dice[index] > 0 && Dice[index] == aug.threshold && aug.value >= 1 &&
                aug.value <= 6 && aug.value != aug.threshold;
        }

        public bool ShiftDie(AugmentEffect effect, int index)
        {
            if (!CanShiftDie(effect, index)) return false;
            var aug = Effect(effect);
            Dice[index] = aug.value;
            usedShifts.Add(effect);
            Events.Clear();
            Aug(aug.id, $"{aug.threshold} → {aug.value}");
            return true;
        }

        public bool ShiftAvailable(AugmentEffect effect) => HasEffect(effect) && !usedShifts.Contains(effect);

        public bool ChooseReroll(int option)
        {
            if (Phase != Phase.Battle || !ChoosingReroll || option < 0 || option >= rerollOptions.Count) return false;
            Dice[rerollIndex] = rerollOptions[option];
            rerollIndex = -1;
            rerollOptions.Clear();
            Events.Clear();
            Emit("roll");
            return true;
        }

        private void OpenDraft(int[] values, int keep)
        {
            rolledDice = values;
            DiceToKeep = keep;
            Dice = Array.Empty<int>();
        }

        public void InjectPracticeDraft(int keep, params int[] values)
        {
            if (Phase != Phase.Battle || !DraftPending || keep < 1 || keep > values.Length || values.Any(n => n < 1 || n > 6))
                throw new InvalidOperationException("선택 중 유효한 주사위만 주입할 수 있습니다.");
            OpenDraft((int[])values.Clone(), keep);
        }

        public void InjectDice(params int[] dice)
        {
            if (Phase != Phase.Battle || dice.Any(n => n < 0 || n > 6))
                throw new InvalidOperationException("플레이어 턴에 유효한 주사위만 주입할 수 있습니다.");
            rolledDice = Array.Empty<int>();
            Dice = (int[])dice.Clone();
        }

        public void SetAugment(string id, bool add)
        {
            if (Rules.Augment(id) == null || Has(id) == add) return;
            if (add) Augments.Add(id);
            else Augments.Remove(id);
            var augment = Rules.Augment(id);
            if (augment.effect != AugmentEffect.MaxHealth) return;
            int delta = add ? augment.value : -augment.value;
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
            if (Effect(AugmentEffect.VictoryHeal) is Augment recovery)
            {
                Aug(recovery.id, $"체력 +{recovery.value}");
                Heal(recovery.value);
            }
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
            if (!cards.Any(c => c.action == CardAction.Move) ||
                !cards.Any(c => c.action == CardAction.Attack) || !cards.Any(c => c.Cross))
                return "이동·공격·양면 전환 카드를 각각 한 장 이상 장착하세요.";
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
