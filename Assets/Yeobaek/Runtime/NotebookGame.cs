using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Yeobaek
{
    // 씬의 입력을 받아 전투, 튜토리얼, 메뉴와 화면 갱신을 조율한다.
    public sealed partial class NotebookGame : MonoBehaviour
    {
        [Header("씬과 원본 데이터")]
        [SerializeField] private GameCatalog catalog;
        [SerializeField] private NotebookView view;
        [SerializeField] private GameSettings settings;
        [SerializeField] private GameAudio audioPlayer;
        [SerializeField] private StageAsset practiceStage;
        [Tooltip("고정 시드와 원본 전장 배치로 캠페인을 시작합니다.")]
        [SerializeField] private bool fixedSeed;
        [SerializeField] private uint seed = 42;

        [Header("기본 연출 시간 (초)")]
        [Tooltip("플레이어가 한 칸을 이동하는 시간.")]
        [Min(.01f)] [SerializeField] private float playerStep = .105f;
        [Tooltip("적이 한 칸을 이동하는 시간.")]
        [Min(.01f)] [SerializeField] private float enemyStep = .11f;
        [Min(.01f)] [SerializeField] private float attackTime = .30f;
        [Min(.01f)] [SerializeField] private float damageTime = .25f;
        [Min(.01f)] [SerializeField] private float pageTurnTime = .27f;
        [Min(.01f)] [SerializeField] private float rollTime = .30f;
        [Min(.01f)] [SerializeField] private float framePause = .12f;
        [Min(.01f)] [SerializeField] private float bannerTime = .60f;
        [Tooltip("기본 재생 시간에 곱하는 속도 배율. 게임 판정에는 영향을 주지 않습니다.")]
        [Range(.25f, 4)] [SerializeField] private float presentationSpeed = 1;

        public GameCatalog Catalog => catalog;
        public GameSettings Settings => settings;
        public bool SettingsOpen { get; private set; }
        public FirstBattleGuide Guide => guide;
        public FirstBattleGuide.Step GuideStep => guide.Current;
        public bool InPractice => guide.Active;
        public bool PauseOpen { get; private set; }
        public bool CanPause => Battle.Phase is Phase.Battle or Phase.Enemy or Phase.Reward or Phase.Loadout or Phase.Recruit;
        public LeaveChoice Leave { get; private set; }
        public enum LeaveChoice { None, Title, Quit, NewRun }
        public enum ThreatMode { Off, Attack, Movement, AfterMove, All }
        public ThreatMode Threat { get; private set; }
        public bool ShowBossRanges { get; private set; } = true;
        public Battle Battle { get; private set; }
        public int ViewedSide { get; private set; }
        // 임시 가속은 저장된 배속과 튜토리얼 진행에 영향을 주지 않는다.
        public int Speed => !InPractice && Keyboard.current?.shiftKey.isPressed == true
            ? 4 : SelectedSpeed;
        private int practiceSpeed = 1;
        public int SelectedSpeed => InPractice ? practiceSpeed : settings.PlaybackSpeed;
        public bool InputLocked { get; private set; }
        public bool HelpOpen { get; private set; }
        public int DieIndex { get; private set; } = -1;
        public string SelectedCard { get; private set; }
        public int FocusId { get; private set; } = -1;
         public Cell? Hovered { get; private set; }
        public string AugmentHint { get; private set; }
        public TurnFrame Frame { get; private set; }
        public BattleEvent[] Flashes { get; private set; } = Array.Empty<BattleEvent>();
        private bool CanInteractBattle => !InputLocked && !HelpOpen && !PauseOpen && !SettingsOpen && Battle.Phase == Phase.Battle;
        public bool CanAct => CanInteractBattle && Battle.CanPlay;
        public bool CanChooseDice => CanInteractBattle && Battle.DraftPending;
        public bool CanConfirmDice => CanChooseDice && DraftSelectedCount == Battle.DiceToKeep;
        public bool IsPracticeDraftDie(int index) => InPractice && Battle.DraftPending &&
            index == DraftSelectedCount && index < Battle.DiceToKeep;
        public bool CanToggleDraftDie(int index) => CanChooseDice && index >= 0 && index < Battle.RolledDice.Count &&
            (!InPractice || IsPracticeDraftDie(index));
        private bool FilledByExclusion => ExcludedCount > 0 && ExcludedCount == Battle.RolledDice.Count - Battle.DiceToKeep;
        public int DraftSelectedCount => FilledByExclusion ? Battle.DiceToKeep : draftSelection.Count;
        public bool IsDraftSelected(int i) => FilledByExclusion ? !IsExcluded(i) : draftSelection.Contains(i);
        private readonly HashSet<int> draftSelection = new HashSet<int>();
        private readonly HashSet<int> excludedDice = new HashSet<int>();
        public int ExcludedCount => excludedDice.Count;
        public bool IsExcluded(int index) => excludedDice.Contains(index);
        private int hoveredDraft = -1;
        private int inspectedDraft = -1;
        private int DraftFace
        {
            get
            {
                int i = hoveredDraft >= 0 ? hoveredDraft : inspectedDraft;
                return i >= 0 && i < Battle.RolledDice.Count ? Battle.RolledDice[i] : 0;
            }
        }
        public bool CanResolveReroll => CanInteractBattle && Battle.ChoosingReroll;
        public bool HasAugmentShifts => Battle.HasEffect(AugmentEffect.LuckShift) || Battle.HasEffect(AugmentEffect.GoldShift);
        public bool CanInspectEnemy => CanInteractBattle && !Battle.ChoosingReroll && (!InPractice || GuideStep is FirstBattleGuide.Step.Threat or FirstBattleGuide.Step.Ready);
        public bool CanEndTurn => CanAct && (!InPractice || GuideStep == FirstBattleGuide.Step.EndTurn);

        public bool FreeMoveSelected { get; private set; }
        public bool FreeFlipSelected { get; private set; }
        public string HoveredCard { get; private set; }
        public bool AdjustOpen { get; private set; }
        public bool CanOpenAdjustment => CanAct && (Battle.Rules.tactics.AdjustmentLimit > 0 || HasAugmentShifts) &&
            (!InPractice || GuideStep == FirstBattleGuide.Step.Adjust && DieIndex >= 0);
        public bool CanAdjust(int direction) => CanOpenAdjustment && AdjustOpen && Battle.CanAdjustDie(DieIndex, direction) &&
            (!InPractice || DieIndex == 1 && direction == 1);
        public bool CanChooseFreeMove => CanAct && AllowsCard("move") &&
            Battle.Describe("move", -1, freeMove: true).Reason.Length == 0;

        public bool CanChooseFreeFlip(string id) => CanAct && AllowsCard(id) &&
            Battle.CanFreeFlip && Battle.Describe(id, -1, freeFlip: true).Reason.Length == 0;
        private readonly HashSet<int> extraDice = new HashSet<int>();
        public bool IsDieTarget(int index) => SelectedTarget?.Die == index || extraDice.Contains(index);

        public ActionPreview Preview => SelectedCard == null ? null :
            Battle.Describe(SelectedCard, DieIndex, piercing, FreeMoveSelected, FreeFlipSelected);
        public Target SelectedTarget => GetOption(Preview, option);
        public Target HoverTarget => Hovered is Cell at && at.side == ViewedSide && Preview is ActionPreview a ? GetOption(a, a.Match(at)) : null;
        public bool CanApply => CanAct && Preview is ActionPreview a && a.Reason.Length == 0 &&
            (option >= 0 || a.Options.Count == 1 && a.Options[0].At == null && a.Options[0].Die < 0) &&
            AllowsTarget(a, GetOption(a, Mathf.Max(0, option)));
        public string MotionMessage => Flashes.Any(e => e.Kind == "boss") && Battle.Alive.FirstOrDefault(e => e.Type.sharedBoss) is Enemy shared
            ? GameLanguage.Format("{0} 등장", GameLanguage.Text(shared.Type.name))
            : GameLanguage.Text(Flashes.Any(e => e.Kind == "clear") ? "이 페이지의 적을 모두 처치했습니다." :
            Flashes.Any(e => e.Kind == "phase") ? "보스 2페이즈" :
            Battle.ResonanceCancelled ? "공명 공격이 취소되었습니다." :
            Flashes.Any(e => e.Kind == "boss") ? Battle.Chapter == null ? "양면의 관리자 등장" : "이중 필압 등장" : "");

        private readonly FirstBattleGuide guide = new FirstBattleGuide();
        private int option = -1;
        private bool piercing;
        private Func<string> feedback;

        private void Awake()
        {
            Battle = new Battle(catalog.CreateRules());
            settings.Load();
            GameLanguage.Load();
            audioPlayer.SetMenuMusic(true);
            view.Connect(this);
            Refresh();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (SettingsOpen || HelpOpen) CloseOverlay();
                else if (PauseOpen) { if (Leave == LeaveChoice.None) Resume(); else CancelLeave(); }
                else OpenPause();
                return;
            }
            if (!InPractice && (CanChooseDice || CanAct))
            {
                if (keyboard.rKey.wasPressedThisFrame && CanChooseDice) { SuggestDraft(); return; }
                if (keyboard.fKey.wasPressedThisFrame)
                {
                    if (CanConfirmDice) ConfirmDraftDice();
                    else if (CanApply) ApplySelection();
                    return;
                }
                if (keyboard.qKey.wasPressedThisFrame) { InspectSide(1 - ViewedSide); return; }
                if (keyboard.eKey.wasPressedThisFrame)
                {
                    var allies = Battle.LivingAllies.ToList();
                    if (allies.Count > 1) SelectAlly(allies[(allies.IndexOf(Battle.Player) + 1) % allies.Count].Id);
                    return;
                }
                for (int i = 0; i < 9; i++)
                {
                    if (!keyboard[Key.Digit1 + i].wasPressedThisFrame) continue;
                    if (CanChooseDice) ToggleDraftDie(i);
                    else SelectDie(i);
                    return;
                }
            }
            if (keyboard.spaceKey.wasPressedThisFrame && CanAct &&
                EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>() == null)
                RequestEndTurn();
        }

        // 표시 면이 바뀌면 이전 화면을 먼저 캡처할 수 있도록 일반 갱신과 페이지 전환을 구분한다.
        private void Refresh()
        {
            if (CanInteractBattle && view.CanTurnPage && view.PresentedSide != ViewedSide)
                StartCoroutine(BrowsePage());
            else view.Render();
        }

        public void RefreshLanguage()
        {
            view.ApplyStaticLanguage();
            Refresh();
        }

        public void StartRun()
        {
            if (Battle.Phase == Phase.Title && HasSavedRun && !InputLocked && !PauseOpen && !SettingsOpen && !HelpOpen)
            {
                PauseOpen = true;
                Leave = LeaveChoice.NewRun;
                Refresh();
                return;
            }
            BeginRun(false);
        }
        public void StartTutorial() => BeginRun(true);

        // 첫 실행 또는 튜토리얼 재생 시에는 전용 규칙과 고정 눈금으로 연습 전장을 구성한다.
        private void BeginRun(bool tutorial)
        {
            if (InputLocked || SettingsOpen || HelpOpen || PauseOpen || Battle.Phase is not (Phase.Title or Phase.Won or Phase.Lost)) return;
            PlayClick();
            if (!tutorial && PlayerPrefs.GetInt(FirstBattleGuide.CompletedKey, 0) == 1) { StartCampaign(); return; }

            practiceReturnToSave = tutorial && HasSavedRun;
            DetachSave();
            var rules = catalog.CreateRules();
            rules.tactics.rotateStarterConditions = false;
            var practice = practiceStage.ToRules();
            guide.Begin(practice.start, rules.tactics);
            rules.stages = new[] { practice };
            rules.chapters = Array.Empty<CampaignStage>();
            Battle = new Battle(rules, 42, tacticalPlay: false);
            Battle.StartStage();
            Battle.InjectPracticeDraft(3, 4, guide.AdjustmentPractice ? 1 : 2, 6, 5, 5);
            audioPlayer.SetMenuMusic(false);
            EnterBattle();
        }

        private void StartCampaign()
        {
            guide.Reset();
            DetachSave();
            uint runSeed = fixedSeed ? seed : unchecked((uint)DateTime.UtcNow.Ticks);
            Battle = new Battle(catalog.CreateRules(), runSeed, varyEncounters: !fixedSeed);
            Battle.StartStage();
            BeginCampaignSave(runSeed, !fixedSeed);
            audioPlayer.SetMenuMusic(false);
            EnterBattle();
        }

#if UNITY_EDITOR
        public bool CanUseDeveloperTools => !InputLocked && !PauseOpen && !SettingsOpen && !HelpOpen;
        public bool CanEditDeveloperBattle => CanUseDeveloperTools && !InPractice &&
            Battle.Phase == Phase.Battle && !Battle.ChoosingReroll;
        public int DeveloperDiceCount => Battle.DraftPending ? Battle.DiceToKeep : Battle.Dice.Length;

        public bool StartDeveloperPage(int chapterIndex, int pageIndex, string recruitId, uint runSeed, bool varyEncounters = false)
        {
            if (!CanUseDeveloperTools) return false;
            var preview = new Battle(catalog.CreateRules(), runSeed, varyEncounters: varyEncounters);
            if (!preview.StartDeveloperPage(chapterIndex, pageIndex, recruitId)) return false;
            guide.Reset();
            DetachSave();
            Battle = preview;
            audioPlayer.SetMenuMusic(false);
            EnterBattle();
            return true;
        }

        public bool SetDeveloperDice(int[] dice)
        {
            if (!CanEditDeveloperBattle || dice == null || dice.Length == 0 || dice.Length != DeveloperDiceCount ||
                dice.Any(face => face < 1 || face > 6)) return false;
            Battle.InjectDice(dice);
            DetachSave();
            ClearSelection();
            Refresh();
            return true;
        }

        public bool RestoreDeveloperHealth()
        {
            if (!CanEditDeveloperBattle || !Battle.RestoreDeveloperHealth()) return false;
            DetachSave();
            Refresh();
            return true;
        }

        public bool ClearDeveloperEncounter()
        {
            if (!CanEditDeveloperBattle || !Battle.ClearDeveloperEncounter()) return false;
            DetachSave();
            ClearSelection();
            StartCoroutine(PlayerMotion());
            return true;
        }
#endif

        public void FinishPractice()
        {
            if (!CanAct || GuideStep != FirstBattleGuide.Step.Ready) return;
            PlayerPrefs.SetInt(FirstBattleGuide.CompletedKey, 1);
            PlayerPrefs.Save();
            if (practiceReturnToSave)
            {
                practiceReturnToSave = false;
                ReturnToTitle();
                return;
            }
            StartCampaign();
        }

        public void ReturnToTitle()
        {
            if (InputLocked && !PauseOpen) return;
            StopAllCoroutines();
            InputLocked = false;
            Frame = null;
            Flashes = Array.Empty<BattleEvent>();
            view.ClearEffects();
            DetachSave();
            Battle = new Battle(catalog.CreateRules());
            ViewedSide = 0;
            FocusId = -1;
            HelpOpen = SettingsOpen = PauseOpen = false;
            Leave = LeaveChoice.None;
            guide.Reset();
            audioPlayer.SetMenuMusic(true);
            Hovered = null;
            view.ResetActors();
            ClearSelection();
            Refresh();
        }

        public void NextPage()
        {
            if (!InputLocked && !InPractice && !PauseOpen && Battle.NextStage()) EnterBattle();
        }

        private void EnterBattle()
        {
            ViewedSide = Battle.Player.At.side;
            FocusId = -1;
            Threat = ThreatMode.Off;
            Hovered = null;
            AugmentHint = "";
            view.ResetActors();
            ClearSelection();
            StartCoroutine(PlayerMotion());
        }

        // 열람하는 면만 변경한다. 실제 유닛 이동은 전투 규칙에서 처리한다.
        public void InspectSide(int side)
        {
            if (!CanInteractBattle || Battle.ChoosingReroll || side is not (0 or 1) ||
                InPractice && GuideStep != FirstBattleGuide.Step.Ready &&
                (Battle.DraftPending || GuideStep != FirstBattleGuide.Step.InspectBack || side != 1)) return;
            ViewedSide = side;
            if (!Battle.DraftPending) guide.Inspected(side);
            Hovered = null;
            Refresh();
        }

        public void ClickMiniCell(Cell at)
        {
            var ally = Battle.AllyAt(at);
            if (ally != null && Battle.Party.Count > 1) SelectAlly(ally.Id);
            else InspectSide(at.side);
        }

        public void SelectAlly(int id)
        {
            if (InputLocked || PauseOpen || HelpOpen || SettingsOpen || InPractice || !Battle.SelectAlly(id)) return;
            ClearSelection(keepDice: true);
            ViewedSide = Battle.Player.At.side;
            Hovered = null;
            Refresh();
        }

        public void HoverCell(Cell at)
        {
            if (!CanAct && !CanChooseDice) return;
            Hovered = at;
            Refresh();
        }
        public void ExitCell(Cell at) { if (Hovered == at) { Hovered = null; Refresh(); } }

        public void SelectEnemy(Enemy enemy)
        {
            if (!CanInspectEnemy) return;
            FocusEnemy(enemy);
            Refresh();
        }

        private void FocusEnemy(Enemy enemy)
        {
            if (!CanInspectEnemy) return;
            if (FocusId == enemy.Id) { FocusId = -1; Threat = ThreatMode.Off; return; }
            FocusId = enemy.Id;
            if (Threat is ThreatMode.Off or ThreatMode.All) Threat = ThreatMode.Attack;
            if (!enemy.MirrorBoss) ViewedSide = enemy.At.side;
            if (!Battle.DraftPending && enemy.At.side == Battle.Player.At.side) guide.InspectedEnemy();
        }

        public void HoverAugment(string description) { if (AugmentHint != description) { AugmentHint = description; Refresh(); } }
        public void ClearFocus() { FocusId = -1; Threat = ThreatMode.Off; Refresh(); }

        public void ToggleBossRanges()
        {
            if (!CanInspectEnemy || !Battle.Alive.Any(enemy => enemy.Boss)) return;
            ShowBossRanges = !ShowBossRanges;
            Refresh();
        }

        public void SetThreat(ThreatMode mode)
        {
            if (!CanInspectEnemy) return;
            if (mode != ThreatMode.All && !Battle.Alive.Any(e => e.Id == FocusId)) return;
            Threat = Threat == mode ? ThreatMode.Off : mode;
            Refresh();
        }

        public void SetSpeed(int value)
        {
            if (value is not (1 or 2 or 4)) return;
            if (InPractice) practiceSpeed = value;
            else settings.SetPlaybackSpeed(value);
            Refresh();
        }

        public bool RequestEndTurn()
        {
            if (!CanEndTurn) return false;
            PlayClick();
            ClearSelection();
            Hovered = null;
            StartCoroutine(EnemyMotion());
            return true;
        }

        public void ChooseReward(string id) { if (!InputLocked && !PauseOpen && Battle.ChooseReward(id)) Refresh(); }
        public void Recruit(string id)
        {
            if (!InputLocked && !PauseOpen && Battle.Recruit(id)) EnterBattle();
        }
        public void ToggleCard(string id) { if (!InputLocked && !PauseOpen && Battle.ToggleCard(id)) Refresh(); }
        public void OpenHelp() { if (!InputLocked) { HelpOpen = true; Refresh(); } }
        public void OpenSettings()
        {
            if (InputLocked && !PauseOpen || SettingsOpen) return;
            PlayClick();
            SettingsOpen = true;
            Refresh();
        }

        public void CloseOverlay()
        {
            if (SettingsOpen) settings.Save();
            HelpOpen = SettingsOpen = false;
            Refresh();
        }

        public void PlayClick() => audioPlayer.Click();

        public void OpenPause()
        {
            if (!CanPause || PauseOpen) return;
            PlayClick();
            PauseOpen = true;
            Refresh();
        }

        public void Resume()
        {
            PauseOpen = false;
            Leave = LeaveChoice.None;
            Refresh();
        }

        public void AskToLeave(LeaveChoice choice)
        {
            if (!PauseOpen) return;
            Leave = choice;
            Refresh();
        }

        public void CancelLeave()
        {
            if (Leave == LeaveChoice.NewRun) Resume();
            else AskToLeave(LeaveChoice.None);
        }

        public void ConfirmLeave()
        {
            if (!PauseOpen) return;
            if (Leave == LeaveChoice.NewRun)
            {
                PauseOpen = false;
                Leave = LeaveChoice.None;
                BeginRun(false);
                return;
            }
            PersistCampaign();
            if (Leave == LeaveChoice.Title) ReturnToTitle();
            else if (Leave == LeaveChoice.Quit) Application.Quit();
        }

        public string Prompt
        {
            get
            {
                if (Battle.Phase != Phase.Battle) return "";
                if (Battle.Pursuer is Enemy pursuer && SelectedCard == null)
                    return GameLanguage.Format("{0} 추적 중 · 이번 턴 공격 없음", GameLanguage.Text(pursuer.Type.name));
                if (Battle.ResonanceCancelled) return GameLanguage.Text("공명 공격이 취소되었습니다.");
                var keeper = Battle.StageIndex == 3 ? Battle.ActiveBossPattern(Battle.Enemies.FirstOrDefault()) : null;
                if (keeper is { shape: "collapse", backShape: "diagonals" })
                    return GameLanguage.Text("앞면은 십자, 뒷면은 대각선 공격입니다.");
                if (Battle.ChapterNumber <= 2 && Battle.AtPagePassage && Battle.TearError().Length == 0 &&
                    Battle.FlipAttackBonus > 0 && SelectedCard == null)
                    return GameLanguage.Format("무료 전환 → 도착한 면에서 이번 턴 첫 공격 +{0}", Battle.FlipAttackBonus);
                if (Battle.ChapterNumber == 2 && Battle.PageNumber == 1 && Battle.Turn == 1)
                    return GameLanguage.English ? "Select an ally to use their cards. Dice are shared." : "아군을 누르면 그 아군의 카드를 써요. 주사위는 함께 써요.";
                if (Battle.ChapterNumber == 2 && Battle.Alive.Any(e => e.Twin) && Battle.Turn <= 2)
                    return GameLanguage.Text("같은 턴에 양쪽 보스에게 체력 피해를 주면 공명 공격이 취소됩니다.");
                if (Battle.StageIndex == 0 && Battle.Turn == 1 && DieIndex >= 0 && !Battle.Used.Contains("attack"))
                    return GameLanguage.Text("기본 공격의 ‘양면 관통’으로 가까운 뒷면의 적을 공격할 수 있어요.");
                if (Battle.StageIndex == 2 && Battle.Turn == 1)
                    return GameLanguage.English ? "Enemies on ink take damage at turn end" : "턴이 끝날 때 잉크 위의 적은 피해를 받아요.";
                if (Battle.Turn <= 2 && keeper?.shape == "crossLines")
                    return GameLanguage.Text("뒤집기 전에 도착할 면의 위험 칸도 확인하세요.");
                if (Battle.FlipAttackBonus > 0 && SelectedCard == null && Battle.CanFlip(Battle.Player))
                    return GameLanguage.English ? $"Flip, then attack this turn for +{Battle.FlipAttackBonus} on the first hit" : $"뒤집은 턴에 첫 공격 피해 +{Battle.FlipAttackBonus}";
                return "";
            }
        }
    }
}
