using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    // 한 판의 파티, 공용 주사위, 보상과 페이지 진행 상태를 소유한다.
    public sealed partial class Battle
    {
        public readonly Rules Rules;
        public event Action<CampaignCommand> CommandCommitted;
        private void Commit(CampaignCommand command) => CommandCommitted?.Invoke(command);
        public Ally Player { get; private set; }
        public Ally Hero => party[0];
        private readonly List<Ally> party = new List<Ally>();
        public IReadOnlyList<Ally> Party => party;
        public IEnumerable<Ally> LivingAllies => party.Where(a => a.Hp > 0);
        public bool SelectAlly(int id)
        {
            var ally = party.FirstOrDefault(a => a.Id == id);
            if (ally == null || Phase is not (Phase.Battle or Phase.Loadout or Phase.Reward) ||
                (Phase == Phase.Battle && (ally.Hp == 0 || ChoosingReroll))) return false;
            if (Player == ally) return true;
            Player = ally;
            Commit(new CampaignCommand { kind = CampaignCommandKind.SelectAlly, first = id });
            return true;
        }
        public readonly Statistics Stats = new Statistics();
        public List<string> Collection => Player.Collection;
        public List<string> Loadout => Player.Loadout;
        public readonly List<string> Augments = new List<string>(), Logs = new List<string>();
        public readonly List<BattleEvent> Events = new List<BattleEvent>();
        public readonly List<Enemy> Enemies = new List<Enemy>();
        public readonly Dictionary<Cell, string> Map = new Dictionary<Cell, string>();
        public HashSet<string> Used => Player.Used;
        public readonly List<string> Choices = new List<string>();
        public int[] Dice { get; private set; } = Array.Empty<int>();
        private int[] rolledDice = Array.Empty<int>();
        public IReadOnlyList<int> RolledDice => rolledDice;
        public int DiceToKeep { get; private set; }
        public bool DraftPending => rolledDice.Length > 0;
        public bool CanPlay => Phase == Phase.Battle && !DraftPending && !ChoosingReroll;

        // 같은 눈금도 슬롯이 다르면 별개다. 후보의 원래 순서를 유지한 채 선택한 슬롯만 남긴다.
        public bool ConfirmDice(IEnumerable<int> selected)
        {
            if (Phase != Phase.Battle || !DraftPending || selected == null) return false;
            int[] indices = selected.OrderBy(i => i).ToArray();
            if (indices.Length != DiceToKeep || indices.Distinct().Count() != indices.Length ||
                indices.Any(i => i < 0 || i >= rolledDice.Length)) return false;
            Dice = indices.Select(i => rolledDice[i]).ToArray();
            if (GrantsDraftAdjustment(Dice)) AdjustmentsLeft = TurnAdjustmentLimit = Rules.tactics.AdjustmentLimit + 1;
            rolledDice = Array.Empty<int>();
            Commit(new CampaignCommand { kind = CampaignCommandKind.Draft, indices = indices });
            return true;
        }

        public int StageIndex { get; private set; }
        public int Turn { get; private set; }
        public Phase Phase { get; private set; }
        public string RewardType { get; private set; }
        public IEnumerable<Enemy> Alive => Enemies.Where(e => e.Hp > 0);
        public CampaignStage Chapter
        {
            get
            {
                int index = StageIndex - Rules.stages.Length;
                foreach (var chapter in Rules.chapters ?? Array.Empty<CampaignStage>())
                {
                    if (index < 0) break;
                    if (index < chapter.pages.Length) return chapter;
                    index -= chapter.pages.Length;
                }
                return null;
            }
        }
        public int ChapterNumber => Chapter == null ? 1 : Array.IndexOf(Rules.chapters, Chapter) + 2;
        public int PageNumber => Chapter == null ? StageIndex + 1 :
            StageIndex - Rules.stages.Length - Rules.chapters.Take(ChapterNumber - 2).Sum(c => c.pages.Length) + 1;
        public int PageCount => Chapter?.pages.Length ?? Rules.stages.Length;
        public Stage Stage => Chapter == null ? Rules.stages[StageIndex] : Chapter.pages[PageNumber - 1];
        private CampaignStage NextChapter => (Rules.chapters ?? Array.Empty<CampaignStage>()).ElementAtOrDefault(ChapterNumber - 1);
        public IReadOnlyList<AllyType> Recruits => NextChapter?.recruits ?? Array.Empty<AllyType>();
        public bool CanFreeMove => Rules.tactics.freeMove && Rules.Card("move") != null && !UsedUp("move");
        public bool TacticalPlay { get; }
        public int TurnAdjustmentLimit { get; private set; }
        public bool GrantsDraftAdjustment(IEnumerable<int> faces) => TacticalPlay && Rules.tactics.AdjustmentLimit > 0 &&
            faces.Any(n => n is 1 or 2) && faces.Any(n => n >= 5);

        // 보상 이동·방어·회복·전환 카드를 강화하면 해당 유닛만 기본 공격을 한 번 더 쓸 수 있다.
        public bool EnablesFollowUp(Card card) => TacticalPlay && !Rules.starter.Contains(card.id) &&
            card.action is CardAction.Move or CardAction.Guard or CardAction.Heal or CardAction.Flip;
        // 기본 공격이 없는 동료는 장착 순서상 첫 공격 카드로 연계한다.
        public string FollowUpCard(Ally ally) => ally.Loadout.Contains("attack") ? "attack" :
            ally.Loadout.FirstOrDefault(id => Rules.Card(id).action == CardAction.Attack);
        public bool FollowUpReady => Player.FollowUp && FollowUpCard(Player) is string id &&
            CountUses(turnUses, id) > 0 && !UsedUp(id);

        public int AdjustmentsLeft { get; private set; }
        public string FlipRestriction => FlipRestrictionFor(Player);
        private string FlipRestrictionFor(Ally ally)
        {
            if (BossBlocks(BossActionLock.Flip, ally.At.side)) return "이번 턴 이 면에서는 양면 전환이 봉인됐습니다.";
            if (ally.Flips >= Math.Max(1, Rules.tactics.flipsPerTurn)) return "이번 턴 양면 전환 완료";
            if (ally.LastFlip != int.MinValue && ally.LastFlip < Turn && Turn - ally.LastFlip <= Math.Max(0, Rules.tactics.flipCooldown))
                return "이전 턴에 전환하여 현재 사용 불가";
            return "";
        }
        public bool CanFlip(Ally ally) => ally.Hp > 0 && FlipRestrictionFor(ally).Length == 0 && Free(ally.At.Reverse);

        public string ReverseBlocker => AllyAt(Player.At.Reverse) != null ? "반대 면에 아군 존재" :
            FoeAt(Player.At.Reverse) != null ? "반대 면에 적 존재" :
            Blocked(Player.At.Reverse) || MapPreventsEntry(Player.At.Reverse) ? "반대 면에 장애물 존재" : "";

        private uint seed;
        private readonly uint encounterSeed;
        private readonly bool varyEncounters;
        private readonly Func<int> injectedDie;
        private readonly Queue<string> rewards = new Queue<string>();
        private readonly HashSet<string> lastCards = new HashSet<string>(), lastAugments = new HashSet<string>();
        // 획득 여부와 별개로 이번 원정에서 실제로 제시한 횟수를 기록한다.
        private readonly Dictionary<string, int> cardOffers = new Dictionary<string, int>(), augmentOffers = new Dictionary<string, int>();
        private int lastFlip { get => Player.LastFlip; set => Player.LastFlip = value; }
        private int flipsThisTurn { get => Player.Flips; set => Player.Flips = value; }
        private int activeEnemy = -1;
        private Dictionary<int, Cell> reserved;
        private HashSet<int> trackerFallback;
        private bool first, cardFlipUsed;
        private bool switched { get => Player.Switched; set => Player.Switched = value; }
        private bool momentum { get => Player.Momentum; set => Player.Momentum = value; }
        private bool bleed { get => Player.Bleed; set => Player.Bleed = value; }
        private bool tearUsed { get => Player.TearUsed; set => Player.TearUsed = value; }
        private bool foldRewarded { get => Player.FoldRewarded; set => Player.FoldRewarded = value; }
        private int counterDamage { get => Player.Counter; set => Player.Counter = value; }
        private int rerollIndex = -1;
        private readonly List<int> rerollOptions = new List<int>();
        private readonly HashSet<AugmentEffect> usedShifts = new HashSet<AugmentEffect>();
        public IReadOnlyList<int> RerollOptions => rerollOptions;
        public bool ChoosingReroll => rerollIndex >= 0;
        public bool EvadeFlip { get; private set; }
        public bool CanFreeFlip => !cardFlipUsed && (EvadeFlip || Value(AugmentEffect.FreeFlip) > 0);
        private Dictionary<string, int> turnUses => Player.TurnUses;
        private Dictionary<string, int> battleUses => Player.BattleUses;

        public bool UsedUp(string id, Ally ally = null)
        {
            ally ??= Player;
            var card = Rules.Card(id);
            return TurnUsesExhausted(card, ally) ||
                card.usesPerBattle > 0 && CountUses(ally.BattleUses, id) >= card.usesPerBattle;
        }

        private bool TurnUsesExhausted(Card card, Ally ally = null)
        {
            int limit = card.id == "move" && Rules.tactics.freeMove || card.action == CardAction.Reroll && card.usesPerTurn <= 0 ? 1 : card.usesPerTurn;
            ally ??= Player;
            if (limit > 0 && ally.FollowUp && card.id == FollowUpCard(ally)) limit++;
            return limit > 0 && CountUses(ally.TurnUses, card.id) >= limit;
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
            Commit(new CampaignCommand { kind = CampaignCommandKind.Adjust, first = index, second = direction });
            return true;
        }

        private static int CountUses(Dictionary<string, int> uses, string id)
            => uses.TryGetValue(id, out int count) ? count : 0;

        public Battle(Rules rules, uint? seed = null, Func<int> injectedDie = null, bool varyEncounters = false, bool tacticalPlay = true, bool bossCombo = true, bool exactFinish = true, bool bookmarks = true)
        {
            TacticalPlay = tacticalPlay;
            BossComboEnabled = tacticalPlay && bossCombo;
            ExactFinishEnabled = tacticalPlay && exactFinish;
            BookmarksEnabled = tacticalPlay && bookmarks;
            Rules = rules;
            this.seed = seed ?? unchecked((uint)DateTime.UtcNow.Ticks);
            encounterSeed = this.seed;
            this.varyEncounters = varyEncounters;
            this.injectedDie = injectedDie;
            Player = new Ally { Id = -1, At = new Cell(0, 2, 4), Hp = rules.playerHp, Max = rules.playerHp };
            Player.Collection.AddRange(rules.starter);
            Player.Loadout.AddRange(rules.starter);
            party.Add(Player);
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

        // 페이지의 시작 좌표와 배치를 준비한 다음 첫 턴의 예고와 주사위를 만든다.
        public void StartStage(int index = 0)
        {
            if (Stats.Start == default) Stats.Start = DateTime.UtcNow;
            // 보상과 장착을 끝내고 바로 다음 보스 페이지에 진입할 때만 이월한다.
            var carried = Phase == Phase.Loadout && index == StageIndex + 1 ? CollectedBookmark : Bookmark.None;
            StageIndex = index;
            EvadeFlip = false;
            Turn = 0;
            separatedRounds = 0;
            pursuer = null;
            Phase = Phase.Battle;
            Events.Clear();
            Map.Clear();
            ResetMapEffect();
            plannedSummons.Clear();
            LinkedSides = 0;
            Player = Hero;
            foreach (var tile in Stage.map.Where(t => Contains(t.at))) Map[tile.at] = tile.id;
            var foes = Stage.foes.Where(f => Contains(f.at)).ToArray();
            var starts = new[] { Stage.start }.Concat(Stage.allyStarts ?? Array.Empty<Cell>()).ToArray();
            if (varyEncounters) foes = VaryEncounter(foes, starts);
            Enemies.Clear();
            Enemies.AddRange(foes.Select((foe, id) => Spawn(foe.kind, foe.at, id)));
            var occupied = new HashSet<Cell>();
            for (int i = 0; i < party.Count; i++)
            {
                var ally = party[i];
                ally.BattleUses.Clear();
                ally.LastFlip = int.MinValue;
                ally.Shield = 0;
                if (ally.Hp <= 0) ally.Hp = Math.Max(1, ally.Max * Rules.revivalPercent / 100);
                var at = starts.ElementAtOrDefault(i);
                bool Available(Cell q) => Contains(q) && !occupied.Contains(q) && !Blocked(q) && FoeAt(q) == null;
                ally.At = i < starts.Length && Available(at) ? at :
                    BoardCells(Stage.start.side).Concat(BoardCells(Stage.start.Reverse.side)).First(Available);
                occupied.Add(ally.At);
            }
            twinPattern = 0;
            ResetMapEffect(Stage.mapEffect, Stage.secondEffect);
            ResetCommand();
            Log($"[PAGE {index + 1:00}] {Stage.name} 시작.");
            if (Enemies.Any(e => e.Boss)) Emit("boss", Enemies.First(e => e.Boss).At);
            BossBookmark = Enemies.Any(e => e.Boss) ? carried : Bookmark.None;
            BeginTurn();
            PrepareBookmarks();
        }

        // 아군별 사용 기록과 파티 공용 보정 횟수를 각각 초기화한다.
        private void BeginTurn()
        {
            reserved = null;
            activeEnemy = -1;
            trackerFallback = null;
            Turn++;
            ComboSide = null;
            comboSpent = false;
            ForecastMapEffect();
            ForecastSummons();
            PreparePursuit();
            Stats.Turns++;
            foreach (var ally in party)
            {
                ally.Used.Clear();
                ally.FollowUp = false;
                ally.TurnUses.Clear();
                ally.Flips = ally.Counter = 0;
                ally.TearUsed = ally.FoldRewarded = ally.Switched = ally.FlipAttackSpent = ally.Momentum = ally.Bleed = false;
            }
            AdjustmentsLeft = TurnAdjustmentLimit = Rules.tactics.AdjustmentLimit;
            first = true;
            cardFlipUsed = false;
            rerollIndex = -1;
            rerollOptions.Clear();
            usedShifts.Clear();
            foreach (var enemy in Alive)
            {
                enemy.Done = false;
                if (enemy.MirrorBoss)
                    enemy.Intent = MakePlan(enemy.At, attack: enemy.Type.sharedBoss ? SharedBossAttack(enemy) : BossAttack(enemy));
            }
            PrepareTwinAttacks();
            ForecastCommand();

            var periodic = Effect(AugmentEffect.PeriodicDie);
            int extra = periodic != null && Turn % Math.Max(1, periodic.threshold) == 0 ? periodic.value : 0;
            int chance = Turn == 1 ? Value(AugmentEffect.FirstTurnDie) : 0;
            int bonus = extra + chance;
            int additional = Math.Max(0, LivingAllies.Count() - 1);
            int baseRoll = Chapter?.diceRollCount > 0 ? Chapter.diceRollCount : Rules.diceRollCount + additional * Rules.extraRollPerAlly;
            int baseKeep = Chapter?.diceKeepCount > 0 ? Chapter.diceKeepCount : Rules.dicePerTurn + additional * Rules.extraKeepPerAlly;
            int rolled = Math.Max(1, baseRoll + bonus * Math.Max(0, Rules.extraDiceRolled));
            int keep = Math.Max(1, Math.Min(rolled, baseKeep + bonus * Math.Max(0, Rules.extraDiceKept)));
            if (BookmarkActive)
            {
                if (BossBookmark == Bookmark.Dice) keep = Math.Min(rolled, keep + 1);
                if (BossBookmark == Bookmark.Mend)
                    foreach (var ally in LivingAllies) Heal(BookmarkHeal, ally);
                if (BossBookmark == Bookmark.Guard)
                    foreach (var ally in LivingAllies) GainShield(BookmarkShield, ally);
            }
            OpenDraft(Enumerable.Range(0, rolled).Select(_ => Roll()).ToArray(), keep);
            Log($"[TURN {Turn:00}] 주사위 {string.Join(", ", RolledDice)}을 굴렸습니다.");
            if (extra > 0) Aug(periodic.id, "주사위 선택 확장");
            if (chance > 0) Aug(Effect(AugmentEffect.FirstTurnDie).id, "주사위 선택 확장");
            if (Effect(AugmentEffect.StartShield) is Augment safe)
            {
                Aug(safe.id, $"보호막 +{safe.value}");
                foreach (var ally in LivingAllies) GainShield(safe.value, ally);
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
            Commit(new CampaignCommand { kind = CampaignCommandKind.Shift, first = index, second = (int)effect });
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
            Commit(new CampaignCommand { kind = CampaignCommandKind.Reroll, first = option });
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
            foreach (var ally in party)
            {
                ally.Max += delta;
                if (ally.Hp > 0) ally.Hp = Math.Max(1, Math.Min(ally.Max, ally.Hp + delta));
                ally.Shield = Math.Min(ally.Shield, ally.Max);
            }
        }

        private void GainShield(int amount, Ally ally = null)
        {
            ally ??= Player;
            int gain = Math.Min(amount, ally.Max - ally.Shield);
            if (gain == 0) return;
            ally.Shield += gain;
            Stats.Shield += gain;
            Log($"보호막 {gain} 획득. 현재 {ally.Shield}.");
            Emit("shield", ally.At, gain);
        }

        private void Heal(int amount, Ally ally = null)
        {
            ally ??= Player;
            int gain = Math.Min(amount, ally.Max - ally.Hp);
            if (gain == 0) return;
            ally.Hp += gain;
            Log($"체력 {gain} 회복.");
            Emit("heal", ally.At, gain);
        }

        // 조작 중인 유닛의 생존과 파티 전체의 패배를 구분해 다음 상태를 결정한다.
        private bool CheckResult(bool completedRound = false, bool forceWin = false)
        {
            var survivor = LivingAllies.FirstOrDefault();
            if (survivor == null)
            {
                ResetMapEffect();
                Phase = Phase.Lost;
                Stats.End = DateTime.UtcNow;
                Log("[패배] 기록이 여기서 끝났습니다.");
                return true;
            }
            if (Player.Hp <= 0) Player = survivor;
            DismissSummons();
            if (!forceWin && !EncounterComplete(completedRound)) return false;
            ResetMapEffect();
            if (Effect(AugmentEffect.VictoryHeal) is Augment recovery)
            {
                Aug(recovery.id, $"체력 +{recovery.value}");
                foreach (var ally in LivingAllies) Heal(recovery.value, ally);
            }
            Log("[승리] 전투 목표를 달성했습니다.");
            Emit("clear", Player.At);
            if (PageNumber == PageCount && NextChapter == null)
            {
                Phase = Phase.Won;
                Stats.End = DateTime.UtcNow;
            }
            else if (PageNumber == PageCount && party.Count < NextChapter.maxAllies && Recruits.Any(r => party.All(a => a.Type?.id != r.id)))
                Phase = Phase.Recruit;
            else
            {
                rewards.Clear();
                foreach (string reward in Stage.rewards) rewards.Enqueue(reward);
                NextReward();
            }
            return true;
        }

        // 원래 뽑힌 조합은 유지하고 중복되는 슬롯만 바꾼다. 추가 추첨은 다음 턴 주사위에 영향을 주지 않는다.
        private void DiversifyRewards(List<string> pool, bool card, HashSet<string> previous, Dictionary<string, int> offers)
        {
            string Category(string id) => card ? Rules.Card(id).type : Rules.Augment(id).Category;
            bool Owned(string id) => party.Any(a => a.Collection.Contains(id));
            int Seen(string id) => offers.TryGetValue(id, out int count) ? count : 0;
            var draw = new Random(unchecked((int)seed));
            for (int i = 0; i < Choices.Count && pool.Count > 0; i++)
            {
                var current = Choices[i];
                var others = Choices.Where(id => id != current).ToArray();
                bool restricted = card && others.Any(Owned);
                var types = others.Select(Category).ToHashSet();
                // 기존 제약을 지킨 뒤 새 후보 두 장을 우선한다. 한 자리는 놓친 보상이 다시 나올 수 있다.
                int allowance = others.Any(id => Seen(id) > 0) ? 0 : 1;
                (bool, bool, bool, int) Penalty(string id) =>
                    (previous.Contains(id), restricted && Owned(id), types.Contains(Category(id)),
                        Math.Max(0, Seen(id) - allowance));
                var penalty = Penalty(current);
                if (penalty == default) continue;
                var best = pool.GroupBy(Penalty).OrderBy(group => group.Key).First();
                if (best.Key.CompareTo(penalty) >= 0) continue;
                string replacement = best.ElementAt(draw.Next(best.Count()));
                Choices[i] = replacement;
                pool.Remove(replacement);
                pool.Add(current);
            }
        }

        // 대기 중인 보상을 순서대로 꺼낸다. 카드와 증강이 함께 있는 페이지도 이 경로를 쓴다.
        private void NextReward()
        {
            Choices.Clear();
            while (rewards.Count > 0)
            {
                RewardType = rewards.Dequeue();
                bool card = RewardType == "card";
                if (!card && Augments.Count >= Rules.augmentLimit) continue;
                var pool = (card ? Rules.cards.Select(c => c.id) : Rules.augments.Select(a => a.id))
                    .Where(id => card ? party.Any(a => !a.Collection.Contains(id)) : !Augments.Contains(id)).Distinct().ToList();
                if (pool.Count == 0) continue;
                var previous = card ? lastCards : lastAugments;
                if (card && StageIndex == 0)
                {
                    foreach (var group in Rules.openingRewards)
                    {
                        if (Choices.Count == 3) break;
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
                var offers = card ? cardOffers : augmentOffers;
                if (!card || StageIndex != 0) DiversifyRewards(pool, card, previous, offers);
                foreach (string id in Choices)
                    offers[id] = offers.TryGetValue(id, out int count) ? count + 1 : 1;
                previous.Clear();
                previous.UnionWith(Choices);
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
                if (Collection.Contains(id)) return false;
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
            Commit(new CampaignCommand { kind = CampaignCommandKind.Reward, id = id });
            return true;
        }

        public string LoadoutError(Ally ally = null)
        {
            ally ??= Player;
            var Loadout = ally.Loadout;
            var Collection = ally.Collection;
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
            if (!Loadout.Remove(id))
            {
                if (Loadout.Count == Rules.loadoutLimit) return false;
                Loadout.Add(id);
            }
            Commit(new CampaignCommand { kind = CampaignCommandKind.Equip, id = id });
            return true;
        }

        public bool NextStage()
        {
            if (Phase != Phase.Loadout || party.Any(a => LoadoutError(a).Length > 0)) return false;
            StartStage(StageIndex + 1);
            Commit(new CampaignCommand { kind = CampaignCommandKind.NextPage });
            return true;
        }

        public bool Recruit(string id)
        {
            if (Phase != Phase.Recruit || party.Count >= NextChapter.maxAllies || party.Any(a => a.Type?.id == id)) return false;
            var type = Recruits.FirstOrDefault(a => a.id == id);
            if (type == null) return false;
            AddRecruit(type);
            StartStage(StageIndex + 1);
            Commit(new CampaignCommand { kind = CampaignCommandKind.Recruit, id = id });
            return true;
        }

        private void AddRecruit(AllyType type)
        {
            int max = type.hp + Value(AugmentEffect.MaxHealth);
            var ally = new Ally { Id = -party.Count - 1, Type = type, Hp = max, Max = max };
            ally.Collection.AddRange(type.cards.Distinct());
            ally.Loadout.AddRange(ally.Collection.Take(Rules.loadoutLimit));
            party.Add(ally);
        }

#if UNITY_EDITOR
        // 에디터의 스테이지·페이지 번호를 전체 캠페인에서 쓰는 페이지 인덱스로 변환한다.
        public bool StartDeveloperPage(int chapterIndex, int pageIndex, string recruitId)
        {
            if (Phase != Phase.Title || chapterIndex < 0 || pageIndex < 0) return false;
            var chapters = Rules.chapters ?? Array.Empty<CampaignStage>();
            if (chapterIndex > chapters.Length) return false;
            var chapter = chapterIndex == 0 ? null : chapters[chapterIndex - 1];
            if (pageIndex >= (chapter?.pages ?? Rules.stages).Length) return false;
            if (!string.IsNullOrEmpty(recruitId))
            {
                var recruit = Rules.DeveloperRecruits(chapterIndex).FirstOrDefault(a => a.id == recruitId);
                if (recruit == null) return false;
                AddRecruit(recruit);
            }
            int offset = chapterIndex == 0 ? 0 : Rules.stages.Length + chapters.Take(chapterIndex - 1).Sum(c => c.pages.Length);
            StartStage(offset + pageIndex);
            return true;
        }

        public bool ClearDeveloperEncounter()
        {
            if (Phase != Phase.Battle || ChoosingReroll || Stage.goal == EncounterGoal.DefeatAll && !Alive.Any()) return false;
            Events.Clear();
            foreach (var enemy in Alive.ToArray()) HurtEnemy(enemy, enemy.Hp + enemy.Shield, enemy.At, "개발자 도구");
            return CheckResult(forceWin: true);
        }

        public bool RestoreDeveloperHealth()
        {
            if (Phase != Phase.Battle || ChoosingReroll) return false;
            Events.Clear();
            foreach (var ally in LivingAllies) Heal(ally.Max - ally.Hp, ally);
            return true;
        }
#endif
    }
}
