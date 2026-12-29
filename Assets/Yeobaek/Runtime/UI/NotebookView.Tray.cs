using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using L = Yeobaek.GameLanguage;

namespace Yeobaek
{
    // 하단 주사위·장착 카드·행동 버튼과 카드 설명을 표시한다.
    public sealed partial class NotebookView
    {
        private void RenderTray(Battle s, ActionPreview action, Target target, bool unlocked)
        {
            RenderDice(s, unlocked);
            RenderLoadout(s, action, target, unlocked);
            RenderActionButtons(s, action, target, unlocked);
        }

        private void RenderDice(Battle s, bool unlocked)
        {
            diceDraft.Render();
            tray.diceHeading.gameObject.SetActive(!s.DraftPending);
            tray.dice.gameObject.SetActive(!s.DraftPending);
            tray.diceCount.gameObject.SetActive(!s.DraftPending);
            tray.diceCount.text = $"{s.Dice.Count(n => n > 0)} / {s.Dice.Length}";
            tray.cardCount.text = $"{s.Loadout.Count} / {s.Rules.loadoutLimit}";
            float availableWidth = tray.dice.rect.width - diceLayout.spacing * Mathf.Max(0, s.Dice.Length - 1);
            float scale = s.Dice.Length == 0 ? 1 : Mathf.Min(1, availableWidth / (dieWidth * s.Dice.Length));
            for (int i = 0; i < s.Dice.Length; i++)
            {
                var die = ItemAt(dice, i, tray.diePrefab, tray.dice);
                die.name = $"Die {i + 1}";
                die.transform.localScale = Vector3.one * scale;
                die.Bind(i, s.Dice[i], unlocked && game.AllowsDie(s.Dice[i]), game.DieIndex == i, game.IsDieTarget(i), game.SelectDie);
            }
            HideTail(dice, s.Dice.Length);
            int limit = s.TurnAdjustmentLimit;
            tray.adjustToggle.gameObject.SetActive(!s.DraftPending && !s.ChoosingReroll && (limit > 0 || game.HasAugmentShifts));
            tray.adjustToggle.interactable = game.CanOpenAdjustment;
            Select(tray.adjustToggle, game.AdjustOpen);
            tray.adjustmentCount.gameObject.SetActive(!s.DraftPending && !s.ChoosingReroll && limit > 0);
            tray.adjustmentCount.text = $"{s.AdjustmentsLeft} / {limit}" + (s.AdjustmentsLeft == 0 ? " · " + L.Text("완료") : "");
            tray.adjustmentControls.SetActive(!s.DraftPending && !s.ChoosingReroll && (limit > 0 || game.HasAugmentShifts) && game.AdjustOpen);
            tray.adjustmentDie.gameObject.SetActive(!game.HasAugmentShifts);
            RenderShift(s, AugmentEffect.LuckShift, tray.luckShift, tray.luckShiftLabel);
            RenderShift(s, AugmentEffect.GoldShift, tray.goldShift, tray.goldShiftLabel);
            for (int i = 0; i < tray.rerollChoices.Length; i++)
            {
                bool shown = i < s.RerollOptions.Count;
                tray.rerollChoices[i].gameObject.SetActive(shown);
                tray.rerollChoices[i].interactable = game.CanResolveReroll;
                if (shown) tray.rerollFaces[i].text = s.RerollOptions[i].ToString();
            }
            tray.adjustmentDie.text = game.DieIndex < 0 ? L.Text("주사위 선택") : $"{s.Dice[game.DieIndex]}";
            tray.adjustMinus.interactable = game.CanAdjust(-1);
            tray.adjustPlus.interactable = game.CanAdjust(1);
            tray.adjustmentMinusLabel.text = $"−{s.Rules.tactics.AdjustmentStep}";
            tray.adjustmentPlusLabel.text = $"+{s.Rules.tactics.AdjustmentStep}";
        }

        // 기존 카드 객체를 재사용하므로 장착 카드와 빈 슬롯의 순서를 매번 맞춘다.
        private void RenderLoadout(Battle s, ActionPreview action, Target target, bool unlocked)
        {
            for (int i = 0; i < s.Loadout.Count; i++)
            {
                string id = s.Loadout[i];
                var asset = game.Catalog.Card(id);
                var card = s.Rules.Card(id);
                var item = ItemAt(cards, i, tray.cardPrefab, tray.cards);
                if (item.name.EndsWith("(Clone)", StringComparison.Ordinal)) item.name = $"Card {i + 1}";
                item.transform.SetSiblingIndex(i);
                bool used = s.UsedUp(id);
                bool available = unlocked && game.CardAvailable(id);
                bool chosen = game.SelectedCard == id;
                bool allowed = game.AllowsCard(id);
                bool enabled = game.CanChooseDice && !game.InPractice || unlocked && !used && allowed &&
                    (!game.InPractice || game.SelectedCard == null) && (game.DieIndex < 0 || available || chosen);
                var display = used ? null : chosen ? action : game.CardDisplayPreview(card);
                string reason = unlocked && game.DieIndex >= 0 && !available ? display?.Reason : null;
                string status = used ? L.Text("사용 완료") :
                    unlocked && !allowed ? L.Text("연습 잠금") :
                    !enabled && !string.IsNullOrEmpty(reason) ? ShortCardReason(card, reason) :
                    chosen ? L.Text("선택됨") :
                    s.DraftPending && !game.InPractice && display?.Boosted == true ? (L.English ? "Boost" : "강화") :
                    s.FollowUpReady && id == s.FollowUpCard(s.Player) ? (L.English ? "Extra" : "추가 공격") :
                    card.Cross && game.CanChooseFreeFlip(id) ? (L.English ? "Free" : "무료 전환") :
                    id == "move" && s.CanFreeMove ? L.Format("무료 {0}칸", s.FreeMoveDistance) : "";
                var hit = chosen ? target?.Hits?.FirstOrDefault(h => h.At == game.Hovered) ?? target?.Hits?.FirstOrDefault() : null;
                BindCard(item, s, card, display, hit, status, used);
                item.ShowState(false, dim: used, enabled: enabled);
                item.Clicked = () => game.SelectCard(id);
                item.Entered = () => game.HoverCard(id);
                item.Exited = () => game.HoverCard(null);
                item.DieDropped = die => game.DropDie(id, die);
            }
            HideTail(cards, s.Loadout.Count);
            int empty = Mathf.Max(0, s.Rules.loadoutLimit - s.Loadout.Count);
            for (int i = 0; i < empty; i++)
            {
                var item = ItemAt(slots, i, tray.slotPrefab, tray.cards);
                item.transform.SetSiblingIndex(s.Loadout.Count + i);
                item.Bind("· · ·");
            }
            HideTail(slots, empty);
        }

        private void RenderActionButtons(Battle s, ActionPreview action, Target target, bool unlocked)
        {
            tray.turnStatus.text = L.Text(s.Phase == Phase.Enemy ? "● 적 턴" : "● 플레이어 턴");
            page.nextAction.text = NextAction(s, action);
            tray.end.interactable = game.CanEndTurn;
            tray.cancel.interactable = unlocked && (game.DieIndex >= 0 || game.SelectedCard != null);
            bool attack = action?.Card.id == "attack";
            tray.normal.gameObject.SetActive(attack);
            tray.pierce.gameObject.SetActive(attack);
            tray.normal.interactable = !game.InPractice;
            tray.pierce.interactable = !game.InPractice || game.GuideStep == FirstBattleGuide.Step.Pierce && action?.Pierce == false;
            Select(tray.normal, action?.Pierce != true);
            Select(tray.pierce, action?.Pierce == true);
            bool move = action?.Card.id == "move";
            tray.freeMove.gameObject.SetActive(move && s.Rules.tactics.freeMove);
            tray.diceMove.gameObject.SetActive(move && s.Rules.tactics.freeMove);
            tray.freeMove.interactable = game.CanChooseFreeMove;
            tray.diceMove.interactable = unlocked && (!game.InPractice || !game.Guide.FreeMovePractice) && !s.UsedUp("move");
            Select(tray.freeMove, game.FreeMoveSelected);
            Select(tray.diceMove, !game.FreeMoveSelected);
            bool flip = action?.Card.Cross == true && s.CanFreeFlip;
            tray.freeFlip.gameObject.SetActive(flip);
            tray.diceFlip.gameObject.SetActive(flip);
            tray.freeFlip.interactable = flip && game.CanChooseFreeFlip(action.Card.id);
            tray.diceFlip.interactable = flip && unlocked;
            Select(tray.freeFlip, game.FreeFlipSelected);
            Select(tray.diceFlip, !game.FreeFlipSelected);
            tray.effects.Bind(game.DiceTargetTiles(action, target));
            tray.apply.gameObject.SetActive(game.CanApply);
            string notice = game.DescribeTarget(action, target);
            tray.prediction.text = game.InPractice ? "" : notice.Length > 0 ? notice : game.DescribeAction(action);
        }

        // 입력 순서를 강제하지 않는다. 카드부터 골랐거나 무료 행동인 경우도 현재 미리보기를 따른다.
        private string NextAction(Battle s, ActionPreview action)
        {
            if (s.Phase != Phase.Battle || game.InPractice || game.InputLocked) return "";
            if (s.DraftPending)
                return game.CanConfirmDice ? L.Text("선택 확정 [F]") :
                    L.Format("주사위 {0}개 더 선택", s.DiceToKeep - game.DraftSelectedCount);
            if (s.ChoosingReroll) return L.Text("돌려받을 눈금을 고르세요.");
            if (game.AdjustOpen) return L.Text("주사위 보정");
            string die = game.DieIndex < 0 ? "" : L.Format("눈금 {0}  →  ", s.Dice[game.DieIndex]);
            if (action == null)
            {
                if (die.Length > 0) return die + L.Text("카드 선택");
                if (s.Dice.Any(n => n > 0))
                    return L.English ? "Dice 1-9 · View Q" : "주사위 1~9 · 면 보기 Q";
                if (s.Loadout.Contains("move") && game.CanChooseFreeMove) return L.Text("무료 이동");
                if (s.CanFreeFlip && s.Loadout.Any(id => s.Rules.Card(id).Cross && game.CanChooseFreeFlip(id)))
                    return L.Text("무료 전환");
                return s.LivingAllies.Count() > 1 ? L.Text("아군 선택 또는 턴 종료") : L.Text("턴 종료");
            }
            string next = game.CanApply ? "행동 실행" :
                game.DieIndex < 0 && !action.Free ? "주사위 선택" :
                action.Reason.Length > 0 ? "선택 취소" :
                action.Options.Any(o => o.Die >= 0) ? "주사위 선택" :
                action.Card.id == "move" ? "이동할 칸 선택" : "대상 선택";
            return $"{die}{L.Text(action.Card.name)}  →  {L.Text(next)}" + (game.CanApply ? " [F]" : "");
        }

        private void RenderCardTooltip(Battle s, ActionPreview action)
        {
            var tip = tray.cardTooltip;
            string id = game.HoveredCard;
            int index = id == null ? -1 : s.Loadout.IndexOf(id);
            bool visible = !game.InPractice && index >= 0 && current == null && s.Phase == Phase.Battle && !game.InputLocked;
            tip.gameObject.SetActive(visible);
            if (!visible) return;

            var card = (RectTransform)cards[index].transform;
            var top = card.TransformPoint(new Vector3(card.rect.center.x, card.rect.yMax));
            var parent = (RectTransform)tip.parent;
            var point = parent.InverseTransformPoint(top);
            var label = tray.cardBrief;
            ShowCardBrief(label, s, id, action?.Card?.id == id && action.Pierce);
            float height = label.GetPreferredValues(label.text, label.rectTransform.rect.width, Mathf.Infinity).y;
            tip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(height) - label.rectTransform.sizeDelta.y);
            float half = tip.rect.width * .5f;
            // 카드와 전장 사이의 조작 바를 가리지 않도록 같은 좌표계에서 위쪽 경계를 비교한다.
            var commands = tray.commands;
            var barTop = parent.InverseTransformPoint(commands.TransformPoint(commands.rect.max));
            tip.localPosition = new Vector3(Mathf.Clamp(point.x, parent.rect.xMin + half, parent.rect.xMax - half),
                Mathf.Max(point.y, barTop.y) + 8f);
        }

        private void RenderShift(Battle s, AugmentEffect effect, Button button, TMP_Text label)
        {
            var augment = s.Rules.augments.FirstOrDefault(a => a.effect == effect && s.Has(a.id));
            button.gameObject.SetActive(augment != null);
            button.interactable = game.CanShift(effect);
            if (augment != null)
                label.text = s.ShiftAvailable(effect) ? $"{augment.threshold} → {augment.value}" : L.Text("완료");
        }

        private void BindCard(NotebookItem item, Battle battle, Card card, ActionPreview preview, Hit hit,
            string status, bool used = false)
        {
            item.Bind(L.Text(card.name), CardType(card), art: game.Catalog.Card(card.id).Artwork, accent: CardAccent(card));
            item.GetComponent<CardFaceView>().Present(battle, card, preview, hit, status, used);
        }

        private void LinkCardBrief(NotebookItem item, TMP_Text label, Battle battle, string id)
        {
            item.Entered = item.Focused = () =>
            {
                inspectedCard = id;
                ShowCardBrief(label, battle, id);
            };
        }

        private static void ShowCardBrief(TMP_Text label, Battle battle, string id, bool pierce = false)
        {
            var card = id == null ? null : battle.Rules.Card(id);
            label.text = card == null ? "" : CardFaceView.Brief(battle, card, pierce);
        }

        private static string ShortCardReason(Card card, string reason)
        {
            if (reason == "미사용 주사위를 선택하세요.") return L.Text("주사위 필요");
            if (reason == "현재 사용할 수 있는 대상이 없습니다.") return L.Text("대상 없음");
            if (reason == "이번 턴 이 면에서는 방어 카드가 봉인됐습니다.") return L.Text("방어 봉인");
            if (reason == "이번 턴 이 면에서는 양면 전환이 봉인됐습니다.") return L.Text("전환 봉인");
            if (card.Cross) return L.Text("전환 불가");
            return L.Text("사용 불가");
        }

        private static string CardType(Card card) => L.Text(card.type switch
        {
            "move" => "이동", "attack" => "공격", "guard" => "방어", "flip" => "양면형", _ => "특수"
        });

        private Color CardAccent(Card card) => card.type switch
        {
            "move" => moveAccent, "attack" => attackAccent, "guard" => guardAccent, "flip" => flipAccent, _ => specialAccent
        };
    }
}
