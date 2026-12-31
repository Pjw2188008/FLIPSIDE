using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    // 주사위와 카드, 대상 선택을 추적하고 유효한 조합만 전투에 전달한다.
    public sealed partial class NotebookGame
    {
        public void ToggleDraftDie(int index)
        {
            if (!CanToggleDraftDie(index)) return;
            inspectedDraft = index;
            if (FilledByExclusion)
            {
                // 자동으로 채운 뒤 직접 수정하면 화면에 보이던 선택을 이어받는다.
                if (IsExcluded(index)) return;
                for (int i = 0; i < Battle.RolledDice.Count; i++)
                    if (!IsExcluded(i)) draftSelection.Add(i);
                excludedDice.Clear();
            }
            excludedDice.Remove(index);
            if (!draftSelection.Remove(index) && draftSelection.Count < Battle.DiceToKeep)
                draftSelection.Add(index);
            PlayClick();
            Refresh();
        }

        // 눈금이 같아도 슬롯별로 제외한다. 우클릭을 취소하면 수동 선택만 남는다.
        public void ToggleDraftExclusion(int index)
        {
            if (InPractice || !CanToggleDraftDie(index)) return;
            if (!excludedDice.Remove(index))
            {
                if (ExcludedCount >= Battle.RolledDice.Count - Battle.DiceToKeep) return;
                draftSelection.Remove(index);
                excludedDice.Add(index);
            }
            inspectedDraft = index;
            PlayClick();
            Refresh();
        }

        public void HoverDraftDie(int index)
        {
            if (!CanChooseDice || hoveredDraft == index) return;
            hoveredDraft = index;
            Refresh();
        }

        // 선택과 제외는 고정한다. 남은 슬롯은 보정 조합과 아직 맞추지 못한 카드 조건 순으로 채운다.
        public void SuggestDraft()
        {
            if (!CanChooseDice || InPractice || CanConfirmDice) return;
            var rolled = Battle.RolledDice;
            var candidates = Enumerable.Range(0, rolled.Count)
                .Where(i => !IsExcluded(i) && !IsDraftSelected(i)).ToList();
            var cards = Battle.LivingAllies.SelectMany(a => a.Loadout.Where(id => !Battle.UsedUp(id, a)))
                .Select(Battle.Rules.Card).ToArray();
            while (DraftSelectedCount < Battle.DiceToKeep && candidates.Count > 0)
            {
                var kept = draftSelection.Select(i => rolled[i]).ToArray();
                var missing = cards.Where(c => !kept.Any(face => Battle.IsBoosted(c, face))).ToArray();
                bool needLow = !kept.Any(n => n <= 2);
                bool needHigh = !kept.Any(n => n >= 5);
                bool canMix = Battle.GrantsDraftAdjustment(kept.Concat(candidates.Select(i => rolled[i]))) &&
                    Battle.DiceToKeep - kept.Length >= (needLow ? 1 : 0) + (needHigh ? 1 : 0);
                int slot = candidates.OrderByDescending(i => canMix &&
                        ((needLow && rolled[i] <= 2) || (needHigh && rolled[i] >= 5)))
                    .ThenByDescending(i => missing.Count(c => Battle.IsBoosted(c, rolled[i])))
                    .ThenByDescending(i => cards.Count(c => Battle.IsBoosted(c, rolled[i])))
                    .ThenByDescending(i => rolled[i]).First();
                draftSelection.Add(slot);
                candidates.Remove(slot);
            }
            inspectedDraft = -1;
            PlayClick();
            Refresh();
        }

        public void ConfirmDraftDice()
        {
            if (CanConfirmDice) StartCoroutine(ConfirmDraftMotion());
        }

        private IEnumerator ConfirmDraftMotion()
        {
            InputLocked = true;
            PlayClick();
            view.DiscardDice();
            float time = .18f;
            while (time > 0)
            {
                yield return null;
                if (!PauseOpen && !SettingsOpen && !HelpOpen) time -= Time.unscaledDeltaTime * Speed;
            }
            Battle.ConfirmDice(Enumerable.Range(0, Battle.RolledDice.Count).Where(IsDraftSelected));
            if (InPractice) ViewedSide = Battle.Player.At.side;
            ClearDraft();
            InputLocked = false;
            Refresh();
        }

        private void ClearDraft()
        {
            draftSelection.Clear();
            excludedDice.Clear();
            hoveredDraft = inspectedDraft = -1;
        }

        // 주사위 보정 카드가 다른 주사위를 요구하면 비용으로 고른 눈금과 효과 대상을 구분한다.
        public void SelectDie(int index)
        {
            if (!CanAct || index < 0 || index >= Battle.Dice.Length || Battle.Dice[index] == 0 || !AllowsDie(Battle.Dice[index])) return;
            PlayClick();
            int diceTarget = Preview?.Options.FindIndex(o => o.Die == index) ?? -1;
            if (diceTarget >= 0)
            {
                var action = Preview;
                if (action.ExtraTargets > 0 && option >= 0)
                {
                    if (option == diceTarget) { option = -1; extraDice.Clear(); }
                    else if (!extraDice.Remove(index) && extraDice.Count < action.ExtraTargets) extraDice.Add(index);
                }
                else option = diceTarget;
            }
            else
            {
                DieIndex = DieIndex == index ? -1 : index;
                if (DieIndex >= 0 && !InPractice) FreeMoveSelected = FreeFlipSelected = false;
                ClearTargets();
                if (Preview is ActionPreview a && (a.Pierce || a.Card.Cross || a.Card.id == "pierce") &&
                    (a.Options.Count > 0 || a.Blocked.Count > 0)) ViewedSide = Battle.Player.At.Reverse.side;
            }
            FinishSelection();
        }

        public bool AllowsDie(int value) => !InPractice || DieIndex < 0 && value > 0 && value == guide.RequiredDie;
        public bool AllowsCard(string id) => !InPractice || !Battle.DraftPending && guide.AllowsCard(id) &&
            (guide.RequiredDie == 0 || DieIndex >= 0);
        public bool AllowsTarget(ActionPreview action, Target target) => guide.AllowsAction(action, target);

        public bool CardAvailable(string id) => AllowsCard(id) && (Battle.Describe(id, DieIndex).Reason.Length == 0 ||
            id == "move" && CanChooseFreeMove || Battle.Rules.Card(id).Cross && CanChooseFreeFlip(id) ||
            id == "attack" && Battle.Describe(id, DieIndex, true).Reason.Length == 0);

        public ActionPreview CardDisplayPreview(Card card)
        {
            if (Battle.DraftPending) return Battle.CardEffects(card, DraftFace);
            return DieIndex >= 0 ? Battle.Describe(card.id, DieIndex) : null;
        }

        public void HoverCard(string id)
        {
            if (HoveredCard == id) return;
            HoveredCard = id;
            Refresh();
        }

        public bool CanShift(AugmentEffect effect) => CanOpenAdjustment && AdjustOpen && !InPractice && Battle.CanShiftDie(effect, DieIndex);

        public void ShiftSelectedDie(AugmentEffect effect)
        {
            if (!CanShift(effect) || !Battle.ShiftDie(effect, DieIndex)) return;
            PlayClick();
            ClearTargets();
            Refresh();
        }

        public void ChooseReroll(int choice)
        {
            if (!CanResolveReroll || !Battle.ChooseReroll(choice)) return;
            PlayClick();
            StartCoroutine(PlayerMotion());
        }

        public void SetFlipMode(bool free)
        {
            if (!CanAct || SelectedCard == null || !Battle.Rules.Card(SelectedCard).Cross ||
                free && !CanChooseFreeFlip(SelectedCard)) return;
            PlayClick();
            FreeFlipSelected = free;
            option = -1;
            feedback = null;
            InspectSide(Battle.Player.At.Reverse.side);
        }

        public void ToggleAdjustment()
        {
            if (!CanOpenAdjustment) return;
            PlayClick();
            AdjustOpen = !AdjustOpen;
            Refresh();
        }

        public void AdjustSelectedDie(int direction)
        {
            if (!CanAdjust(direction) || !Battle.AdjustDie(DieIndex, direction)) return;
            PlayClick();
            ClearTargets();
            guide.Adjusted();
            if (InPractice) AdjustOpen = false;
            Refresh();
        }

        public void SetMoveMode(bool free)
        {
            if (!CanAct || SelectedCard != "move" || (free ? !CanChooseFreeMove : InPractice && guide.FreeMovePractice)) return;
            PlayClick();
            FreeMoveSelected = free;
            option = -1;
            Hovered = null;
            feedback = null;
            InspectSide(Battle.Player.At.side);
        }

        public void SelectCard(string id)
        {
            if (CanChooseDice && !InPractice && Battle.Loadout.Contains(id)) { HoverCard(id); return; }
            if (InPractice && SelectedCard != null) return;
            if (!CanAct || !AllowsCard(id) || !Battle.Loadout.Contains(id) ||
                InPractice && DieIndex < 0 && !(id == "move" && guide.FreeMovePractice)) return;
            PlayClick();
            if (SelectedCard == id)
            {
                SelectedCard = null;
                FreeMoveSelected = FreeFlipSelected = piercing = false;
            }
            else
            {
                SelectedCard = id;
                FreeMoveSelected = id == "move" && CanChooseFreeMove && (DieIndex < 0 || InPractice && guide.FreeMovePractice);
                FreeFlipSelected = DieIndex < 0 && Battle.Rules.Card(id).Cross && CanChooseFreeFlip(id);
                piercing = false;
                var a = Preview;
                if (!InPractice && id == "attack" && a.Reason.Length > 0 && Battle.Describe(id, DieIndex, true).Reason.Length == 0)
                {
                    piercing = true;
                    ViewedSide = Battle.Player.At.Reverse.side;
                }
                else if ((a.Card.Cross || id == "pierce") && (a.Options.Count > 0 || a.Blocked.Count > 0))
                    ViewedSide = Battle.Player.At.Reverse.side;
                else if (id != "ink" && GuideStep != FirstBattleGuide.Step.Pierce) ViewedSide = Battle.Player.At.side;
            }
            Hovered = null;
            ClearTargets();
            FinishSelection();
        }

        public void DropDie(string card, int index)
        {
            if (InPractice) return;
            if (!CanAct || index < 0 || index >= Battle.Dice.Length || Battle.Dice[index] == 0 || !AllowsDie(Battle.Dice[index])) return;
            DieIndex = index;
            SelectedCard = null;
            SelectCard(card);
        }

        public void SetAttackMode(bool enabled)
        {
            if (!CanAct || SelectedCard != "attack" || InPractice && enabled != (GuideStep == FirstBattleGuide.Step.Pierce)) return;
            piercing = enabled;
            option = -1;
            ViewedSide = enabled ? Battle.Player.At.Reverse.side : Battle.Player.At.side;
            Hovered = null;
            Refresh();
        }

        // 카드가 선택되어 있으면 대상 후보를 찾고, 아니면 해당 칸의 적이나 지형을 살펴본다.
        public void ClickCell(Cell at)
        {
            if (!CanAct && !CanChooseDice) return;
            if (InPractice && (at.side != ViewedSide || !CanAct || CanApply ||
                SelectedCard == null && GuideStep is not (FirstBattleGuide.Step.Threat or FirstBattleGuide.Step.Ready))) return;
            var ally = Battle.AllyAt(at);
            if (ally != null && ally != Battle.Player) { SelectAlly(ally.Id); return; }
            var preview = Preview;
            if (preview != null)
            {
                int match = preview.Match(at);
                if (InPractice && (match < 0 || !AllowsTarget(preview, preview.Options[match]))) return;
                option = match;
                if (option >= 0 && !AllowsTarget(preview, GetOption(preview, option))) option = -1;
                if (option >= 0) PlayClick();
                feedback = option < 0 && preview.Reason.Length == 0 ? () => GameLanguage.Text("강조된 칸을 선택하세요.") : null;
                if (option >= 0) { FinishSelection(); return; }
            }
            else
            {
                var enemy = Battle.FoeAt(at);
                if (enemy != null) FocusEnemy(enemy);
                else { FocusId = -1; Threat = ThreatMode.Off; }
                var tile = Battle.Rules.Terrain(Battle.TerrainAt(at));
                feedback = tile == null ? null : () => $"{GameLanguage.Text(tile.name)} · {GameLanguage.Text(tile.description)}";
            }
            Refresh();
        }

        public void CancelSelection() { if (CanAct) { ClearSelection(); Refresh(); } }
        private void ClearSelection(bool keepDice = false)
        {
            if (!keepDice)
            {
                ClearDraft();
                DieIndex = -1;
            }
            ClearTargets();
            SelectedCard = HoveredCard = null;
            FreeMoveSelected = FreeFlipSelected = AdjustOpen = piercing = false;
        }

        // 눈금이나 카드가 바뀌면 기존 옵션 인덱스는 새 대상 목록에서 다른 칸을 가리킬 수 있다.
        private void ClearTargets()
        {
            option = -1;
            extraDice.Clear();
            feedback = null;
        }

        // 마우스 오버, 일시정지 해제, 설정 변경으로는 주사위를 소모하지 않는다.
        private void FinishSelection()
        {
            if (settings.InstantActions && CanApply)
            {
                var action = Preview;
                // 추가 주사위가 선택 사항이면 현재 개수로도 확정할 수 있게 실행 버튼을 남긴다.
                if (action.ExtraTargets <= extraDice.Count || action.Options.Count <= 1 + extraDice.Count)
                {
                    ApplySelection();
                    return;
                }
            }
            Refresh();
        }

        // 버튼 확인과 즉시 실행이 공유하는 확정 지점이다. 사용에 성공한 뒤에만 연습 단계를 넘긴다.
        public void ApplySelection()
        {
            var acting = Battle.Player;
            if (!CanApply || !Battle.Use(SelectedCard, DieIndex, Mathf.Max(option, 0), piercing, FreeMoveSelected, FreeFlipSelected, extraDice)) return;
            guide.ActionExecuted();
            if (acting != Battle.Player || Battle.Events.Any(e => e.Kind == "flip")) ViewedSide = Battle.Player.At.side;
            ClearSelection();
            StartCoroutine(PlayerMotion());
        }

        public void UseTear()
        {
            if (!CanAct || !Battle.Tear()) return;
            ViewedSide = Battle.Player.At.side;
            ClearSelection();
            StartCoroutine(PlayerMotion());
        }

        private static Target GetOption(ActionPreview a, int index)
            => a != null && index >= 0 && index < a.Options.Count ? a.Options[index] : null;

        public string[] DiceTargetTiles(ActionPreview action, Target target)
        {
            if (Battle.ChoosingReroll || InputLocked || target == null || target.Die < 0)
                return Array.Empty<string>();
            var selected = new[] { target }.Concat(action.Options.Where(o => extraDice.Contains(o.Die)));
            return selected.Select(o => GameLanguage.Format("주사위 {0} → {1}", Battle.Dice[o.Die], o.Value)).ToArray();
        }

        public string DescribeAction(ActionPreview action)
        {
            if (Battle.ChoosingReroll) return GameLanguage.Text("돌려받을 눈금을 고르세요.");
            if (action == null && feedback != null) return feedback();
            if (action == null && Battle.CanPlay && Battle.FollowUpReady && Battle.Dice.Any(d => d > 0))
            {
                string name = GameLanguage.Text(Battle.Rules.Card(Battle.FollowUpCard(Battle.Player)).name);
                return GameLanguage.English ? $"Extra attack · {name}" : $"추가 공격 가능 · {name}";
            }
            return "";
        }

        // 다른 눈금은 미리보기만 계산한다. 선택 중인 주사위·대상과 보정 횟수는 건드리지 않는다.
        private string ExactFinishHint(ActionPreview action, Target target)
        {
            if (action.Card.action != CardAction.Attack || !Battle.CanExactFinish(action.Card)) return "";
            bool english = GameLanguage.English;
            if (target?.ExactFinish == true)
                return english ? "Exact hit! Use another die to attack again" : "적 체력과 피해가 같아요! 남은 주사위로 한 번 더 공격";
            if (target == null)
                return action.Options.Any(o => o.ExactFinish)
                    ? (english ? "Match enemy HP to attack again" : "적 체력만큼 피해를 주면 한 번 더 공격")
                    : "";
            if (target.Hits == null || target.Hits.Count == 0)
                return "";

            bool Matches(ActionPreview other) => other.Options.Any(o => o.At == target.At && o.ExactFinish);
            for (int i = 0; i < Battle.Dice.Length; i++)
            {
                int face = Battle.Dice[i];
                if (face <= 0 || face == action.Die) continue;
                if (Matches(Battle.Describe(action.Card.id, i, action.Pierce)))
                    return english ? $"Use a {face} for an extra attack" : $"눈금 {face} 선택 시 한 번 더 공격";
            }
            int adjusted = Battle.ExactAdjustment(action, target, DieIndex);
            if (adjusted > 0)
            {
                int face = adjusted;
                return english ? $"Adjust {action.Die} → {face} for an extra attack"
                    : $"눈금 조정 {action.Die} → {face}  ·  한 번 더 공격";
            }
            return "";
        }

        public string DescribeTarget(ActionPreview action, Target target)
        {
            if (Battle.DraftPending || Battle.ChoosingReroll) return "";
            if (action == null)
            {
                if (HoveredCard != null && DieIndex >= 0 && !CardAvailable(HoveredCard))
                    return GameLanguage.RuleMessage(Battle.Describe(HoveredCard, DieIndex).Reason);
                return Battle.AtPagePassage ? GameLanguage.RuleMessage(Battle.TearError()) : "";
            }
            if (action.Reason.Length > 0) return GameLanguage.RuleMessage(action.Reason);
            if (GuideStep == FirstBattleGuide.Step.Pierce && !action.Pierce) return GameLanguage.Text("양면 관통을 선택하세요.");
            string exact = ExactFinishHint(action, target);
            if (exact.Length > 0) return exact;
            if (target == null)
                return feedback?.Invoke() ?? (action.Options.Any(o => o.Die >= 0) ? GameLanguage.Text("바꿀 주사위를 누르세요.") : "");
            if ((action.Card.action == CardAction.Move || action.Card.Cross) && target.At is Cell landing &&
                Battle.BookmarkAt(landing) != Bookmark.None)
            {
                string mark = landing.side == 0 ? "A" : "B";
                return GameLanguage.English ? $"Take bookmark {mark} · The other vanishes" : $"{mark}에 도착하면 다른 책갈피는 사라져요";
            }
            if (target.Die >= 0 && action.ExtraTargets > extraDice.Count)
                return GameLanguage.Text("추가 대상 선택 가능");
            if (target.EchoTiles?.Length > 0)
                return (GameLanguage.English ? $"Also hits {target.EchoTiles.Length} tiles on the other side" : $"반대 면도 {target.EchoTiles.Length}칸 공격");
            if (target.Hits?.Any(hit => hit.ShieldBypass > 0 && hit.Enemy.Shield > 0) == true)
                return GameLanguage.Format("보호막 {0}까지 무시", target.Hits.Max(hit => hit.ShieldBypass));
            if (target.At is Cell at)
            {
                if (Battle.TerrainAt(at) == "stain")
                    return (GameLanguage.English ? $"Turn end: take {Battle.Rules.Terrain("stain").value} damage" : $"턴이 끝나면 피해 {Battle.Rules.Terrain("stain").value}");
                if (action.Card.Cross && Battle.Alive.Any(e => Battle.EnemyRanges(e).After.Contains(at)))
                    return (GameLanguage.English ? "Enemies can hit this tile" : "도착할 칸이 적 공격 범위예요");
            }
            return "";
        }
    }
}
