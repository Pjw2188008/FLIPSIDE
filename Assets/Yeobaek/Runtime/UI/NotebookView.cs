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
    // 게임 상태를 읽어 전장과 메뉴, 안내판 및 선택 창을 갱신한다.
    public sealed partial class NotebookView : MonoBehaviour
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
            public TMP_Text status, mapSide, mapStatus, hint, terrain, bossRangeLabel, nextAction;
            public Image sheet, oppositeSheet;
            public Color frontPaper, backPaper, frontInk, backInk;
            public Button front, back, tear, bossRanges;
            public BattleBoardView main, mini;
            public Animator animator;
        }
        [Serializable] private class Sidebar
        {
            public TMP_Text enemyAction, augmentCount, augmentEmpty, augmentHint, summary;
            public Button move, now, after, all, clear;
            public Button speedOne, speedTwo, speedFour;
            public RectTransform enemies, augments;
            public NotebookItem enemyPrefab, augmentPrefab;
        }
        [Serializable] private class Tray
        {
            public TMP_Text diceHeading, diceCount, cardCount, turnStatus, prediction, cardBrief;
            public RectTransform dice, cards, cardTooltip, commands;
            public NotebookDie diePrefab;
            public NotebookItem cardPrefab, slotPrefab;
            public Button end, cancel, apply, normal, pierce, freeMove, diceMove;
            public Button adjustToggle, adjustMinus, adjustPlus, freeFlip, diceFlip, luckShift, goldShift;
            public Button[] rerollChoices;
            public TMP_Text[] rerollFaces;
            public TMP_Text luckShiftLabel, goldShiftLabel;
            public EffectTiles effects;
            public GameObject adjustmentControls;
            public TMP_Text adjustmentCount, adjustmentDie, adjustmentMinusLabel, adjustmentPlusLabel;
        }
        [Serializable] private class Dialogs
        {
            public GameObject shade;
            public NotebookDialog title, card, augment, inventory, result, help, recruit;
            public Button titleExit, titleSettings, titleTutorial;
            public PauseMenuView pause;
            public NotebookSettingsView settings;
            public TMP_Text rewardBrief, inventoryBrief;
        }

        [Header("씬 참조")]
        [SerializeField] private CanvasGroup battlePanel;
        [SerializeField] private Header header;
        [SerializeField] private MapEffectHeader mapEffectHeader;
        [SerializeField] private Page page;
        [SerializeField] private Sidebar sidebar;
        [SerializeField] private Tray tray;
        [SerializeField] private Dialogs dialogs;
        [SerializeField] private FirstBattleGuideView guide;
        [SerializeField] private DiceDraftView diceDraft;
        [SerializeField] private RectTransform partyBar, rewardRecipients, inventoryTabs, bossBar;
        [SerializeField] private NotebookItem allyTabPrefab;
        [SerializeField] private Sprite heroPortrait;
        [SerializeField] private Sprite collapseIcon;
        [SerializeField] private TMP_Text collapseStatus;
        [SerializeField] private TMP_Text sideObjectives, bookmarkNote;
        [Header("전투 연출")]
        [SerializeField] private BattlePresentation presentation;
        [SerializeField] private PaperTurnView paperTurn;
        public BattlePresentation Presentation => presentation;
        public int PresentedSide { get; private set; } = -1;
        public bool CanTurnPage => presentation != null && presentation.enhanced && presentation.paperTurn &&
            paperTurn != null && PaperTurnView.CanCapture && PresentedSide >= 0;
        public bool CapturePage(int fromSide) => CanTurnPage && paperTurn.Capture((RectTransform)page.main.transform, fromSide, presentation);
        public void AnimatePage(float progress) => paperTurn.ShowProgress(progress);
        public void FinishPage() => paperTurn?.Finish();
        private TMP_Text passageLabel;
        [Header("선택 상태와 카드 색상")]
        [SerializeField] private Color currentPage, tabOn, tabOff, tabDone, moveAccent, attackAccent, guardAccent, flipAccent, specialAccent;
        private NotebookGame game;
        private readonly List<NotebookDie> dice = new List<NotebookDie>();
        private readonly List<NotebookItem> cards = new List<NotebookItem>(), slots = new List<NotebookItem>(),
            enemies = new List<NotebookItem>(), augments = new List<NotebookItem>();
        private readonly Dictionary<NotebookDialog, List<NotebookItem>> choices = new Dictionary<NotebookDialog, List<NotebookItem>>();
        private readonly List<NotebookItem> partyRows = new List<NotebookItem>(), rewardTabs = new List<NotebookItem>(), loadoutTabs = new List<NotebookItem>();
        private readonly List<NotebookItem> bossRows = new List<NotebookItem>();
        private HorizontalLayoutGroup diceLayout;
        private float dieWidth;
        private GameObject current;
        private string inspectedCard;
        private bool compactStageTitle;
        private (float width, float size, float min, float max, bool autoSize) stageTitleLayout;
        private CanvasGroup titleInteraction;
        private readonly List<(TMP_Text label, string text, bool autoSize, float min, float max, float size)> staticLabels =
            new List<(TMP_Text, string, bool, float, float, float)>();

        public void Connect(NotebookGame controller)
        {
            game = controller;
            diceDraft.Connect(game);
            stageTitleLayout = (header.stage.rectTransform.sizeDelta.x, header.stage.fontSize,
                header.stage.fontSizeMin, header.stage.fontSizeMax, header.stage.enableAutoSizing);
            foreach (var label in GetComponentsInChildren<TMP_Text>(true))
                if (L.HasTranslation(label.text))
                    staticLabels.Add((label, label.text, label.enableAutoSizing, label.fontSizeMin, label.fontSizeMax, label.fontSize));
            ApplyStaticLanguage();
            dice.AddRange(tray.dice.GetComponentsInChildren<NotebookDie>(true));
            diceLayout = tray.dice.GetComponent<HorizontalLayoutGroup>();
            diceLayout.childScaleWidth = true;
            dieWidth = LayoutUtility.GetPreferredWidth((RectTransform)tray.diePrefab.transform);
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
            page.bossRanges.onClick.AddListener(game.ToggleBossRanges);
            passageLabel = page.tear.GetComponentInChildren<TMP_Text>(true);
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
            dialogs.title.Secondary.onClick.AddListener(game.ContinueRun);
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
                if (entry.label == header.stage && compactStageTitle) continue;
                entry.label.enableAutoSizing = L.English || entry.autoSize;
                entry.label.fontSizeMin = L.English && !entry.autoSize
                    ? Mathf.Min(entry.size, Mathf.Max(12, entry.size * .8f)) : entry.min;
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

        // 메뉴와 전장을 갱신한 뒤 배치가 끝난 버튼·칸을 기준으로 튜토리얼 강조 위치를 구한다.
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
                Phase.Recruit when !game.InputLocked => dialogs.recruit,
                Phase.Won or Phase.Lost when !game.InputLocked => dialogs.result,
                _ => null
            };
            var panel = game.SettingsOpen ? dialogs.settings.gameObject : game.PauseOpen ? dialogs.pause.gameObject : dialog?.gameObject;
            if (dialogs.title.gameObject.activeSelf != title || current != panel)
                EventSystem.current?.SetSelectedGameObject(null);
            dialogs.title.gameObject.SetActive(title);
            if (title)
            {
                dialogs.title.Primary.GetComponentInChildren<TMP_Text>().text =
                    L.Text(game.HasSavedRun ? "새 게임" : "게임 시작");
                dialogs.title.Secondary.interactable = game.HasSavedRun && !game.InputLocked;
                dialogs.title.Secondary.GetComponentInChildren<TMP_Text>().text =
                    L.Text(game.SaveNotice.Length > 0 ? game.SaveNotice : "이어하기");
            }
            if (current != panel)
            {
                inspectedCard = null;
                if (current != null) current.SetActive(false);
                current = panel;
                if (current != null) current.SetActive(true);
                if (game.SettingsOpen) dialogs.settings.Show();
            }
            if (game.PauseOpen && !game.SettingsOpen) dialogs.pause.Render(game.Leave);
            dialogs.shade.SetActive(current != null);
            titleInteraction.interactable = title && current == null && !game.InputLocked;
            titleInteraction.blocksRaycasts = title && current == null && !game.InputLocked;
            battlePanel.alpha = title ? 0 : 1;
            battlePanel.interactable = !title && current == null;
            battlePanel.blocksRaycasts = !title && current == null;
            RenderHeader(s);
            RenderParty(s, partyBar, partyRows, s.Phase == Phase.Battle && !game.InputLocked, true);
            RenderBosses(s, focus);
            RenderPage(s, unlocked);
            RenderSidebar(s, focus);
            RenderTray(s, action, target, unlocked);
            Canvas.ForceUpdateCanvases();
            RenderCardTooltip(s, action);
            page.main.Render(game, game.ViewedSide, action, target, focus);
            page.mini.Render(game, 1 - game.ViewedSide, action, target, focus);
            RenderTutorial(s, action);
            PresentedSide = game.ViewedSide;
            if (dialog != null && current == dialog.gameObject) RenderDialog(s, dialog);
        }

        // 연습 단계와 현재 선택을 함께 확인해 지금 클릭할 조작 요소 하나를 찾는다.
        private void RenderTutorial(Battle s, ActionPreview action)
        {
            if (!game.InPractice || !game.CanAct && !game.CanChooseDice)
            {
                guide.Hide();
                return;
            }
            void Show(Component control, string label) => guide.Show(game, control, L.Text(label));
            if (s.DraftPending)
            {
                guide.Show(game, diceDraft.PracticeTarget, game.CanConfirmDice
                    ? L.Text("선택 확정을\n누르세요.")
                    : L.Format("눈금 {0} 주사위를\n누르세요.", s.RolledDice[game.DraftSelectedCount]));
                return;
            }
            var step = game.GuideStep;
            switch (step)
            {
                case FirstBattleGuide.Step.EndTurn: Show(tray.end, "턴 종료를\n누르세요."); return;
                case FirstBattleGuide.Step.InspectBack: Show(page.back, "뒷면 탭을\n누르세요."); return;
                case FirstBattleGuide.Step.Threat:
                    var enemy = s.Alive.First(e => e.At.side == s.Player.At.side);
                    Show(page.main.CellRect(enemy.At), "강조된 적을\n누르세요.");
                    return;
                case FirstBattleGuide.Step.Ready: Show(guide.Finish, "1페이지 시작을\n누르세요."); return;
            }
            int face = game.Guide.RequiredDie;
            if (face > 0 && game.DieIndex < 0)
            {
                guide.Show(game, dice[Array.IndexOf(s.Dice, face)], L.Format("눈금 {0} 주사위를\n누르세요.", face));
                return;
            }
            if (step == FirstBattleGuide.Step.Adjust)
            {
                if (!game.AdjustOpen) Show(tray.adjustToggle, "주사위 보정을\n누르세요.");
                else guide.Show(game, tray.adjustPlus, L.Format("+{0} 버튼을\n누르세요.", s.Rules.tactics.AdjustmentStep));
                return;
            }
            if (action == null)
            {
                int i = s.Loadout.FindIndex(game.AllowsCard);
                guide.Show(game, cards[i], L.Format("{0}\n카드를 누르세요.", L.Text(s.Rules.Card(s.Loadout[i]).name)));
                return;
            }
            if (step == FirstBattleGuide.Step.Pierce && !action.Pierce)
            {
                Show(tray.pierce, "양면 관통을\n누르세요.");
                return;
            }
            if (game.CanApply)
            {
                Show(tray.apply, "행동 실행을\n누르세요.");
                return;
            }
            var at = action.Options.First(o => o.At.HasValue && game.AllowsTarget(action, o)).At.Value;
            Show(page.main.CellRect(at), step switch
            {
                FirstBattleGuide.Step.Move => "바로 위 칸을\n누르세요.",
                FirstBattleGuide.Step.Flip => "강조된 빈칸을\n누르세요.",
                _ => "강조된 적을\n누르세요."
            });
        }

        private void RenderHeader(Battle s)
        {
            mapEffectHeader?.Present(s, s.MapEffect == null ? null : game.Catalog.MapEffect(s.StageIndex),
                s.Layers.Count > 1 ? game.Catalog.MapEffect(s.StageIndex, true) : null);
            bool hasMap = s.MapEffect != null && mapEffectHeader != null;
            if (compactStageTitle != hasMap)
            {
                compactStageTitle = hasMap;
                var label = header.stage;
                float width = hasMap ? ((RectTransform)mapEffectHeader.transform).anchoredPosition.x - 12 : stageTitleLayout.width;
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                bool englishFit = L.English && !stageTitleLayout.autoSize;
                label.enableAutoSizing = hasMap || englishFit || stageTitleLayout.autoSize;
                label.fontSizeMin = hasMap ? 22 : englishFit ? stageTitleLayout.size * .8f : stageTitleLayout.min;
                label.fontSizeMax = hasMap || englishFit ? stageTitleLayout.size : stageTitleLayout.max;
                if (!hasMap) label.fontSize = stageTitleLayout.size;
            }
            header.page.text = game.InPractice ? L.Text("튜토리얼") : $"STAGE {s.ChapterNumber:00} · {s.PageNumber:00}/{s.PageCount:00}";
            if (s.Stage.mapEffect != null && s.Chapter != null) header.page.text += $" · {L.Text(s.Chapter.name)}";
            header.stage.text = L.Text(s.Stage.secondEffect != null ? s.Stage.name : s.Stage.subtitle);
            header.turn.text = $"{s.Turn:00}";
            header.hp.text = $"♥ {s.Player.Hp} / {s.Player.Max}";
            header.shield.text = $"◇ {s.Player.Shield}";
            header.count.text = L.Format("{0}명", s.Alive.Count());
            header.position.text = L.Side(s.Player.At.side);
            header.health.SetValueWithoutNotify((float)s.Player.Hp / s.Player.Max);
            for (int i = 0; i < header.progress.Length; i++)
                header.progress[i].color = game.InPractice ? tabOff : i + 1 == s.PageNumber ? currentPage : i + 1 < s.PageNumber ? tabDone : tabOff;
        }

        private void RenderPage(Battle s, bool unlocked)
        {
            int side = game.ViewedSide;
            Select(page.front, side == 0);
            Select(page.back, side == 1);
            page.sheet.color = side == 0 ? page.frontPaper : page.backPaper;
            page.oppositeSheet.color = side == 0 ? page.backPaper : page.frontPaper;
            page.status.color = side == 0 ? page.frontInk : page.backInk;
            page.mapSide.color = side == 0 ? page.backInk : page.frontInk;
            page.status.text = s.Player.At.side == side ? "" : (L.English ? $"Unit on {L.Side(s.Player.At.side)}" : $"내 캐릭터는 {L.Side(s.Player.At.side)}");
            if (s.Phase == Phase.Battle && s.ReadyFlipAttackBonus > 0 && s.Player.At.side == side)
                page.status.text = L.Format("전환 공격 준비 · 피해 +{0}", s.ReadyFlipAttackBonus);
            if (s.Phase == Phase.Battle && s.ComboSide is int finish)
            {
                string face = L.Side(finish);
                page.status.text = L.English
                    ? $"{face} boss +{Battle.ComboDamage} · Flip +{Battle.FlipComboDamage}"
                    : $"{face} 보스 피해 +{Battle.ComboDamage} (뒤집으면 +{Battle.FlipComboDamage})";
            }
            page.status.text = page.status.text.Length == 0 ? L.Side(side) : L.Side(side) + "   ·   " + page.status.text;
            page.mapSide.text = L.Side(1 - side);
            var mirror = s.Player.At.Reverse;
            string restriction = L.RuleMessage(s.FlipRestriction);
            if (restriction.Length == 0)
                restriction = L.Text(s.ReverseBlocker.Length > 0 ? s.ReverseBlocker : "페이지 뒤집기 가능");
            var warning = s.Alive.FirstOrDefault(e => e.Boss && (e.MirrorBoss || e.At.side != side));
            string tile = s.FoeAt(mirror)?.Type.name ?? s.Rules.Terrain(s.TerrainAt(mirror))?.name ?? "빈 칸";
            // 양면 보스는 같은 개체이므로 한 번만 집계하고 양면 표시를 따로 붙인다.
            int front = s.Alive.Count(e => !e.MirrorBoss && e.At.side == 0);
            int back = s.Alive.Count(e => !e.MirrorBoss && e.At.side == 1);
            int shared = s.Alive.Count(e => e.MirrorBoss);
            string tally = L.Format("적  앞면 {0} · 뒷면 {1}", front, back);
            if (shared > 0) tally += L.Format(" · 양면 {0}", shared);
            string landing = L.English ? $"Land at ({mirror.x + 1}, {mirror.y + 1})" : $"도착 칸 ({mirror.x + 1}, {mirror.y + 1})";
            page.mapStatus.text = $"<b>{tally}</b>\n{landing} · <nobr>{L.Text(tile)}</nobr>\n{restriction}";
            if (s.PreviewEnemyAction(warning) is Battle.EnemyActionPreview bossAction &&
                (bossAction.AttackFaces & (1 << (1 - side))) != 0)
                page.mapStatus.text += $"\n{EnemyActionLabel(warning, bossAction)}";
            var step = game.GuideStep;
            page.front.interactable = !game.InPractice || step == FirstBattleGuide.Step.Ready;
            page.back.interactable = page.front.interactable || unlocked && step == FirstBattleGuide.Step.InspectBack;
            page.hint.text = "";
            if (step == FirstBattleGuide.Step.None && s.Phase == Phase.Battle)
            {
                // 이번 턴의 제한을 우선하고, 주사위를 고를 때는 일반 공략을 숨긴다.
                var bossHints = s.BossLocks.Select(rule =>
                {
                    string face = L.Side(rule.side);
                    bool flip = rule.action == BossActionLock.Flip;
                    return L.English ? $"{face}: {(flip ? "No flipping" : "No defense cards")}"
                        : $"{face}  {(flip ? "뒤집기 불가" : "방어 카드 사용 불가")}";
                }).Distinct().ToList();
                if (s.BossCanBeInterrupted)
                    bossHints.Add(L.English ? "Damage both bosses this turn to stop their attack" : "이번 턴에 두 보스의 체력을 깎으면 공명 공격 취소");
                if (s.BossOpensFoldPassages)
                    bossHints.Add(L.English ? "Cross at folded tiles this turn" : "이번 턴은 접힌 칸에서 뒤집기 가능");
                if (bossHints.Count == 0 && !s.DraftPending && !s.ChoosingReroll && game.SelectedCard == null)
                {
                    if (s.CleanupBonus > 0)
                        bossHints.Add(L.English ? $"Attack damage +{s.CleanupBonus}" : $"공격 피해 +{s.CleanupBonus}");
                    else if (s.EvadeFlip && s.CanFreeFlip)
                        bossHints.Add(L.English ? "First flip is free" : "첫 뒤집기는 무료예요");
                    else if (s.CanOpenCombo)
                        bossHints.Add(L.English ? "Hit a foe, then hit the boss on the other side for extra damage"
                            : "적을 공격한 뒤 반대 면에서 보스를 공격하면 추가 피해");
                    else page.hint.text = game.Prompt;
                }
                if (bossHints.Count > 0) page.hint.text = string.Join("\n", bossHints);
            }
            page.terrain.text = game.Hovered is Cell q && s.Rules.Terrain(s.TerrainAt(q)) is Terrain terrain
                ? $"{L.Position(q)} · {L.Text(terrain.name)} · {L.Text(terrain.description)}" : "";
            if (s.Layers.Count > 1 && game.Hovered is Cell hover)
            {
                var names = s.Layers.Where(layer => s.MarksFor(layer).Any(m => m.cell == hover))
                    .Select(layer => L.Text(layer.Rules.title)).ToArray();
                if (names.Length > 0) page.terrain.text = (page.terrain.text.Length > 0 ? page.terrain.text + " · " : L.Position(hover) + " · ") +
                    string.Join(" + ", names);
            }
            page.tear.gameObject.SetActive(s.AtPagePassage);
            page.tear.interactable = unlocked && s.TearError().Length == 0;
            page.bossRanges.gameObject.SetActive(s.Alive.Any(enemy => enemy.Boss));
            page.bossRanges.interactable = game.CanInspectEnemy;
            page.bossRangeLabel.text = L.Text(game.ShowBossRanges ? "보스 범위 켜짐" : "보스 범위 꺼짐");
            Select(page.bossRanges, game.ShowBossRanges);
            passageLabel.text = L.Text(s.AtPageLink ? "연결점 통과 · 무료" : s.AtFoldPassage ? "접힘 통과 · 무료" : "찢김 통과 · 무료");
            var link = s.Stage.pageLink;
            sideObjectives.gameObject.SetActive(link != null || s.Stage.summonInterval > 0 || s.Stage.goal != EncounterGoal.DefeatAll);
            string objectives = s.EscapeGoal is Cell exit ? L.Format(s.Hero.Hp > 0 ? "탈출 · 주인공을 {0}까지 이동" : "탈출 · 아군을 {0}까지 이동", L.Position(exit)) :
                s.Stage.goal == EncounterGoal.Survive ? L.Format("생존 · {0}라운드 남음", s.SurvivalRoundsLeft) :
                link == null ? "" : (s.LinkedSides == 3 ? L.Text("↔ 양면 연결 완료") :
                (L.English ? $"Visit both ↔ tiles ({(s.LinkedSides == 0 ? 0 : 1)}/2)\nTeam shield +{link.shield}" : $"앞뒤 ↔ 칸 밟기  {(s.LinkedSides == 0 ? 0 : 1)}/2\n성공하면 전원 보호막 +{link.shield}"))
                + "\n" + L.Text("연결점에서 무료 전환");
            if (s.PlannedSummons.Count > 0)
                objectives += "\n" + (L.English ? "Stand on + to block summons" : "이번 턴 + 칸을 밟아 소환 차단");
            else if (s.Stage.summonInterval > 0 && s.RoundsUntilSummon > 0)
                objectives += "\n" + L.Format("+ 소환까지 {0}라운드", s.RoundsUntilSummon);
            if (s.Command is BossPattern command && s.Phase is Phase.Battle or Phase.Enemy)
            {
                sideObjectives.gameObject.SetActive(true);
                string destination = s.NextStronghold is Cell next ? L.Position(next) : L.Text("없음");
                objectives = L.Format("거점 이동 · {0}", destination) + "\n" +
                    L.Format("남은 부하 {0}명", s.Alive.Count(e => !e.Boss));
                if (command.id == "foldOrder")
                    foreach (var order in s.Orders)
                        objectives += "\n" + L.Text(order.Key.Type.name) + " → " + L.Position(order.Value.Reverse);
                if (s.CommandNotice != null) objectives += "\n" + L.Text(s.CommandNotice);
            }
            sideObjectives.text = objectives.TrimStart();
            RenderBookmarks(s);
        }

        private static string BookmarkText(Bookmark reward)
        {
            return reward switch
            {
                Bookmark.Mend => L.English ? $"Heal all +{Battle.BookmarkHeal}" : $"전원 체력 +{Battle.BookmarkHeal}",
                Bookmark.Guard => L.English ? $"All block +{Battle.BookmarkShield}" : $"전원 보호막 +{Battle.BookmarkShield}",
                Bookmark.Dice => L.English ? "Keep 1 extra die" : "주사위 1개 더 선택",
                Bookmark.Stride => L.English ? $"Free move +{Battle.BookmarkStride}" : $"무료 이동 +{Battle.BookmarkStride}칸",
                _ => ""
            };
        }

        private static string BookmarkDurationText(Bookmark reward)
            => reward == Bookmark.Mend ? (L.English ? "On entry" : "시작할 때")
                : (L.English ? $"First {Battle.BookmarkDuration} turns" : $"첫 {Battle.BookmarkDuration}턴");

        private void RenderBookmarks(Battle battle)
        {
            bool available = battle.BookmarkTurnsLeft > 0;
            bool collected = battle.CollectedBookmark != Bookmark.None;
            bool visible = battle.Phase == Phase.Battle && (available || collected || battle.BookmarkActive);
            bookmarkNote.gameObject.SetActive(visible);
            if (!visible) return;
            if (!available)
            {
                var reward = collected ? battle.CollectedBookmark : battle.BossBookmark;
                string title = collected ? (L.English ? "Next boss fight" : "다음 보스전 보상") :
                    (L.English ? "Boss bonus" : "보스전 보상 적용 중");
                bookmarkNote.text = $"<b>{title}</b>\n{BookmarkDurationText(reward)}\n{BookmarkText(reward)}";
                return;
            }

            string Line(int side)
            {
                var at = battle.BookmarkCell(side).Value;
                var reward = battle.BookmarkForSide(side);
                string key = side == 0 ? "<color=#A6361F>A</color>" : "<color=#3B40AD>B</color>";
                return $"<b>{key}  {L.Position(at)}</b> · {BookmarkDurationText(reward)}\n     {BookmarkText(reward)}";
            }
            string header = L.English ? $"Boss bonus · {battle.BookmarkTurnsLeft} turns left" :
                $"보스전 보상  ·  {battle.BookmarkTurnsLeft}턴 남음";
            string rule = L.English ? "Land on one to claim it" : "A 또는 B에 도착하면 획득";
            bookmarkNote.text = $"<b>{header}</b>\n{rule}\n<line-height=40%>\n</line-height>{Line(0)}\n<line-height=40%>\n</line-height>{Line(1)}";
        }

        private void RenderSidebar(Battle s, Enemy focus)
        {
            var mode = game.Threat;
            Select(sidebar.move, mode == NotebookGame.ThreatMode.Movement);
            Select(sidebar.now, mode == NotebookGame.ThreatMode.Attack);
            Select(sidebar.after, mode == NotebookGame.ThreatMode.AfterMove);
            Select(sidebar.all, mode == NotebookGame.ThreatMode.All);
            Select(sidebar.speedOne, game.SelectedSpeed == 1);
            Select(sidebar.speedTwo, game.SelectedSpeed == 2);
            Select(sidebar.speedFour, game.SelectedSpeed == 4);
            sidebar.move.interactable = sidebar.now.interactable = sidebar.after.interactable = game.CanInspectEnemy && focus != null;
            sidebar.all.interactable = game.CanInspectEnemy && s.Alive.Any();
            sidebar.clear.interactable = game.FocusId >= 0 || mode != NotebookGame.ThreatMode.Off;
            var frame = game.Frame;
            sidebar.enemyAction.text = frame?.Enemy != null ? $"{L.Text(frame.Enemy.Type.name)} · {EnemyFrameLabel(frame)}" : L.Text(frame?.Action) ?? game.MotionMessage;
            sidebar.summary.text = EnemySummary(s, focus);
            // 공격 재생 중에는 행동 이름을 우선하고, 그 외에는 범위 범례를 목록 바로 위에 둔다.
            if (string.IsNullOrEmpty(sidebar.enemyAction.text))
                sidebar.enemyAction.text = L.Text(mode switch
                {
                    NotebookGame.ThreatMode.Attack => "붉은색 · 지금 공격 가능한 칸",
                    NotebookGame.ThreatMode.Movement => "황색 · 이동 범위와 칸 수",
                    NotebookGame.ThreatMode.AfterMove => "붉은 점선 · 이동하면 닿는 칸",
                    NotebookGame.ThreatMode.All => "붉은색 · 전체 적의 공격 위협",
                    _ => ""
                });
            var living = s.Alive.ToArray();
            for (int i = 0; i < living.Length; i++)
            {
                Enemy enemy = living[i];
                var row = ItemAt(enemies, i, sidebar.enemyPrefab, sidebar.enemies);
                string face = enemy.MirrorBoss ? L.Text("양면") : L.Side(enemy.At.side);
                string shield = enemy.Shield > 0 ? " · " + L.Format("보호막 {0}", enemy.Shield) : "";
                row.Bind(L.Text(enemy.Type.name), $"{face} · {enemy.Hp}/{enemy.Max}{shield}");
                row.ShowState(focus == enemy || frame?.Enemy == enemy, enabled: game.CanInspectEnemy);
                row.Clicked = () => game.SelectEnemy(enemy);
            }
            HideTail(enemies, living.Length);
            sidebar.augmentCount.text = $"{s.Augments.Count} / {s.Rules.augmentLimit}";
            sidebar.augments.parent.gameObject.SetActive(s.Augments.Count > 0);
            sidebar.augmentEmpty.gameObject.SetActive(false);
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

        private static string EnemySummary(Battle battle, Enemy enemy)
        {
            if (enemy == null) return L.English ? "Select an enemy to see its next move" : "적을 누르면 다음 행동이 보여요";
            var type = enemy.Type;
            if (battle.Pursuer == enemy && battle.PreviewEnemyAction(enemy) is Battle.EnemyActionPreview pursuit)
                return $"<b>{EnemyActionLabel(enemy, pursuit)}</b>\n" + L.Text("이번 턴 공격 없음");
            if (battle.Stage.secondEffect != null && !enemy.Boss)
            {
                var trait = EnemyTrait(type, false);
                if (type.Ai is "foldHunter" or "watcher" or "raider") trait = L.Text(type.description);
                return $"<b>{L.Text(type.name)}</b> · {L.Format("이동 {0}칸", type.movement)}\n" +
                    L.Format("피해 {0}", type.damage) + " · " + L.Format("사거리 {0}칸", type.range) + "\n" + trait;
            }
            if (enemy.Commander && battle.Command != null)
                return L.Text(battle.Command.name) + "\n" + CommandText(battle) +
                    (battle.Orders.Count > 0 ? "\n" + L.Text("지정된 적을 처치하면 해당 명령 취소") : "");
            if (battle.PreviewEnemyAction(enemy) is not Battle.EnemyActionPreview preview)
                return $"<b>{L.Text(type.name)}</b>\n{L.Text("현재 행동은 아래에 표시됩니다.")}";

            string header = $"<b>{EnemyActionLabel(enemy, preview)}</b>";
            if (preview.Cancelled) return header;

            var numbers = new List<string>();
            if (preview.Attacks) numbers.Add(L.Format("피해 {0}", preview.Damage));
            if (preview.Guard > 0) numbers.Add(L.Format("보호막 {0}", preview.ProtectsAlly ? preview.Guard : Math.Max(enemy.Shield, preview.Guard)));
            if (preview.Steps > 0 && !preview.ChangesSide) numbers.Add(L.Format("이동 {0}칸", preview.Steps));
            if (!enemy.Boss && preview.Attacks && preview.Steps == 0) numbers.Add(L.Format("사거리 {0}칸", type.range));
            if (preview.AttackFaces is 1 or 2 && (enemy.Boss || AttacksAcrossPages(enemy, preview.AttackFaces)))
                numbers.Add(L.Side(preview.AttackFaces == 1 ? 0 : 1));

            string detail = enemy.Boss ? BossDetail(battle, enemy, preview) : EnemyTrait(type, AttacksAcrossPages(enemy, preview.AttackFaces));
            return header + (numbers.Count > 0 ? $"\n{string.Join(" · ", numbers)}" : "") +
                (detail.Length > 0 ? $"\n{detail}" : "");
        }

        private static bool AttacksAcrossPages(Enemy enemy, int faces) =>
            faces == 3 || !enemy.MirrorBoss && (faces & ~(1 << enemy.At.side)) != 0;

        private static string EnemyActionLabel(Enemy enemy, Battle.EnemyActionPreview preview)
        {
            if (preview.Cancelled) return L.Text("공격 취소");
            if (preview.ProtectsAlly) return L.Text("주변 적 보호");
            if (preview.Attacks)
            {
                bool across = AttacksAcrossPages(enemy, preview.AttackFaces);
                if (preview.Steps > 0) return L.Text(across ? "이동 후 양면 공격" : "이동 후 공격");
                return L.Text(across ? "양면 공격" : "공격");
            }
            return L.Text(preview.Guard > 0 ? "방어" : preview.ChangesSide ? "반대 면으로 이동" :
                preview.Steps > 0 ? "이동" : "대기");
        }

        private static string EnemyFrameLabel(TurnFrame frame) => L.Text(frame.Enemy.Commander ? frame.Action : frame.Kind switch
        {
            "attack" or "impact" => frame.Tiles?.Any(tile => tile.side != (frame.From?.side ?? frame.Enemy.At.side)) == true
                ? "양면 공격" : "공격",
            "move" => "이동",
            "flip" => "반대 면으로 이동",
            "guard" => frame.At != frame.Enemy.At ? "주변 적 보호" : "방어",
            _ => frame.Action
        });

        private static string EnemyTrait(EnemyType type, bool showingCrossAttack)
        {
            if (type.supportShield > 0) return L.Format("공격 대상이 없으면 주변 적 보호 · {0}칸", type.supportRange);
            if (type.push > 0) return L.Format("공격 후 밀치기 {0}칸", type.push);
            if (type.preferPressureEcho) return L.Text("필압 연쇄 우선");
            if (type.Ai == "marginWarden") return L.Text("축복 칸 선호");
            if (type.CanPierce && !showingCrossAttack)
                return L.Text(type.CanCross ? "양면 공격 · 양면 이동" : "반대 면 공격 가능");
            return type.CanCross ? L.Text("양면 이동") : "";
        }

        private static string BossDetail(Battle battle, Enemy enemy, Battle.EnemyActionPreview preview)
        {
            if (preview.LockedSide >= 0 && preview.Lock != BossActionLock.None)
                return L.Format(preview.Lock == BossActionLock.Flip ? "{0} · 전환 봉인" : "{0} · 방어 봉인", L.Side(preview.LockedSide));
            return enemy.MirrorBoss && !enemy.Type.sharedBoss
                ? L.Format("약점 {0}", L.Side(battle.KeeperWeakSide)) : "";
        }

        private void RenderDialog(Battle s, NotebookDialog current)
        {
            if (current == dialogs.recruit)
            {
                var rows = Choices(current);
                for (int i = 0; i < s.Recruits.Count; i++)
                {
                    var recruit = s.Recruits[i];
                    var row = ItemAt(rows, i, current.ItemPrefab, current.Items);
                    var cards = string.Join(" · ", recruit.cards.Select(id => L.Text(s.Rules.Card(id).name)));
                    row.Bind(L.Text(recruit.name), $"{L.Text(recruit.role)} · ♥ {recruit.hp}",
                        $"{L.Text(recruit.description)}\n\n{cards}", game.Catalog.Ally(recruit.id)?.Portrait);
                    row.Clicked = () => game.Recruit(recruit.id);
                }
                HideTail(rows, s.Recruits.Count);
            }
            else if (current == dialogs.card || current == dialogs.augment)
            {
                string cleared = L.Format("PAGE {0:00} · {1} 완료", s.PageNumber, L.Text(s.Stage.name));
                current.Subtitle.text = s.CollectedBookmark == Bookmark.None ? cleared :
                    cleared + (L.English ? " · Boss bonus: " : " · 보스전 책갈피 · ") + BookmarkText(s.CollectedBookmark);
                if (current == dialogs.card) RenderParty(s, rewardRecipients, rewardTabs, true, false);
                var rows = Choices(current);
                for (int i = 0; i < s.Choices.Count; i++)
                {
                    string id = s.Choices[i];
                    var row = ItemAt(rows, i, current.ItemPrefab, current.Items);
                    if (current == dialogs.card)
                    {
                        var role = s.StageIndex == 0 ? s.Rules.openingRewards.FirstOrDefault(g => g.cards.Contains(id))?.label : null;
                        bool owned = s.Collection.Contains(id);
                        BindCard(row, s, s.Rules.Card(id), null, null, owned ? L.Text("보유 중") : L.Text(role ?? ""));
                        row.ShowState(false, enabled: !owned);
                        LinkCardBrief(row, dialogs.rewardBrief, s, id);
                    }
                    else
                    {
                        var augment = game.Catalog.Augment(id);
                        var data = s.Rules.Augment(id);
                        row.Bind(L.Text(data.name), L.Text(data.Category), CombatText.AugmentDescription(data),
                            augment.Icon, stats: CombatText.AugmentTiles(data, s.Rules));
                        row.Entered = row.Focused = null;
                    }
                    // 재사용한 행의 콜백이 이전 보상을 가리키지 않도록 매번 다시 연결한다.
                    string links = CombatText.RewardLinks(s, id);
                    void ShowLinks() => current.Subtitle.text = links.Length == 0 ? cleared : links;
                    row.Entered += ShowLinks;
                    row.Focused += ShowLinks;
                    row.Exited = () => current.Subtitle.text = cleared;
                    row.Clicked = () => game.ChooseReward(id);
                }
                HideTail(rows, s.Choices.Count);
                if (current == dialogs.card)
                    ShowCardBrief(dialogs.rewardBrief, s, s.Choices.Contains(inspectedCard) ? inspectedCard : s.Choices.FirstOrDefault());
            }
            else if (current == dialogs.inventory)
            {
                RenderParty(s, inventoryTabs, loadoutTabs, true, false);
                current.Subtitle.text = L.Format("장착 {0} / {1}", s.Loadout.Count, s.Rules.loadoutLimit);
                var rows = Choices(current);
                for (int i = 0; i < s.Collection.Count; i++)
                {
                    string id = s.Collection[i];
                    var row = ItemAt(rows, i, current.ItemPrefab, current.Items);
                    bool equipped = s.Loadout.Contains(id);
                    bool enabled = equipped || s.Loadout.Count < s.Rules.loadoutLimit;
                    BindCard(row, s, s.Rules.Card(id), null, null, L.Text(equipped ? "장착" : enabled ? "보관함" : "슬롯 가득"));
                    row.ShowState(false, enabled: enabled);
                    LinkCardBrief(row, dialogs.inventoryBrief, s, id);
                    row.Clicked = () => game.ToggleCard(id);
                }
                HideTail(rows, s.Collection.Count);
                ShowCardBrief(dialogs.inventoryBrief, s,
                    s.Collection.Contains(inspectedCard) ? inspectedCard : s.Collection.FirstOrDefault());
                string error = s.LoadoutError();
                var invalid = s.Party.FirstOrDefault(a => s.LoadoutError(a).Length > 0);
                current.Detail.text = error.Length == 0 ? L.Text("장착 조건 충족") :
                    error == string.Format("보유 카드 중 중복 없이 {0}장까지 장착하세요.", s.Rules.loadoutLimit)
                        ? L.Format("보유 카드 중 중복 없이 {0}장까지 장착하세요.", s.Rules.loadoutLimit) : L.Text(error);
                if (error.Length == 0 && invalid != null) current.Detail.text = $"{L.Text(invalid.Name)} · {L.Text(s.LoadoutError(invalid))}";
                current.Primary.interactable = invalid == null;
            }
            else if (current == dialogs.result)
            {
                var t = s.Stats;
                TimeSpan time = t.End - t.Start;
                current.Title.text = L.Text(s.Phase == Phase.Won ? "공책 클리어" : "전투 패배");
                current.Subtitle.text = $"STAGE {s.ChapterNumber:00} · PAGE {s.PageNumber:00} · {L.Text(s.Stage.name)}";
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

        private void RenderParty(Battle battle, RectTransform root, List<NotebookItem> rows, bool enabled, bool inBattle)
        {
            if (root == null) return;
            root.gameObject.SetActive(battle.Party.Count > 1);
            if (battle.Party.Count < 2) return;
            for (int i = 0; i < battle.Party.Count; i++)
            {
                var ally = battle.Party[i];
                var item = ItemAt(rows, i, allyTabPrefab, root);
                item.name = $"Party Unit {i + 1}";
                string condition = ally.Hp == 0 ? L.Text("전투불능") :
                    $"{L.Side(ally.At.side)} · ♥ {ally.Hp}/{ally.Max} · ◇ {ally.Shield}";
                string detail = !inBattle ? L.Format("보유 {0} · 장착 {1}", ally.Collection.Count, ally.Loadout.Count) :
                    ally.Hp == 0 ? "" : L.Format("카드 {0}/{1} · {2}", ally.Loadout.Count(id => !battle.UsedUp(id, ally)),
                        ally.Loadout.Count, battle.CanFlip(ally) ? L.Text("전환 가능") : L.Text("전환 불가"));
                string shortcut = inBattle && ally != battle.Player && ally.Hp > 0 ? " [E]" : "";
                item.Bind(L.Text(ally.Name) + shortcut, condition, detail,
                    ally.Type == null ? heroPortrait : game.Catalog.Ally(ally.Type.id)?.Portrait);
                item.ShowState(ally == battle.Player, dim: ally.Hp == 0, enabled: enabled && (!inBattle || ally.Hp > 0));
                item.Clicked = () => game.SelectAlly(ally.Id);
            }
            HideTail(rows, battle.Party.Count);
        }

        private static string CommandText(Battle battle)
        {
            var p = battle.Command;
            if (p.targetCount > 0 && battle.Orders.Count == 0 && battle.CommandNotice != null)
                return L.Text(battle.CommandNotice);
            int amount = p.id == "order" ? p.attackBonus : p.id == "drain" ? p.drain : p.damage;
            return L.Format(p.description, amount);
        }

        private void RenderBosses(Battle battle, Enemy focus)
        {
            if (bossBar == null) return;
            var bosses = battle.Enemies.Where(e => e.Twin || e.Type.sharedBoss || e.Commander).OrderBy(e => e.At.side).ToArray();
            bossBar.gameObject.SetActive(bosses.Length > 0);
            int collapse = bosses.Where(boss => boss.Hp > 0).Select(battle.CollapseBonus).DefaultIfEmpty().Max();
            collapseStatus.gameObject.SetActive(collapse > 0);
            if (collapse > 0) collapseStatus.text = L.English ? $"Next hit +{collapse} damage" : $"다음 공격 피해 +{collapse}";
            for (int i = 0; i < bosses.Length; i++)
            {
                var boss = bosses[i];
                var row = ItemAt(bossRows, i, allyTabPrefab, bossBar);
                string face = boss.MirrorBoss && !boss.Type.sharedBoss && battle.Rules.bossWeakness > 0
                    ? L.Format("약점 {0}", L.Side(battle.KeeperWeakSide))
                    : L.Text(boss.Type.sharedBoss ? "양면" : Cell.SideName(boss.At.side));
                string health = $"{face} · ♥ {boss.Hp}/{boss.Max}";
                string action = boss.Hp <= 0 ? L.Text("처치") : "";
                if (battle.PreviewEnemyAction(boss) is Battle.EnemyActionPreview preview)
                {
                    action = EnemyActionLabel(boss, preview);
                    if (preview.Attacks && !preview.Cancelled) action += $" · {L.Format("피해 {0}", preview.Damage)}";
                }
                if (boss.Commander && battle.Command != null)
                {
                    health += $" · P{boss.BossPhase}";
                    action = L.Text(battle.Command.name);
                    collapseStatus.gameObject.SetActive(true);
                    collapseStatus.text = CommandText(battle);
                }
                row.Bind(L.Text(boss.Type.name), health, action,
                    art: battle.CollapseBonus(boss) > 0 ? collapseIcon : null);
                row.ShowState(boss == focus, dim: boss.Hp <= 0, enabled: boss.Hp > 0 && game.CanInspectEnemy);
                row.Clicked = () => game.SelectEnemy(boss);
            }
            HideTail(bossRows, bosses.Length);
        }

        private List<NotebookItem> Choices(NotebookDialog panel)
        {
            if (!choices.TryGetValue(panel, out var rows)) { rows = new List<NotebookItem>(); choices.Add(panel, rows); }
            return rows;
        }
    }
}
