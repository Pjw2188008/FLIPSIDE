using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    // 카드의 대상 후보와 효과를 계산하고 확정된 행동을 전투에 적용한다.
    public sealed partial class Battle
    {
        public bool AtPageLink => Stage.pageLink != null && Player.At == LinkCell(Player.At.side);
        public bool AtFoldPassage => (Layer(MapEffectKind.Fold) is MapLayer fold && fold.Rules.allies && fold.Rules.foldPassage &&
            fold.Active.Contains(Player.At) && fold.Active.Contains(Player.At.Reverse)) ||
            (TerrainAt(Player.At) == "fold" && TerrainAt(Player.At.Reverse) == "fold" && BossOpensFoldPassages);
        public bool AtPagePassage => AtPageLink || AtFoldPassage || TerrainAt(Player.At) == "tear";

        public string TearError()
        {
            if (!CanPlay || !AtPagePassage) return "찢어진 종이 위에서 사용할 수 있습니다.";
            if (FlipRestriction.Length > 0) return FlipRestriction;
            return tearUsed ? AtPageLink ? "이번 턴에 이미 통로를 사용했습니다." :
                "이번 턴에 이미 찢어진 종이를 통과했습니다." : ReverseBlocker;
        }

        public bool Tear()
        {
            if (TearError().Length > 0) return false;
            Events.Clear();
            tearUsed = true;
            Log(AtPageLink ? "양면 연결점으로 이동했습니다." : AtFoldPassage ? "종이 접힘을 통과했습니다." : "찢어진 종이를 통과했습니다.");
            Flip(Player.At.Reverse);
            VisitPageLink(Player);
            FinishPendingTears();
            if (Stage.goal == EncounterGoal.Escape) CheckResult();
            Commit(new CampaignCommand { kind = CampaignCommandKind.Tear });
            return true;
        }

        private void Flip(Cell to)
        {
            var old = Player.At;
            Player.At = to;
            CollectBookmark();
            Stats.Flips++;
            switched = true;
            lastFlip = Turn;
            flipsThisTurn++;
            Log($"양면 전환 · {old} → {to}.");
            Emit("flip", to, from: old);
            if (!foldRewarded && TerrainAt(old) == "fold")
            {
                foldRewarded = true;
                GainShield(Rules.Terrain("fold").value);
            }
            if (Effect(AugmentEffect.FlipShield) is Augment guard)
            {
                Aug(guard.id, $"보호막 +{guard.value}");
                GainShield(guard.value);
            }
            if (Effect(AugmentEffect.AfterFlipDamage) is Augment ink)
            {
                bleed = true;
                Aug(ink.id, $"다음 공격 피해 +{ink.value}");
            }
        }

        private void HurtPlayer(Ally ally, int amount, string source)
        {
            int absorbed = Math.Min(ally.Shield, amount);
            int lost = Math.Min(ally.Hp, amount - absorbed);
            ally.Shield -= absorbed;
            ally.Hp -= lost;
            Stats.Taken += lost;
            Log($"{source} · 보호막 흡수 {absorbed}, 체력 감소 {lost}.");
            if (absorbed > 0) Emit("absorb", ally.At, absorbed);
            if (lost > 0) Emit("damage", ally.At, lost);
            if (lost > 0 && ally.Hp == 0) Emit("knockout", ally.At, detail: ally.Name);
        }

        private void HurtEnemy(Enemy enemy, int amount, Cell at, string source, bool count = true, int bypass = 0)
        {
            int absorbed = Math.Min(Math.Max(0, enemy.Shield - bypass), amount);
            int lost = Math.Min(enemy.Hp, amount - absorbed);
            enemy.Shield -= absorbed;
            enemy.Hp -= lost;
            if (count && lost > 0 && (enemy.Twin || enemy.Type.sharedBoss) && Phase == Phase.Battle) NoteBossHit(enemy, at);
            if (count) Stats.Dealt += lost;
            Log($"{source} · {enemy.Type.name} 보호막 흡수 {absorbed}, 체력 감소 {lost}.");
            if (absorbed > 0) Emit("absorb", at, absorbed);
            if (lost > 0) Emit("damage", at, lost);
            if (enemy.Hp == 0)
            {
                Stats.Kills++;
                CancelCommandTarget(enemy);
                Log($"{enemy.Type.name} 처치.");
                Emit("erase", at, detail: enemy.Type.id);
            }
        }

        public int FlipAttackBonus => Stage.flipAttackBonus > 0 ? Stage.flipAttackBonus : Math.Max(0, Chapter?.flipAttackBonus ?? 0);
        public int ReadyFlipAttackBonus => switched && !Player.FlipAttackSpent ? FlipAttackBonus : 0;
        // 한 턴에 파티가 한 번만 연계한다. 첫 공격과 마무리는 별개의 행동이어야 한다.
        public bool BossComboEnabled { get; }
        public int? ComboSide { get; private set; }
        private bool comboSpent;
        public const int ComboDamage = 2, FlipComboDamage = 4;
        public bool CanOpenCombo => BossComboEnabled && !comboSpent && !ComboSide.HasValue &&
            Phase == Phase.Battle && ChapterNumber >= 2 && Alive.Any(e => e.Boss);

        private bool BossOnSide(int side) => Alive.Any(e => e.Boss && (e.MirrorBoss || e.At.side == side));

        private void TrackBossCombo(Target target)
        {
            if (target.Hits.Any(h => h.ComboBonus > 0))
            {
                comboSpent = true;
                ComboSide = null;
                return;
            }
            if (!CanOpenCombo) return;
            // 반향과 지형 피해는 제외한다. 지휘관전에서는 반대 면 부하도 기점이 된다.
            foreach (var hit in target.Hits)
            {
                int opposite = 1 - hit.At.side;
                if (hit.Lost <= 0 || !BossOnSide(opposite)) continue;
                ComboSide = opposite;
                break;
            }
        }

        public int KeeperWeakSide => Turn % 2 == 1 ? 0 : 1;

        // 일반 섬멸전 후반에만 적용한다. 소환수가 남은 보스전도 제외한다.
        public int CleanupBonus => TacticalPlay && Phase == Phase.Battle && Stage.goal == EncounterGoal.DefeatAll &&
            Enemies.Count >= 4 && !Enemies.Any(e => e.Boss) && Alive.Count() * 2 <= Enemies.Count ? 2 : 0;

        // 보호막 흡수와 실제 체력 손실을 구분해 미리보기와 피해 적용에 필요한 값을 만든다.
        private Hit PreviewHit(ActionPreview action, Enemy enemy, Cell at)
        {
            bool LowHp(int percent) => enemy.Hp * 100L <= enemy.Max * (long)percent;
            var card = action.Card;
            int basis = action.Pierce ? card.pierceDamage : card.damage;
            int situation = (LowHp(50) ? card.lowHpBonus : 0) + (switched ? card.afterFlipBonus : 0);
            var hit = new Hit { Enemy = enemy, At = at, Base = basis, CardBonus = action.Damage - basis, SituationBonus = situation };
            if (!card.Cross && at.side == Player.At.side) hit.FlipBonus = ReadyFlipAttackBonus;
            if (card.action == CardAction.Attack && enemy.Boss && ComboSide == at.side && Player.At.side == at.side)
                hit.ComboBonus = switched ? FlipComboDamage : ComboDamage;
            void Add(AugmentEffect effect, Func<Augment, bool> applies)
            {
                var augment = Effect(effect);
                if (augment == null || !applies(augment)) return;
                hit.Bonuses.Add((augment.id, augment.value));
                hit.AttackShield = Math.Max(hit.AttackShield, augment.attackShield);
            }
            Add(AugmentEffect.AttackDamage, _ => true);
            Add(AugmentEffect.HighDieDamage, a => action.Die == a.threshold);
            Add(AugmentEffect.FirstAttack, _ => first);
            Add(AugmentEffect.LowHpDamage, a => LowHp(a.threshold));
            if (momentum && Effect(AugmentEffect.AfterMoveDamage) is Augment movingAttack)
            {
                int assist = movingAttack.crossAssistDamage > 0 && LivingAllies.Any(ally => ally != Player &&
                    ally.At.side != at.side && ally.At.Distance(at.Reverse) <= movingAttack.crossAssistRange)
                    ? movingAttack.crossAssistDamage : 0;
                hit.Bonuses.Add((movingAttack.id, movingAttack.value + assist));
            }
            Add(AugmentEffect.AfterFlipDamage, _ => bleed);
            Add(AugmentEffect.CrossDamage, _ => at.side != Player.At.side &&
                (action.Pierce || card.id is "ink" or "pierce" || card.Cross));
            hit.Weakness = enemy.Type.sharedBoss ? CollapseBonus(enemy) :
                enemy.MirrorBoss && at.side == KeeperWeakSide ? Rules.bossWeakness : 0;
            hit.Total = Math.Max(0, action.Damage + situation + hit.FlipBonus + hit.ComboBonus + hit.Bonuses.Sum(b => b.value) + hit.Weakness);
            hit.ShieldBypass = action.Die > 0 && action.Die <= card.precisionMaxFace ? Math.Max(0, card.shieldBypass) : 0;
            hit.Absorbed = Math.Min(Math.Max(0, enemy.Shield - hit.ShieldBypass), hit.Total);
            hit.Lost = Math.Min(enemy.Hp, hit.Total - hit.Absorbed);
            return hit;
        }

        public bool ExactFinishEnabled { get; }

        // 추가 공격 기회는 보상 카드의 연계와 같은 슬롯을 쓴다. 사용한 주사위는 돌려주지 않는다.
        public bool CanExactFinish(Card card) => ExactFinishEnabled && CanPlay && !Player.FollowUp &&
            card.action == CardAction.Attack && card.id == FollowUpCard(Player) &&
            card.usesPerTurn == 1 && !UsedUp(card.id) &&
            (card.usesPerBattle <= 0 || CountUses(battleUses, card.id) + 1 < card.usesPerBattle) &&
            Stage.goal == EncounterGoal.DefeatAll && !Enemies.Any(e => e.Boss) &&
            Alive.Skip(1).Any() && Dice.Count(n => n > 0) >= 2;

        // 보정 횟수를 쓰지 않고 같은 공격 범위에서 정확히 처치할 눈금을 찾는다.
        public int ExactAdjustment(ActionPreview action, Target target, int dieIndex)
        {
            if (!CanExactFinish(action.Card) || target.ExactFinish) return 0;
            for (int direction = -1; direction <= 1; direction += 2)
            {
                if (!CanAdjustDie(dieIndex, direction)) continue;
                int face = Dice[dieIndex] + direction * Rules.tactics.AdjustmentStep;
                var other = CardEffects(action.Card, face, action.Pierce);
                DescribeAttack(other);
                if (other.Options.Any(o => o.At == target.At && o.ExactFinish)) return face;
            }
            return 0;
        }

        // 공격할 수 있는 칸과 각 선택으로 맞는 적을 계산한다. 범위 안의 빈칸과 피해 대상은 다를 수 있다.
        private void DescribeAttack(ActionPreview preview)
        {
            var card = preview.Card;
            var at = Player.At;
            bool canFinish = CanExactFinish(card);
            void Add(Cell[] tiles, Cell target)
            {
                preview.Range.AddRange(tiles);
                var hits = new List<Hit>();
                foreach (var q in tiles)
                {
                    var enemy = FoeAt(q);
                    if (enemy == null) continue;
                    var hit = PreviewHit(preview, enemy, q);
                    int index = hits.FindIndex(h => h.Enemy == enemy);
                    if (index < 0) hits.Add(hit);
                    else if (hit.Total > hits[index].Total) hits[index] = hit;
                }
                var option = new Target { At = target, Tiles = tiles, Hits = hits };
                DescribeEcho(preview, option);
                // Lost는 체력에서 잘리므로 초과 피해는 흡수 후의 원래 피해로 구분한다.
                option.ExactFinish = canFinish && hits.Any(h => h.Total - h.Absorbed == h.Enemy.Hp) &&
                    Alive.Any(e => !hits.Any(h => h.Enemy == e && h.Kill) &&
                        option.EchoHits?.Any(h => h.Enemy == e && h.Kill) != true);
                if (hits.Count > 0 || option.EchoHits?.Count > 0) preview.Options.Add(option);
            }
            if (preview.Pierce)
            {
                preview.Range.Clear();
                foreach (var q in Cross(at.Reverse)) Add(new[] { q }, q);
            }
            else if (card.id == "spin") Add(Around(at).ToArray(), at);
            else if (card.id == "ink") Add(Adjacent(at).Concat(Adjacent(at.Reverse)).ToArray(), at);
            else if (card.id == "slash")
            {
                foreach (var direction in Directions)
                {
                    var route = Line(at, direction, preview.RangeLimit).ToArray();
                    if (route.Length > 0) Add(route, route[0]);
                }
            }
            else if (card.id == "pierce") Add(new[] { at.Reverse }, at.Reverse);
            else
            {
                foreach (var q in BoardCells(at.side))
                    if (at.Distance(q) > 0 && at.Distance(q) <= preview.RangeLimit && ClearRay(at, q)) Add(new[] { q }, q);
                if (HasTerrainAttack)
                    foreach (var q in BoardCells(at.Reverse.side).Where(q => FoldAttack(at, q, preview.RangeLimit, enemy: false) ||
                        TearAttack(at, q, preview.RangeLimit, enemy: false)))
                        Add(new[] { q }, q);
            }
        }

        // 반대 면의 대응 칸과 거기서 맞는 적을 주 공격과 분리해 기록한다.
        private void DescribeEcho(ActionPreview preview, Target target)
        {
            var card = preview.Card;
            var echoes = new Dictionary<Cell, int>();
            var augmentTiles = new HashSet<Cell>();
            if (card.echoDamage > 0 && preview.Die > 0 && preview.Die == card.echoFace)
                foreach (var cell in target.Tiles) echoes[cell.Reverse] = card.echoDamage;
            int augmentDamage = Effect(AugmentEffect.CrossDamage)?.echoDamage ?? 0;
            if (augmentDamage > 0)
                foreach (var hit in target.Hits.Where(hit => hit.At.side != Player.At.side))
                {
                    var cell = hit.At.Reverse;
                    if (!echoes.TryGetValue(cell, out int existing) || augmentDamage > existing)
                    {
                        echoes[cell] = augmentDamage;
                        augmentTiles.Add(cell);
                    }
                }
            if (echoes.Count == 0) return;
            target.EchoTiles = echoes.Keys.Where(q => !Blocked(q) && !MapPreventsEntry(q)).ToArray();
            target.EchoHits = target.EchoTiles.Select(q => (at: q, enemy: FoeAt(q)))
                .Where(entry => entry.enemy != null && target.Hits.All(hit => hit.Enemy != entry.enemy))
                .GroupBy(entry => entry.enemy).Select(group => group.OrderByDescending(entry => echoes[entry.at]).First())
                .Select(entry =>
                {
                    int damage = echoes[entry.at], absorbed = Math.Min(entry.enemy.Shield, damage);
                    return new Hit { Enemy = entry.enemy, At = entry.at, Total = damage, Absorbed = absorbed,
                        Lost = Math.Min(entry.enemy.Hp, damage - absorbed) };
                }).ToList();
            target.AugmentEcho = target.EchoHits.Any(hit => augmentTiles.Contains(hit.At));
        }

        private IEnumerable<Step> MoveOptions(Card card, int distance)
        {
            var at = Player.At;
            if (card.id == "leap")
                return BoardCells(at.side).Where(q => q != at && at.Distance(q) <= distance && Free(q))
                    .Select(q => new Step { At = q, Path = new[] { q } });
            if (card.id == "rush")
                return Directions.SelectMany(d => Line(at, d, distance).TakeWhile(q => Free(q))
                    .Select((q, index) => new Step { At = q, Path = Enumerable.Range(1, index + 1)
                        .Select(n => at.Offset(d.x, d.y, n)).ToArray() }));
            return Points(at, distance).Where(s => card.id != "pursue" || Adjacent(s.At).Any(q => FoeAt(q) != null));
        }

        public int FreeMoveDistance => Math.Max(0, Rules.tactics.freeMoveDistance + Value(AugmentEffect.MoveDistance) +
            (BookmarkActive && BossBookmark == Bookmark.Stride ? BookmarkStride : 0));

        private static readonly (DieCondition kind, int face)[] StarterConditions =
        {
            (DieCondition.AtMost, 2), (DieCondition.Even, 0), (DieCondition.AtLeast, 4), (DieCondition.Odd, 0)
        };

        public (DieCondition kind, int face) BoostCondition(Card card)
        {
            var authored = (kind: card.boostCondition, face: card.boostFace);
            if (!Rules.tactics.rotateStarterConditions || Stats.Turns <= 1 || !Rules.starter.Contains(card.id))
                return authored;
            int start = Array.FindIndex(StarterConditions, rule => rule.kind == authored.kind &&
                (rule.kind is DieCondition.Even or DieCondition.Odd || rule.face == authored.face));
            return StarterConditions[(start + Stats.Turns - 1) % StarterConditions.Length];
        }

        public bool IsBoosted(Card card, int die, bool pierce = false)
            => card.BoostedBy(die, BoostCondition(card), pierce);

        public ActionPreview CardEffects(Card card, int die, bool pierce = false, bool freeMove = false, bool freeFlip = false)
        {
            if (freeMove || freeFlip) die = 0;
            bool boosted = IsBoosted(card, die, pierce);
            int Boost(EffectBonus kind) => boosted && card.boostEffect == kind ? card.boostValue : 0;
            int damageBonus = boosted ? card.BonusDamage(die, pierce) : 0;
            var action = new ActionPreview
            {
                Card = card, Die = die, Pierce = pierce, Boosted = boosted, FreeMove = freeMove, FreeFlip = freeFlip,
                Damage = (pierce ? card.pierceDamage : card.damage) + damageBonus + (card.action == CardAction.Attack ? CleanupBonus : 0),
                Push = card.push + Boost(EffectBonus.Push), Counter = card.counterDamage + Boost(EffectBonus.Counter),
                RangeLimit = card.range + Boost(EffectBonus.Range), Rolls = 1 + Boost(EffectBonus.ExtraRoll),
                ExtraTargets = Boost(EffectBonus.ExtraTarget),
                Heal = Math.Min(Player.Max - Player.Hp, card.heal + Boost(EffectBonus.Heal))
            };
            if (card.action == CardAction.Move)
            {
                var stride = Effect(AugmentEffect.LowDieMove);
                action.MaxDistance = freeMove ? FreeMoveDistance : Math.Max(0, card.distance + Boost(EffectBonus.Distance) +
                    Value(AugmentEffect.MoveDistance) + (card.id == "move" && stride != null && die > 0 && die <= stride.threshold ? stride.value : 0));
            }

            action.CardShield = card.shield + Boost(EffectBonus.Shield);
            if (action.CardShield > 0 && card.type == "guard") action.CardShield += Value(AugmentEffect.GuardShield);
            int totalShield = action.CardShield;
            if (card.action == CardAction.Move) totalShield += Value(AugmentEffect.MoveShield);
            if (card.Cross)
            {
                totalShield += Value(AugmentEffect.FlipShield);
                if (!foldRewarded && TerrainAt(Player.At) == "fold") totalShield += Rules.Terrain("fold").value;
            }
            action.Shield = Math.Min(Player.Max - Player.Shield, totalShield);
            return action;
        }

        // 카드 선택 중에도 반복 호출된다. 실행할 수 없는 조합은 Reason에 사유를 담아 반환한다.
        public ActionPreview Describe(string id, int index, bool pierce = false, bool freeMove = false, bool freeFlip = false)
        {
            var card = Rules.Card(id);
            int die = index >= 0 && index < Dice.Length ? Dice[index] : 0;
            if (card == null || !Loadout.Contains(id)) return new ActionPreview { Card = card, Reason = "장착된 카드를 선택하세요." };
            var preview = CardEffects(card, die, id == "attack" && pierce, freeMove, freeFlip);
            ActionPreview Fail(string reason) { preview.Reason = reason; return preview; }
            var at = Player.At;
            if (preview.Pierce) preview.Range.AddRange(Cross(at.Reverse));
            if (DraftPending) return Fail("이번 턴 주사위를 먼저 확정하세요.");
            if (!CanPlay) return Fail("현재 카드 행동을 실행할 수 없습니다.");
            if (card.action == CardAction.Guard && BossBlocks(BossActionLock.Guard, at.side))
                return Fail("이번 턴 이 면에서는 방어 카드가 봉인됐습니다.");
            if (card.Cross && FlipRestriction.Length > 0) return Fail(FlipRestriction);
            if (UsedUp(id)) return Fail(TurnUsesExhausted(card) ? "이번 턴 사용 한도에 도달했습니다." :
                $"이미 이 전투에서 {card.name} 사용 한도에 도달했습니다.");
            if (id == "flip" && ReverseBlocker.Length > 0)
            {
                preview.Blocked.Add(at.Reverse);
                return Fail(ReverseBlocker);
            }
            if (freeMove && (id != "move" || card.action != CardAction.Move || !CanFreeMove || freeFlip))
                return Fail("무료 이동을 사용할 수 없습니다.");
            if (freeFlip && (!card.Cross || !CanFreeFlip)) return Fail("무료 전환을 사용할 수 없습니다.");
            if (!preview.Free && die == 0) return Fail("미사용 주사위를 선택하세요.");

            switch (card.action)
            {
                case CardAction.Attack:
                    DescribeAttack(preview);
                    break;
                case CardAction.Flip:
                    var reverse = at.Reverse;
                    var enemy = FoeAt(reverse);
                    if (id == "swap")
                    {
                        if (enemy?.Boss != false || MapPreventsEntry(reverse) || MapPreventsEntry(at))
                        {
                            preview.Blocked.Add(reverse);
                            return Fail(MapPreventsEntry(reverse) || MapPreventsEntry(at) ? "반대 면에 장애물 존재" :
                                enemy != null ? "고정형 보스와 교환할 수 없습니다." : "대응 좌표에 교환할 적이 없습니다.");
                        }
                        var hit = preview.Damage > 0 ? new List<Hit> { PreviewHit(preview, enemy, reverse) } : null;
                        preview.Options.Add(new Target { At = reverse, Swap = enemy, Hits = hit });
                    }
                    else
                    {
                        foreach (var q in id == "sideLeap" ? Cross(reverse) : new[] { reverse })
                            if (Free(q)) preview.Options.Add(new Target { At = q });
                            else preview.Blocked.Add(q);
                        if (preview.Options.Count == 0)
                            return Fail($"전환 위치 차단 · {reverse}에 {(enemy != null ? "적" : "장애물")}이 있습니다.");
                    }
                    break;
                case CardAction.Move:
                    preview.Options.AddRange(MoveOptions(card, preview.MaxDistance)
                        .Select(step => new Target { At = step.At, Path = step.Path }));
                    break;
                case CardAction.Adjust:
                case CardAction.Invert:
                    int increase = card.adjust + (preview.Boosted && card.boostEffect == EffectBonus.Adjust ? card.boostValue : 0);
                    for (int i = 0; i < Dice.Length; i++)
                    {
                        if (i == index || Dice[i] == 0) continue;
                        int value = card.action == CardAction.Invert ? 7 - Dice[i] : Math.Max(1, Math.Min(6, Dice[i] + increase));
                        if (value != Dice[i]) preview.Options.Add(new Target { Die = i, Value = value });
                    }
                    break;
                case CardAction.Erase:
                    preview.Options.AddRange(BoardCells(at.side).Where(q => at.Distance(q) <= preview.RangeLimit &&
                        (TerrainAt(q) is "linked" or "erasable") && ClearRay(at, q)).Select(q => new Target { At = q }));
                    break;
                default:
                    preview.Options.Add(new Target());
                    break;
            }
            return preview.Options.Count == 0 ? Fail("현재 사용할 수 있는 대상이 없습니다.") : preview;
        }

        // 표시 이후 전투 상태가 달라질 수 있어 실행 직전에 후보와 추가 주사위를 다시 검사한다.
        public bool Use(string id, int index, int choice = 0, bool pierce = false, bool freeMove = false,
            bool freeFlip = false, IReadOnlyCollection<int> extraDice = null)
        {
            var preview = Describe(id, index, pierce, freeMove, freeFlip);
            if (preview.Reason.Length > 0 || choice < 0 || choice >= preview.Options.Count) return false;
            var target = preview.Options[choice];
            var extra = extraDice?.Distinct().ToArray() ?? Array.Empty<int>();
            if (extra.Length > preview.ExtraTargets || extra.Any(i => i == target.Die || !preview.Options.Any(o => o.Die == i))) return false;
            var card = preview.Card;
            // Draw before spending the die so a choice is tied to this one card execution.
            var rolled = card.action == CardAction.Reroll
                ? Enumerable.Range(0, preview.Rolls).Select(_ => Roll()).Distinct().ToArray()
                : Array.Empty<int>();
            Events.Clear();
            Used.Add(id);
            turnUses[id] = CountUses(turnUses, id) + 1;
            battleUses[id] = CountUses(battleUses, id) + 1;
            Stats.Cards[id] = Stats.Cards.TryGetValue(id, out int count) ? count + 1 : 1;
            if (!preview.Free) { Dice[index] = 0; Stats.Dice++; }
            else if (preview.FreeFlip && !EvadeFlip) Aug(Effect(AugmentEffect.FreeFlip).id, "주사위 유지");
            if (target.ExactFinish || preview.Boosted && EnablesFollowUp(card)) Player.FollowUp = true;
            Log($"[플레이어] {card.name} 사용 · {(preview.Free ? "무료" : $"주사위 {preview.Die}")}.");

            if (card.Cross)
            {
                if (target.Swap != null) target.Swap.At = Player.At;
                if (target.Hits != null) ResolveHits(preview, target);
                cardFlipUsed = true;
                Flip(target.At.Value);
            }
            else if (target.Hits != null) ResolveHits(preview, target);
            else if (card.action == CardAction.Move) ResolveMove(preview, target);
            else if (card.action == CardAction.Heal) Heal(preview.Heal);
            else if (card.action == CardAction.Reroll)
            {
                if (rolled.Length == 1)
                {
                    Dice[index] = rolled[0];
                    Emit("roll");
                }
                else
                {
                    rerollIndex = index;
                    rerollOptions.AddRange(rolled);
                }
            }
            else if (card.action is CardAction.Adjust or CardAction.Invert)
            {
                Dice[target.Die] = target.Value;
                foreach (int die in extra) Dice[die] = preview.Options.First(o => o.Die == die).Value;
            }
            else if (card.action == CardAction.Erase)
            {
                var q = target.At.Value;
                bool linked = TerrainAt(q) == "linked";
                Map.Remove(q);
                Emit("erase", q);
                if (linked && TerrainAt(q.Reverse) == "linked") { Map.Remove(q.Reverse); Emit("erase", q.Reverse); }
            }
            if (preview.CardShield > 0)
            {
                if (card.type == "guard" && Effect(AugmentEffect.GuardShield) is Augment film) Aug(film.id, $"보호막 +{film.value}");
                GainShield(preview.CardShield);
            }
            if (preview.Counter > 0) counterDamage = preview.Counter;
            VisitPageLink(Player);
            FinishPendingTears();
            CheckResult();
            Commit(new CampaignCommand
            {
                kind = CampaignCommandKind.Card, id = id, first = index, second = choice,
                pierce = pierce, freeMove = freeMove, freeFlip = freeFlip, indices = extra
            });
            return true;
        }

        // 미리 계산한 명중 목록을 순회해 피해와 후속 효과를 전투 상태에 반영한다.
        private void ResolveHits(ActionPreview preview, Target target)
        {
            string id = preview.Card.id;
            string style = preview.Pierce || id is "pierce" or "ink" ? "pierce" :
                id == "throw" ? "projectile" : id == "slash" ? "line" : id == "spin" ? "area" : "melee";
            if (!preview.Card.Cross)
                Emit("attack", target.At, detail: style, from: Player.At, tiles: target.Tiles);
            int shield = target.AttackShield;
            if (shield > 0) GainShield(shield);
            var pressure = UniquePressure(target.Hits.Select(hit => PressureVictim(hit.Enemy, hit.At, hit.Total))).ToArray();
            foreach (var hit in target.Hits)
            {
                foreach (var bonus in hit.Bonuses) Aug(bonus.id, $"피해 +{bonus.value}");
                var enemy = hit.Enemy;
                if (hit.Total > 0 && CollapseBonus(enemy) > 0) enemy.ExposedTurn = 0;
                HurtEnemy(enemy, hit.Total, preview.Card.Cross ? enemy.At : hit.At, $"{preview.Card.name} · 피해 {hit.Total}", bypass: hit.ShieldBypass);
                if (preview.Push <= 0 || enemy.Hp <= 0 || enemy.Boss) continue;
                var to = hit.At;
                int dx = Math.Sign(hit.At.x - Player.At.x), dy = Math.Sign(hit.At.y - Player.At.y);
                for (int i = 0; i < preview.Push && (dx != 0 || dy != 0) && Free(to.Offset(dx, dy)); i++)
                    to = to.Offset(dx, dy);
                if (to == hit.At) continue;
                enemy.At = to;
                Emit("push", to, from: hit.At, detail: enemy.Type.id);
            }
            foreach (var hit in pressure) MapDamage(hit.unit, hit.at);
            if (target.EchoTiles?.Length > 0)
            {
                if (target.AugmentEcho && target.EchoHits.Any(hit => hit.Enemy.Hp > 0) && Effect(AugmentEffect.CrossDamage) is Augment ink)
                    Aug(ink.id, "반향");
                Emit("echo", target.EchoTiles[0], tiles: target.EchoTiles, from: Player.At);
                foreach (var hit in target.EchoHits.Where(hit => hit.Enemy.Hp > 0))
                    HurtEnemy(hit.Enemy, hit.Total, hit.At, "반향");
            }
            if (preview.Card.action == CardAction.Attack) TrackBossCombo(target);
            if (target.Hits.Any(hit => hit.FlipBonus > 0 && hit.Total > 0)) Player.FlipAttackSpent = true;
            first = momentum = bleed = false;
        }

        private void ResolveMove(ActionPreview preview, Target target)
        {
            var from = Player.At;
            Player.At = target.At.Value;
            CollectBookmark();
            Emit("move", Player.At, from: from, tiles: target.Path);
            if (preview.Card.id == "move" && Effect(AugmentEffect.LowDieMove) is Augment stride &&
                preview.Die > 0 && preview.Die <= stride.threshold) Aug(stride.id, $"이동 거리 +{stride.value}");
            if (Effect(AugmentEffect.MoveDistance) is Augment step) Aug(step.id, $"최대 이동 거리 +{step.value}");
            if (Effect(AugmentEffect.MoveShield) is Augment movingGuard)
            {
                Aug(movingGuard.id, $"보호막 +{movingGuard.value}");
                GainShield(movingGuard.value);
            }
            if (Effect(AugmentEffect.AfterMoveDamage) is Augment boost)
            {
                momentum = true;
                Aug(boost.id, $"다음 공격 피해 +{boost.value}");
            }
        }
    }
}
