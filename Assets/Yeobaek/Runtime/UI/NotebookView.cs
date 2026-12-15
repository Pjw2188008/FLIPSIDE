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
            public TMP_Text status, mapSide, mapStatus, hint, terrain, bossRangeLabel;
            public Button front, back, tear, bossRanges;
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
            public TMP_Text diceCount, cardCount, turnStatus, prediction, cardBrief;
            public RectTransform dice, cards, cardTooltip;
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
        [SerializeField] private TMP_Text sideObjectives;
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
        [SerializeField] private Color tabOn, tabOff, tabDone, moveAccent, attackAccent, guardAccent, flipAccent, specialAccent;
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
            titleInteraction.interactable = title && current == null;
            titleInteraction.blocksRaycasts = title && current == null;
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
                header.progress[i].color = game.InPractice ? tabOff : i + 1 == s.PageNumber ? tabOn : i + 1 < s.PageNumber ? tabDone : tabOff;
        }

        private void RenderPage(Battle s, bool unlocked)
        {
            int side = game.ViewedSide;
            Select(page.front, side == 0);
            Select(page.back, side == 1);
            page.status.text = s.Player.At.side == side ? L.Text("캐릭터가 있는 면") : L.Format("열람 중 · 캐릭터는 {0}", L.Side(s.Player.At.side));
            if (s.Phase == Phase.Battle && s.ReadyFlipAttackBonus > 0 && s.Player.At.side == side)
                page.status.text = L.Format("전환 공격 준비 · 피해 +{0}", s.ReadyFlipAttackBonus);
            page.mapSide.text = L.Side(1 - side);
            var mirror = s.Player.At.Reverse;
            string restriction = L.RuleMessage(s.FlipRestriction);
            if (restriction.Length == 0)
                restriction = L.Text(s.ReverseBlocker.Length > 0 ? s.ReverseBlocker : "페이지 뒤집기 가능");
            var warning = s.Alive.FirstOrDefault(e => e.Boss && (e.MirrorBoss || e.At.side != side));
            string tile = s.FoeAt(mirror)?.Type.name ?? s.Rules.Terrain(s.TerrainAt(mirror))?.name ?? "빈 칸";
            page.mapStatus.text = L.Format("{0} 상세 열람", L.Side(1 - side)) +
                $"\n{L.Position(mirror)} · {L.Text(tile)}\n{restriction}";
            if (s.PreviewEnemyAction(warning) is Battle.EnemyActionPreview bossAction &&
                (bossAction.AttackFaces & (1 << (1 - side))) != 0)
                page.mapStatus.text += $"\n{EnemyActionLabel(warning, bossAction)}";
            var step = game.GuideStep;
            page.front.interactable = !game.InPractice || step == FirstBattleGuide.Step.Ready;
            page.back.interactable = page.front.interactable || unlocked && step == FirstBattleGuide.Step.InspectBack;
            page.hint.text = step == FirstBattleGuide.Step.None ? game.Prompt : "";
            if (step == FirstBattleGuide.Step.None && s.Phase == Phase.Battle)
            {
                var bossHints = s.BossLocks.Select(rule => L.Format(rule.action == BossActionLock.Flip
                    ? "{0} · 이번 턴 양면 전환 봉인" : "{0} · 이번 턴 방어 카드 봉인", L.Side(rule.side))).ToList();
                if (s.BossCanBeInterrupted) bossHints.Add(L.Text("이번 턴 양면의 보스에게 피해를 주면 공명 취소"));
                if (s.BossOpensFoldPassages) bossHints.Add(L.Text("이번 턴 양면의 접힘 칸을 통과할 수 있어요."));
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
                L.Format("↔ 양면 연결 {0}/2\n양면의 표시 칸에 도착하면 보호막 +{1}", s.LinkedSides == 0 ? 0 : 1, link.shield))
                + "\n" + L.Text("연결점에서 무료 전환");
            if (s.PlannedSummons.Count > 0)
                objectives += "\n" + L.Text("+ 이번 턴 소환 예정\n예고 칸을 점유하면 소환 차단");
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
            sidebar.move.interactable = sidebar.now.interactable = sidebar.after.interactable = game.CanInspectEnemy && focus != null;
            sidebar.all.interactable = game.CanInspectEnemy && s.Alive.Any();
            sidebar.clear.interactable = game.FocusId >= 0 || mode != NotebookGame.ThreatMode.Off;
            var frame = game.Frame;
            sidebar.enemyAction.text = frame?.Enemy != null ? $"{L.Text(frame.Enemy.Type.name)} · {EnemyFrameLabel(frame)}" : L.Text(frame?.Action) ?? game.MotionMessage;
            sidebar.summary.text = EnemySummary(s, focus);
            sidebar.legend.text = L.Text(mode switch
            {
                NotebookGame.ThreatMode.Attack => "붉은색 · 지금 공격 가능한 칸",
                NotebookGame.ThreatMode.Movement => "황색 · 이동 범위와 칸 수",
                NotebookGame.ThreatMode.AfterMove => "붉은 점선 · 이동하면 닿는 칸",
                NotebookGame.ThreatMode.All => "붉은색 · 전체 적의 공격 위협",
                _ => "적을 선택해 범위를 확인하세요."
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

        private static string EnemySummary(Battle battle, Enemy enemy)
        {
            if (enemy == null) return L.Text("적을 선택하면 이번 턴 행동을 볼 수 있어요.");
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
            if (!enemy.Boss && !preview.Attacks && preview.Guard == 0) numbers.Add(L.Format("기본 피해 {0}", type.damage));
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
                ? L.Format("약점 {0}", L.Side(battle.Turn % 2 == 1 ? 0 : 1)) : "";
        }

        private void RenderTray(Battle s, ActionPreview action, Target target, bool unlocked)
        {
            diceDraft.Render();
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
            tray.turnStatus.text = L.Text(s.Phase == Phase.Enemy ? "● 적 턴" : "● 플레이어 턴");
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
            tip.localPosition = new Vector3(Mathf.Clamp(point.x, parent.rect.xMin + half, parent.rect.xMax - half), point.y + 10f);
        }

        private void RenderShift(Battle s, AugmentEffect effect, Button button, TMP_Text label)
        {
            var augment = s.Rules.augments.FirstOrDefault(a => a.effect == effect && s.Has(a.id));
            button.gameObject.SetActive(augment != null);
            button.interactable = game.CanShift(effect);
            if (augment != null)
                label.text = s.ShiftAvailable(effect) ? $"{augment.threshold} → {augment.value}" : L.Text("완료");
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
                current.Subtitle.text = L.Format("PAGE {0:00} · {1} 완료", s.PageNumber, L.Text(s.Stage.name));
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
                        row.Bind(L.Text(data.name), L.Text("패시브 증강"), CombatText.AugmentDescription(data),
                            augment.Icon, stats: CombatText.AugmentTiles(data, s.Rules));
                    }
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
                item.Bind(L.Text(ally.Name), condition, detail,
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
            if (collapse > 0) collapseStatus.text = L.Format("◆ 필압 붕괴 · 다음 공격 +{0}", collapse);
            for (int i = 0; i < bosses.Length; i++)
            {
                var boss = bosses[i];
                var row = ItemAt(bossRows, i, allyTabPrefab, bossBar);
                string health = $"{L.Text(boss.Type.sharedBoss ? "양면" : Cell.SideName(boss.At.side))} · ♥ {boss.Hp}/{boss.Max}";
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

        public void StartAnimation(TurnFrame frame, BattleEvent[] events, float contact, bool strong)
        {
            var profile = presentation;
            bool enhanced = profile != null && profile.enhanced;
            var attack = events.FirstOrDefault(e => e.Kind == "attack");
            Cell? source = frame?.Enemy?.At ?? attack?.From;
            float impact = attack == null ? 0 : contact;
            foreach (var board in new[] { page.main, page.mini })
            {
                board.ClearEffects();
                if (enhanced) board.QueueWipes(profile, impact, events.Any(e => e.Kind == "boss"));
                if (frame?.Kind == "attack")
                {
                    if (enhanced && profile.attackMotion) board.QueueLunge(frame.Enemy.Id, frame.From, frame.At, frame.Style == "projectile");
                    else board.Pulse(frame.Enemy.Id, game.Speed);
                    AttackEffects(board, frame.Style, frame.From, frame.At, frame.Tiles, contact, strong);
                }
                if (frame?.Kind == "guard" && frame.At is Cell guard) board.DrawEffect("guard", guard, null, game.Speed);
                if (frame?.Kind == "flip" && frame.At is Cell destination) board.DrawEffect("flip", destination, null, game.Speed);
                foreach (var e in events)
                {
                    if (e.Kind == "attack")
                    {
                        if (enhanced && profile.attackMotion)
                            board.QueueLunge(game.Battle.Player.Id, e.From, e.At, e.Detail == "projectile");
                        AttackEffects(board, e.Detail, e.From, e.At, e.Tiles, contact, strong);
                    }
                    else if (e.Kind == "echo" && e.Tiles != null)
                    {
                        foreach (var q in e.Tiles) board.DrawEffect("pierce", q, null, game.Speed, delay: contact);
                    }
                    else if (e.At is Cell at)
                    {
                        string label = e.Kind switch
                        {
                            "damage" => $"-{e.Amount}", "heal" => $"+{e.Amount}", "shield" => $"◇ +{e.Amount}",
                            "absorb" => $"◇ -{e.Amount}", "evade" => L.Text("회피"), _ => null
                        };
                        string effect = e.Kind is "summon" or "pageLink" ? "flip" : e.Kind;
                        bool number = label != null && e.Amount > 0;
                        float delay = number || e.Kind == "erase" ? impact : 0;
                        board.DrawEffect(effect, at, label, game.Speed, delay: delay,
                            duration: enhanced && number ? profile.damageTextSeconds : 0,
                            textScale: enhanced && number ? profile.damageTextScale : 1, mapKind: e.Detail);
                        if (!enhanced) continue;
                        if ((e.Kind is "damage" or "absorb") && profile.reactions) board.QueueReaction(at, source, impact);
                        if (e.Kind is "damage" or "absorb" or "heal" or "shield")
                        {
                            var kind = e.Kind == "heal" ? PaperFlecks.Style.Healing :
                                e.Kind is "shield" or "absorb" ? PaperFlecks.Style.Shield : PaperFlecks.Style.Graphite;
                            var ink = e.Kind == "heal" ? profile.heal : kind == PaperFlecks.Style.Shield ? profile.guard : profile.graphite;
                            board.DrawPaper(profile, at, kind, ink, strong, impact, profile.damageTextSeconds);
                        }
                        if (e.Kind == "buff") board.DrawPaper(profile, at, PaperFlecks.Style.Up, profile.guard, false, 0, profile.damageTextSeconds);
                        if (e.Kind == "mapEffect")
                        {
                            var kind = e.Detail == nameof(MapEffectKind.Tear) ? PaperFlecks.Style.Tear :
                                PaperFlecks.Style.ReverseInk;
                            board.DrawPaper(profile, at, kind, kind == PaperFlecks.Style.Tear ? profile.paper : profile.reverseInk,
                                strong, 0, profile.eraseSeconds);
                        }
                    }
                    else if (enhanced && e.Kind == "augment")
                        board.DrawPaper(profile, game.Battle.Player.At, PaperFlecks.Style.Up, profile.guard, false, 0, profile.damageTextSeconds);
                }
                if (enhanced && events.Any(e => e.Kind == "roll"))
                    foreach (var rule in game.Battle.BossLocks)
                        foreach (var ally in game.Battle.LivingAllies.Where(ally => ally.At.side == rule.side))
                            board.DrawPaper(profile, ally.At, PaperFlecks.Style.Down, profile.graphite, false, 0, profile.damageTextSeconds);
            }
            if (events.Any(e => e.Kind == "roll"))
                foreach (var die in dice.Where(d => d.gameObject.activeSelf)) die.Roll(game.Speed);
            if (events.Any(e => e.Kind == "flip") && (paperTurn == null || !paperTurn.gameObject.activeSelf) &&
                page.animator != null && page.animator.isActiveAndEnabled && page.animator.runtimeAnimatorController != null)
            {
                page.animator.speed = game.Speed;
                page.animator.Play("Pulse", 0, 0);
            }
        }

        private void AttackEffects(BattleBoardView board, string style, Cell? from, Cell? at, Cell[] tiles, float contact, bool strong)
        {
            if (tiles == null) return;
            var profile = presentation;
            bool enhanced = profile != null && profile.enhanced;
            if (style == "projectile" && at.HasValue)
            {
                float flight = enhanced ? profile.projectileSeconds / Mathf.Max(.5f, profile.attackSpeed) : 0;
                float launch = enhanced ? Mathf.Max(0, contact - flight) : 0;
                board.DrawEffect("projectile", at.Value, null, game.Speed, from, launch, flight);
                if (enhanced)
                    for (int i = 1; i <= 2; i++)
                        board.DrawEffect("projectile", at.Value, null, game.Speed, from, launch + i * .025f, flight, alpha: .36f / i);
            }
            foreach (var q in tiles)
            {
                bool crosses = from.HasValue && from.Value.side != q.side;
                string effect = style == "projectile" ? "melee" : crosses ? "pierce" : style;
                if (enhanced || style != "projectile") board.DrawEffect(effect, q, null, game.Speed, delay: contact);
                if (!enhanced) continue;
                if (crosses && profile.inkOnReverse)
                {
                    var kind = game.Battle.Layer(MapEffectKind.Fold) != null ? PaperFlecks.Style.Fold : PaperFlecks.Style.ReverseInk;
                    board.DrawPaper(profile, q, kind, profile.reverseInk, strong, contact, profile.damageTextSeconds);
                    board.DrawPaper(profile, q.Reverse, PaperFlecks.Style.Pencil, profile.reverseInk, false, contact, profile.flashSeconds);
                }
                else if (style != "projectile")
                    board.DrawPaper(profile, q, PaperFlecks.Style.Pencil, profile.graphite, strong, contact, profile.flashSeconds);
            }
        }

        public void Animate(TurnFrame frame, BattleEvent movement, float elapsed, float duration, bool strong, float contact)
        {
            float progress = Mathf.Clamp01(elapsed / duration);
            foreach (var board in new[] { page.main, page.mini })
            {
                if (frame?.Kind == "move" && frame.From is Cell from && frame.At is Cell at)
                    board.AnimateMove(frame.Enemy.Id, from, new[] { at }, progress);
                else if (movement?.Kind == "move" && movement.From is Cell start)
                    board.AnimateMove(game.Battle.Player.Id, start, movement.Tiles, progress);
                board.AnimateEffects(elapsed, duration, presentation, strong, contact);
            }
        }

        public void ClearEffects() { FinishPage(); page.main.ClearEffects(); page.mini.ClearEffects(); }
    }
}
