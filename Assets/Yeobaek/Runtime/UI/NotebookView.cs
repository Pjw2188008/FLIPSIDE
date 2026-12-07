using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using L = Yeobaek.GameLanguage;

namespace Yeobaek
{
    public sealed class NotebookView : MonoBehaviour
    {
        [Serializable] private class Header
        {
            public TMP_Text page, stage, turn, hp, shield, count, position;
            public Image[] progress;
            public Slider health;
            public Button help, settings;
        }
        [Serializable] private class Page
        {
            public TMP_Text status, mapSide, mapStatus, hint, terrain;
            public Button front, back, tear;
            public BattleBoardView main, mini;
            public Animator animator;
        }
        [Serializable] private class Sidebar
        {
            public TMP_Text enemyAction, augmentCount, augmentEmpty, augmentHint, summary;
            public TMP_Text legend;
            public Button move, now, after, all, clear;
            public Button speedOne, speedTwo, speedFour;
            public RectTransform enemies, augments;
            public NotebookItem enemyPrefab, augmentPrefab;
        }
        [Serializable] private class Tray
        {
            public TMP_Text diceCount, cardCount, turnStatus, description, prediction;
            public RectTransform dice, cards;
            public NotebookDie diePrefab;
            public NotebookItem cardPrefab, slotPrefab;
            public Button end, cancel, apply, normal, pierce, freeMove, diceMove;
            public Button adjustToggle, adjustMinus, adjustPlus, freeFlip, diceFlip, luckShift, goldShift;
            public Button[] rerollChoices;
            public TMP_Text[] rerollFaces;
            public TMP_Text baseEffect, boostEffect, luckShiftLabel, goldShiftLabel;
            public GameObject adjustmentControls;
            public TMP_Text adjustmentCount, adjustmentDie, adjustmentMinusLabel, adjustmentPlusLabel;
        }
        [Serializable] private class Dialogs
        {
            public GameObject shade;
            public NotebookDialog title, card, augment, inventory, result, help;
            public Button titleExit, titleSettings, titleTutorial;
            public PauseMenuView pause;
            public NotebookSettingsView settings;
        }

        [Header("씬 참조")]
        [SerializeField] private CanvasGroup battlePanel;
        [SerializeField] private Header header;
        [SerializeField] private Page page;
        [SerializeField] private Sidebar sidebar;
        [SerializeField] private Tray tray;
        [SerializeField] private Dialogs dialogs;
        [SerializeField] private FirstBattleGuideView guide;
        [SerializeField] private DiceDraftView diceDraft;
        [Header("선택 상태와 카드 색상")]
        [SerializeField] private Color tabOn, tabOff, tabDone, moveAccent, attackAccent, guardAccent, flipAccent, specialAccent;
        private NotebookGame game;
        private readonly List<NotebookDie> dice = new List<NotebookDie>();
        private readonly List<NotebookItem> cards = new List<NotebookItem>(), slots = new List<NotebookItem>(),
            enemies = new List<NotebookItem>(), augments = new List<NotebookItem>();
        private readonly Dictionary<NotebookDialog, List<NotebookItem>> choices = new Dictionary<NotebookDialog, List<NotebookItem>>();
        private GameObject current;
        private CanvasGroup titleInteraction;
        private readonly List<(TMP_Text label, string text, bool autoSize, float min, float max, float size)> staticLabels =
            new List<(TMP_Text, string, bool, float, float, float)>();

        public void Connect(NotebookGame controller)
        {
            game = controller;
            diceDraft.Connect(game);
            foreach (var label in GetComponentsInChildren<TMP_Text>(true))
                if (L.HasTranslation(label.text))
                    staticLabels.Add((label, label.text, label.enableAutoSizing, label.fontSizeMin, label.fontSizeMax, label.fontSize));
            ApplyStaticLanguage();
            dice.AddRange(tray.dice.GetComponentsInChildren<NotebookDie>(true));
            var packedCards = tray.cards.GetComponentsInChildren<NotebookItem>(true);
            cards.AddRange(packedCards.Where(x => x.name.StartsWith("Card ", StringComparison.Ordinal)));
            slots.AddRange(packedCards.Where(x => x.name.StartsWith("Slot ", StringComparison.Ordinal)));
            page.main.Connect(game);
            page.mini.Connect(game);
            header.help.onClick.AddListener(() => game.OpenHelp());
            header.settings.onClick.AddListener(game.OpenPause);
            page.front.onClick.AddListener(() => game.InspectSide(0));
            page.back.onClick.AddListener(() => game.InspectSide(1));
            page.tear.onClick.AddListener(game.UseTear);
            sidebar.move.onClick.AddListener(() => game.SetThreat(NotebookGame.ThreatMode.Movement));
            sidebar.now.onClick.AddListener(() => game.SetThreat(NotebookGame.ThreatMode.Attack));
            sidebar.after.onClick.AddListener(() => game.SetThreat(NotebookGame.ThreatMode.AfterMove));
            sidebar.all.onClick.AddListener(() => game.SetThreat(NotebookGame.ThreatMode.All));
            sidebar.clear.onClick.AddListener(game.ClearFocus);
            sidebar.speedOne.onClick.AddListener(() => game.SetSpeed(1));
            sidebar.speedTwo.onClick.AddListener(() => game.SetSpeed(2));
            sidebar.speedFour.onClick.AddListener(() => game.SetSpeed(4));
            tray.end.onClick.AddListener(() => game.RequestEndTurn());
            tray.cancel.onClick.AddListener(game.CancelSelection);
            tray.apply.onClick.AddListener(game.ApplySelection);
            tray.normal.onClick.AddListener(() => game.SetAttackMode(false));
            tray.pierce.onClick.AddListener(() => game.SetAttackMode(true));
            tray.freeMove.onClick.AddListener(() => game.SetMoveMode(true));
            tray.diceMove.onClick.AddListener(() => game.SetMoveMode(false));
            tray.adjustToggle.onClick.AddListener(game.ToggleAdjustment);
            tray.adjustMinus.onClick.AddListener(() => game.AdjustSelectedDie(-1));
            tray.adjustPlus.onClick.AddListener(() => game.AdjustSelectedDie(1));
            tray.freeFlip.onClick.AddListener(() => game.SetFlipMode(true));
            tray.diceFlip.onClick.AddListener(() => game.SetFlipMode(false));
            tray.luckShift.onClick.AddListener(() => game.ShiftSelectedDie(AugmentEffect.LuckShift));
            tray.goldShift.onClick.AddListener(() => game.ShiftSelectedDie(AugmentEffect.GoldShift));
            for (int i = 0; i < tray.rerollChoices.Length; i++)
            {
                int choice = i;
                tray.rerollChoices[i].onClick.AddListener(() => game.ChooseReroll(choice));
            }
            titleInteraction = dialogs.title.GetComponent<CanvasGroup>();
            dialogs.title.Primary.onClick.AddListener(game.StartRun);
            dialogs.titleExit.onClick.AddListener(Application.Quit);
            dialogs.titleSettings.onClick.AddListener(game.OpenSettings);
            dialogs.titleTutorial.onClick.AddListener(game.StartTutorial);
            dialogs.settings.Connect(game.Settings, game.CloseOverlay, game.RefreshLanguage);
            guide.Connect(game.FinishPractice);
            dialogs.pause.Connect(game);
            dialogs.inventory.Primary.onClick.AddListener(game.NextPage);
            dialogs.result.Primary.onClick.AddListener(game.StartRun);
            dialogs.result.Secondary.onClick.AddListener(game.ReturnToTitle);
            dialogs.help.Primary.onClick.AddListener(game.CloseOverlay);
        }

        public void DiscardDice() => diceDraft.DiscardUnselected();

        public void ApplyStaticLanguage()
        {
            foreach (var entry in staticLabels)
            {
                entry.label.text = L.Text(entry.text);
                entry.label.enableAutoSizing = L.English || entry.autoSize;
                entry.label.fontSizeMin = L.English && !entry.autoSize ? Mathf.Max(8, entry.size * 0.68f) : entry.min;
                entry.label.fontSizeMax = L.English && !entry.autoSize ? entry.size : entry.max;
            }
        }

        public void ResetActors() { page.main.ResetActors(); page.mini.ResetActors(); }

        private static T ItemAt<T>(List<T> list, int index, T prefab, RectTransform parent) where T : MonoBehaviour
        {
            while (list.Count <= index) list.Add(Instantiate(prefab, parent, false));
            var item = list[index];
            item.gameObject.SetActive(true);
            return item;
        }

        private static void HideTail<T>(List<T> list, int count) where T : MonoBehaviour
        {
            for (int i = count; i < list.Count; i++) list[i].gameObject.SetActive(false);
        }

        private void Select(Button button, bool on)
        {
            button.targetGraphic.color = on ? tabOn : tabOff;
        }

        public void Render()
        {
            var s = game.Battle;
            var action = game.Preview;
            var focus = s.Alive.FirstOrDefault(e => e.Id == game.FocusId);
            var target = game.HoverTarget ?? game.SelectedTarget;
            bool unlocked = game.CanAct;
            bool title = s.Phase == Phase.Title;
            var dialog = game.HelpOpen ? dialogs.help : s.Phase switch
            {
                Phase.Reward when !game.InputLocked => s.RewardType == "card" ? dialogs.card : dialogs.augment,
                Phase.Loadout => dialogs.inventory,
                Phase.Won or Phase.Lost when !game.InputLocked => dialogs.result,
                _ => null
            };
            var panel = game.SettingsOpen ? dialogs.settings.gameObject : game.PauseOpen ? dialogs.pause.gameObject : dialog?.gameObject;
            if (dialogs.title.gameObject.activeSelf != title || current != panel)
                EventSystem.current?.SetSelectedGameObject(null);
            dialogs.title.gameObject.SetActive(title);
            if (current != panel)
            {
                if (current != null) current.SetActive(false);
                current = panel;
                if (current != null) current.SetActive(true);
                if (game.SettingsOpen) dialogs.settings.Show();
            }
            if (game.PauseOpen && !game.SettingsOpen) dialogs.pause.Render(game.Leave);
            dialogs.shade.SetActive(current != null);
            titleInteraction.interactable = title && current == null;
            titleInteraction.blocksRaycasts = title && current == null;
            battlePanel.alpha = title ? 0 : 1;
            battlePanel.interactable = !title && current == null;
            battlePanel.blocksRaycasts = !title && current == null;
            RenderHeader(s);
            RenderPage(s, unlocked);
            RenderSidebar(s, focus);
            RenderTray(s, action, target, unlocked);
            Canvas.ForceUpdateCanvases();
            page.main.Render(game, game.ViewedSide, action, target, focus);
            page.mini.Render(game, 1 - game.ViewedSide, action, target, focus);
            if (dialog != null && current == dialog.gameObject) RenderDialog(s, dialog);
        }

        private void RenderHeader(Battle s)
        {
            header.page.text = game.InPractice ? L.Text("튜토리얼") : $"PAGE {s.StageIndex + 1:00} / {s.Rules.stages.Length:00}";
            header.stage.text = L.Text(s.Stage.subtitle);
            header.turn.text = $"{s.Turn:00}";
            header.hp.text = $"♥ {s.Player.Hp} / {s.Player.Max}";
            header.shield.text = $"◇ {s.Player.Shield}";
            header.count.text = L.Format("{0}명", s.Alive.Count());
            header.position.text = L.Side(s.Player.At.side);
            header.health.SetValueWithoutNotify((float)s.Player.Hp / s.Player.Max);
            for (int i = 0; i < header.progress.Length; i++)
                header.progress[i].color = game.InPractice ? tabOff : i == s.StageIndex ? tabOn : i < s.StageIndex ? tabDone : tabOff;
        }

        private void RenderPage(Battle s, bool unlocked)
        {
            int side = game.ViewedSide;
            Select(page.front, side == 0);
            Select(page.back, side == 1);
            page.status.text = s.Player.At.side == side ? L.Text("캐릭터가 있는 면") : L.Format("열람 중 · 캐릭터는 {0}", L.Side(s.Player.At.side));
            page.mapSide.text = L.Side(1 - side);
            var mirror = s.Player.At.Reverse;
            string restriction = L.RuleMessage(s.FlipRestriction);
            if (restriction.Length == 0)
                restriction = L.Text(s.ReverseBlocker.Length > 0 ? s.ReverseBlocker : "페이지 뒤집기 가능");
            var warning = s.Alive.FirstOrDefault(e => e.Boss);
            string tile = s.FoeAt(mirror)?.Type.name ?? s.Rules.Terrain(s.TerrainAt(mirror))?.name ?? "빈 칸";
            page.mapStatus.text = L.Format("{0} 상세 열람", L.Side(1 - side)) +
                $"\n{L.Position(mirror)} · {L.Text(tile)}\n{restriction}" +
                (warning != null ? $"\n{L.Text(s.BossWarning(warning))} · {L.Format("{0}페이즈", warning.BossPhase)}" : "");
            var step = game.GuideStep;
            guide.Render(game.Guide, unlocked, !s.DraftPending);
            page.hint.text = step == FirstBattleGuide.Step.None ? game.Prompt : "";
            page.terrain.text = game.Hovered is Cell q && s.Rules.Terrain(s.TerrainAt(q)) is Terrain terrain
                ? $"{L.Position(q)} · {L.Text(terrain.name)} · {L.Text(terrain.description)}" : "";
            page.tear.gameObject.SetActive(s.TerrainAt(s.Player.At) == "tear");
            page.tear.interactable = unlocked && s.TearError().Length == 0;
        }

        private void RenderSidebar(Battle s, Enemy focus)
        {
            var mode = game.Threat;
            Select(sidebar.move, mode == NotebookGame.ThreatMode.Movement);
            Select(sidebar.now, mode == NotebookGame.ThreatMode.Attack);
            Select(sidebar.after, mode == NotebookGame.ThreatMode.AfterMove);
            Select(sidebar.all, mode == NotebookGame.ThreatMode.All);
            Select(sidebar.speedOne, game.Speed == 1);
            Select(sidebar.speedTwo, game.Speed == 2);
            Select(sidebar.speedFour, game.Speed == 4);
            sidebar.move.interactable = sidebar.now.interactable = sidebar.after.interactable = game.CanAct && focus != null;
            sidebar.all.interactable = game.CanInspectEnemy && s.Alive.Any();
            sidebar.clear.interactable = game.FocusId >= 0 || mode != NotebookGame.ThreatMode.Off;
            var frame = game.Frame;
            sidebar.enemyAction.text = frame?.Enemy != null ? $"{L.Text(frame.Enemy.Type.name)} · {L.Text(frame.Action)}" : L.Text(frame?.Action) ?? game.MotionMessage;
            if (focus == null) sidebar.summary.text = L.Text("적을 선택하면 능력과 범위가 표시됩니다.");
            else if (focus.Boss) sidebar.summary.text = $"{L.Text(s.BossWarning(focus))} · {L.Format("약점 {0}", L.Side(s.Turn % 2 == 1 ? 0 : 1))}";
            else
            {
                var type = focus.Type;
                string detail = (type.CanCross ? " · " + L.Text("양면 이동") : "") + (type.CanPierce ? " · " + L.Text("관통") : "");
                sidebar.summary.text = $"{L.Text(focus.Type.name)} · {Pattern(type.pattern)}{detail}\n" +
                    L.Format("공격 {0}   이동 {1}   사거리 {2}", type.damage, type.movement, type.range);
            }
            sidebar.legend.text = L.Text(mode switch
            {
                NotebookGame.ThreatMode.Attack => "붉은색 · 현재 공격 범위",
                NotebookGame.ThreatMode.Movement => "황색 · 이동 범위와 칸 수",
                NotebookGame.ThreatMode.AfterMove => "붉은 점선 · 이동 후 추가 공격 범위",
                NotebookGame.ThreatMode.All => "붉은색 · 전체 적의 공격 위협",
                _ => "적을 선택해 범위를 확인하세요."
            });
            var living = s.Alive.ToArray();
            for (int i = 0; i < living.Length; i++)
            {
                Enemy enemy = living[i];
                var row = ItemAt(enemies, i, sidebar.enemyPrefab, sidebar.enemies);
                string face = enemy.Boss ? L.Text("양면") : L.Side(enemy.At.side);
                string shield = enemy.Shield > 0 ? " · " + L.Format("보호막 {0}", enemy.Shield) : "";
                row.Bind(L.Text(enemy.Type.name), $"{face} · {enemy.Hp}/{enemy.Max}{shield}");
                row.ShowState(focus == enemy || frame?.Enemy == enemy, enabled: game.CanInspectEnemy);
                row.Clicked = () => game.SelectEnemy(enemy);
            }
            HideTail(enemies, living.Length);
            sidebar.augmentCount.text = $"{s.Augments.Count} / {s.Rules.augmentLimit}";
            sidebar.augmentEmpty.gameObject.SetActive(s.Augments.Count == 0);
            sidebar.augmentHint.text = L.Text(game.AugmentHint);
            for (int i = 0; i < s.Augments.Count; i++)
            {
                var asset = game.Catalog.Augment(s.Augments[i]);
                var row = ItemAt(augments, i, sidebar.augmentPrefab, sidebar.augments);
                row.Bind(L.Text(asset.Rules.name), art: asset.Icon);
                row.ShowState(game.Flashes.Any(e => e.Kind == "augment" && e.Detail == asset.Rules.id));
                row.Entered = () => game.HoverAugment(CombatText.AugmentSummary(s.Rules.Augment(asset.Rules.id), s.Rules));
                row.Exited = () => game.HoverAugment("");
            }
            HideTail(augments, s.Augments.Count);
        }

        private void RenderTray(Battle s, ActionPreview action, Target target, bool unlocked)
        {
            diceDraft.Render();
            tray.dice.gameObject.SetActive(!s.DraftPending);
            tray.diceCount.gameObject.SetActive(!s.DraftPending);
            tray.diceCount.text = $"{s.Dice.Count(n => n > 0)} / {s.Dice.Length}";
            tray.cardCount.text = $"{s.Loadout.Count} / {s.Rules.loadoutLimit}";
            for (int i = 0; i < s.Dice.Length; i++)
                ItemAt(dice, i, tray.diePrefab, tray.dice).Bind(i, s.Dice[i], unlocked && game.AllowsDie(s.Dice[i]), game.DieIndex == i,
                    game.IsDieTarget(i), game.SelectDie);
            HideTail(dice, s.Dice.Length);
            int limit = s.Rules.tactics.AdjustmentLimit;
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
                bool boosted = (available || s.DraftPending) && game.CardBoosted(id);
                string status = used ? L.Text("사용 완료") :
                    id == "move" && game.CanChooseFreeMove ? L.Format("무료 {0}칸", s.FreeMoveDistance) :
                    card.Cross && game.CanChooseFreeFlip(id) ? L.Text("무료 전환") : "";
                string detail = CombatText.Base(card);
                if (status.Length > 0) detail += " · " + status;
                string icon = boosted ? "<color=#A15C19>◆</color>" : "◇";
                item.Bind(L.Text(card.name), $"{CardType(card)}  {icon} {CombatText.Condition(card)}", detail, asset.Artwork, CardAccent(card));
                item.ShowState(game.SelectedCard == id, used || game.DieIndex >= 0 && !available,
                    game.CanChooseDice || unlocked && !used && game.AllowsCard(id) && (game.DieIndex < 0 || available || game.SelectedCard == id), boosted);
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
            tray.turnStatus.text = L.Text(s.Phase == Phase.Enemy ? "● 적 턴" : "● 플레이어 턴");
            tray.end.interactable = game.CanEndTurn;
            tray.cancel.interactable = unlocked && (game.DieIndex >= 0 || game.SelectedCard != null);
            bool attack = action?.Card.id == "attack";
            tray.normal.gameObject.SetActive(attack);
            tray.pierce.gameObject.SetActive(attack);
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
            var shownCard = action?.Card ?? s.Rules.Card(game.HoveredCard);
            tray.baseEffect.text = shownCard == null ? "" : L.Format("기본 · {0}", CombatText.Base(shownCard, action?.Pierce == true));
            tray.boostEffect.text = shownCard == null ? "" :
                L.Format("◆ {0} · 강화 {1}", CombatText.Condition(shownCard), CombatText.Bonus(shownCard, action?.Pierce == true));
            tray.apply.gameObject.SetActive(game.CanApply);
            tray.description.text = game.DescribeAction(action);
            tray.prediction.text = game.DescribeTarget(action, target);
        }

        private void RenderShift(Battle s, AugmentEffect effect, Button button, TMP_Text label)
        {
            var augment = s.Rules.augments.FirstOrDefault(a => a.effect == effect && s.Has(a.id));
            button.gameObject.SetActive(augment != null);
            button.interactable = game.CanShift(effect);
            if (augment != null)
                label.text = s.ShiftAvailable(effect) ? $"{augment.threshold} → {augment.value}" : L.Text("완료");
        }

        private static string CardDetails(Card card) =>
            L.Format("기본 · {0}", CombatText.Base(card)) + "\n" +
            L.Format("◆ {0} · 강화 {1}", CombatText.Condition(card), CombatText.Bonus(card));

        private void RenderDialog(Battle s, NotebookDialog current)
        {
            if (current == dialogs.card || current == dialogs.augment)
            {
                current.Subtitle.text = L.Format("PAGE {0:00} · {1} 완료", s.StageIndex + 1, L.Text(s.Stage.name));
                var rows = Choices(current);
                for (int i = 0; i < s.Choices.Count; i++)
                {
                    string id = s.Choices[i];
                    var row = ItemAt(rows, i, current.ItemPrefab, current.Items);
                    if (current == dialogs.card)
                    {
                        var card = game.Catalog.Card(id);
                        var role = s.StageIndex == 0 ? s.Rules.openingRewards.FirstOrDefault(g => g.cards.Contains(id))?.label : null;
                        row.Bind(L.Text(card.Rules.name), role == null ? CardType(card.Rules) : L.Text(role), CardDetails(s.Rules.Card(id)),
                            card.Artwork, CardAccent(card.Rules));
                    }
                    else
                    {
                        var augment = game.Catalog.Augment(id);
                        row.Bind(L.Text(augment.Rules.name), L.Text("패시브 증강"), CombatText.AugmentSummary(s.Rules.Augment(id), s.Rules), augment.Icon);
                    }
                    row.Clicked = () => game.ChooseReward(id);
                }
                HideTail(rows, s.Choices.Count);
            }
            else if (current == dialogs.inventory)
            {
                current.Subtitle.text = L.Format("카드를 클릭해 장착하거나 빼세요.   {0} / {1}장 장착", s.Loadout.Count, s.Rules.loadoutLimit);
                var rows = Choices(current);
                for (int i = 0; i < s.Collection.Count; i++)
                {
                    string id = s.Collection[i];
                    var card = game.Catalog.Card(id);
                    var row = ItemAt(rows, i, current.ItemPrefab, current.Items);
                    bool equipped = s.Loadout.Contains(id);
                    row.Bind(L.Text(card.Rules.name), $"{CardType(card.Rules)} · {L.Text(equipped ? "장착" : "보관함")}",
                        CardDetails(s.Rules.Card(id)), card.Artwork, CardAccent(card.Rules));
                    row.ShowState(equipped, enabled: equipped || s.Loadout.Count < s.Rules.loadoutLimit);
                    row.Clicked = () => game.ToggleCard(id);
                }
                HideTail(rows, s.Collection.Count);
                string error = s.LoadoutError();
                current.Detail.text = error.Length == 0 ? L.Text("장착 조건 충족") :
                    error == string.Format("보유 카드 중 중복 없이 {0}장까지 장착하세요.", s.Rules.loadoutLimit)
                        ? L.Format("보유 카드 중 중복 없이 {0}장까지 장착하세요.", s.Rules.loadoutLimit) : L.Text(error);
                current.Primary.interactable = error.Length == 0;
            }
            else if (current == dialogs.result)
            {
                var t = s.Stats;
                TimeSpan time = t.End - t.Start;
                current.Title.text = L.Text(s.Phase == Phase.Won ? "공책 클리어" : "전투 패배");
                current.Subtitle.text = $"PAGE {s.StageIndex + 1:00} · {L.Text(s.Stage.name)}";
                var values = new[] { L.Format("{0}분 {1}초", (int)time.TotalMinutes, time.Seconds), $"{t.Turns}", $"{t.Kills}", $"{t.Dice}",
                    $"{t.Flips}", $"{t.Shield}", $"{t.Dealt}", $"{t.Taken}" };
                for (int i = 0; i < current.Stats.Length; i++) current.Stats[i].text = values[i];
                current.Detail.text =
                    L.Format("카드 사용 기록  {0}", string.Join(" · ", t.Cards.OrderByDescending(c => c.Value)
                        .Select(c => L.Format("{0} {1}회", L.Text(s.Rules.Card(c.Key).name), c.Value)))) + "\n" +
                    L.Format("최종 장착 카드  {0}", string.Join(", ", s.Loadout.Select(id => L.Text(s.Rules.Card(id).name)))) + "\n" +
                    L.Format("최종 보유 증강  {0}", s.Augments.Count == 0 ? L.Text("없음") :
                        string.Join(", ", s.Augments.Select(id => L.Text(s.Rules.Augment(id).name)))) + "\n" +
                    L.Format("보유 카드  {0}", string.Join(", ", s.Collection.Select(id => L.Text(s.Rules.Card(id).name))));
            }
        }

        private List<NotebookItem> Choices(NotebookDialog panel)
        {
            if (!choices.TryGetValue(panel, out var rows)) { rows = new List<NotebookItem>(); choices.Add(panel, rows); }
            return rows;
        }

        private static string Pattern(string type) => L.Text(type switch
        {
            "line" => "직선", "ranged" => "원거리", "eye" => "양면 응시", "area" => "범위",
            "knight" => "돌진 · 회전", "tracker" => "근접 · 관통", _ => "근접"
        });

        private static string CardType(Card card) => L.Text(card.type switch
        {
            "move" => "↗ 이동", "attack" => "◆ 공격", "guard" => "◇ 방어", "flip" => "▤ 양면", _ => "★ 특수"
        });

        private Color CardAccent(Card card) => card.type switch
        {
            "move" => moveAccent, "attack" => attackAccent, "guard" => guardAccent, "flip" => flipAccent, _ => specialAccent
        };

        public void StartAnimation(TurnFrame frame, BattleEvent[] events)
        {
            foreach (var board in new[] { page.main, page.mini })
            {
                board.ClearEffects();
                if (frame?.Kind == "attack")
                {
                    board.Pulse(frame.Enemy.Id, game.Speed);
                    AttackEffects(board, frame.Style, frame.From, frame.At, frame.Tiles);
                }
                if (frame?.Kind == "guard" && frame.At is Cell guard) board.DrawEffect("guard", guard, null, game.Speed);
                if (frame?.Kind == "flip" && frame.At is Cell destination) board.DrawEffect("flip", destination, null, game.Speed);
                foreach (var e in events)
                {
                    if (e.Kind == "attack") AttackEffects(board, e.Detail, e.From, e.At, e.Tiles);
                    else if (e.At is Cell at)
                    {
                        string label = e.Kind switch
                        {
                            "damage" => $"-{e.Amount}", "heal" => $"+{e.Amount}", "shield" => $"◇ +{e.Amount}",
                            "absorb" => $"◇ -{e.Amount}", "evade" => L.Text("회피"), _ => null
                        };
                        board.DrawEffect(e.Kind, at, label, game.Speed);
                    }
                }
            }
            if (events.Any(e => e.Kind == "roll"))
                foreach (var die in dice.Where(d => d.gameObject.activeSelf)) die.Roll(game.Speed);
            if (events.Any(e => e.Kind == "flip") && page.animator != null && page.animator.isActiveAndEnabled && page.animator.runtimeAnimatorController != null)
            {
                page.animator.speed = game.Speed;
                page.animator.Play("Pulse", 0, 0);
            }
        }

        private void AttackEffects(BattleBoardView board, string style, Cell? from, Cell? at, Cell[] tiles)
        {
            if (tiles == null) return;
            if (style == "projectile" && at.HasValue) board.DrawEffect("projectile", at.Value, null, game.Speed, from);
            else foreach (var q in tiles) board.DrawEffect(style, q, null, game.Speed);
        }

        public void Animate(TurnFrame frame, BattleEvent movement, float progress)
        {
            foreach (var board in new[] { page.main, page.mini })
            {
                if (frame?.Kind == "move" && frame.From is Cell from && frame.At is Cell at)
                    board.AnimateMove(frame.Enemy.Id, from, new[] { at }, progress);
                else if (movement?.Kind == "move" && movement.From is Cell start)
                    board.AnimateMove(-1, start, movement.Tiles, progress);
                board.AnimateEffects(progress);
            }
        }

        public void ClearEffects() { page.main.ClearEffects(); page.mini.ClearEffects(); }
    }
}
