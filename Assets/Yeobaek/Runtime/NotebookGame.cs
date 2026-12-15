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
    public sealed class NotebookGame : MonoBehaviour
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
        [Min(.01f)] [SerializeField] private float enemyStep = .16f;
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
        public enum LeaveChoice { None, Title, Quit }
        public enum ThreatMode { Off, Attack, Movement, AfterMove, All }
        public ThreatMode Threat { get; private set; }
        public bool ShowBossRanges { get; private set; } = true;
        public Battle Battle { get; private set; }
        public int ViewedSide { get; private set; }
        public int Speed { get; private set; } = 1;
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
        public bool CanConfirmDice => CanChooseDice && draftSelection.Count == Battle.DiceToKeep;
        public bool IsPracticeDraftDie(int index) => InPractice && Battle.DraftPending &&
            index == DraftSelectedCount && index < Battle.DiceToKeep;
        public bool CanToggleDraftDie(int index) => CanChooseDice && index >= 0 && index < Battle.RolledDice.Count &&
            (!InPractice || IsPracticeDraftDie(index));
        public int DraftSelectedCount => draftSelection.Count;
        public bool IsDraftSelected(int i) => draftSelection.Contains(i);
        private readonly HashSet<int> draftSelection = new HashSet<int>();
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
            }
            if (keyboard.spaceKey.wasPressedThisFrame && CanAct &&
                EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>() == null)
                RequestEndTurn();
        }

        private void Refresh()
        {
            if (CanInteractBattle && view.CanTurnPage && view.PresentedSide != ViewedSide)
                StartCoroutine(BrowsePage());
            else view.Render();
        }

        private IEnumerator BrowsePage()
        {
            InputLocked = true;
            yield return TurnPaper(view.PresentedSide, false);
            Unlock();
        }

        public void RefreshLanguage()
        {
            view.ApplyStaticLanguage();
            Refresh();
        }

        public void StartRun() => BeginRun(false);
        public void StartTutorial() => BeginRun(true);

        private void BeginRun(bool tutorial)
        {
            if (InputLocked || SettingsOpen || HelpOpen || PauseOpen || Battle.Phase is not (Phase.Title or Phase.Won or Phase.Lost)) return;
            PlayClick();
            if (!tutorial && PlayerPrefs.GetInt(FirstBattleGuide.CompletedKey, 0) == 1) { StartCampaign(); return; }

            var rules = catalog.CreateRules();
            rules.tactics.rotateStarterConditions = false;
            var practice = practiceStage.ToRules();
            guide.Begin(practice.start, rules.tactics);
            rules.stages = new[] { practice };
            rules.chapters = Array.Empty<CampaignStage>();
            Battle = new Battle(rules, 42);
            Battle.StartStage();
            Battle.InjectPracticeDraft(3, 4, guide.AdjustmentPractice ? 1 : 2, 6, 5, 5);
            audioPlayer.SetMenuMusic(false);
            EnterBattle();
        }

        private void StartCampaign()
        {
            guide.Reset();
            Battle = new Battle(catalog.CreateRules(), fixedSeed ? seed : (uint?)null, varyEncounters: !fixedSeed);
            Battle.StartStage();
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
            ClearSelection();
            Refresh();
            return true;
        }

        public bool RestoreDeveloperHealth()
        {
            if (!CanEditDeveloperBattle || !Battle.RestoreDeveloperHealth()) return false;
            Refresh();
            return true;
        }

        public bool ClearDeveloperEncounter()
        {
            if (!CanEditDeveloperBattle || !Battle.ClearDeveloperEncounter()) return false;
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

        public void ToggleDraftDie(int index)
        {
            if (!CanToggleDraftDie(index)) return;
            inspectedDraft = index;
            if (!draftSelection.Remove(index) && draftSelection.Count < Battle.DiceToKeep)
                draftSelection.Add(index);
            PlayClick();
            Refresh();
        }

        public void HoverDraftDie(int index)
        {
            if (!CanChooseDice || hoveredDraft == index) return;
            hoveredDraft = index;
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
                if (!PauseOpen && !SettingsOpen && !HelpOpen) time -= Time.unscaledDeltaTime;
            }
            Battle.ConfirmDice(draftSelection);
            if (InPractice) ViewedSide = Battle.Player.At.side;
            ClearDraft();
            InputLocked = false;
            Refresh();
        }

        private void ClearDraft()
        {
            draftSelection.Clear();
            hoveredDraft = inspectedDraft = -1;
        }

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
                extraDice.Clear();
                option = -1;
                feedback = null;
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
            option = -1;
            extraDice.Clear();
            feedback = null;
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
            option = -1;
            feedback = null;
            extraDice.Clear();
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
            option = -1;
            extraDice.Clear();
            feedback = null;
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
            if (value is 1 or 2 or 4) { Speed = value; Refresh(); }
        }

        public void CancelSelection() { if (CanAct) { ClearSelection(); Refresh(); } }
        private void ClearSelection(bool keepDice = false)
        {
            if (!keepDice)
            {
                ClearDraft();
                DieIndex = -1;
            }
            option = -1;
            SelectedCard = HoveredCard = null;
            feedback = null;
            extraDice.Clear();
            FreeMoveSelected = FreeFlipSelected = AdjustOpen = piercing = false;
        }

        // Only a deliberate selection can commit an action. Hover, resume and
        // settings changes must never spend a die.
        private void FinishSelection()
        {
            if (settings.InstantActions && CanApply)
            {
                var action = Preview;
                // Keep Confirm available to stop early on optional multi-die cards.
                if (action.ExtraTargets <= extraDice.Count || action.Options.Count <= 1 + extraDice.Count)
                {
                    ApplySelection();
                    return;
                }
            }
            Refresh();
        }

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

        public void CancelLeave() => AskToLeave(LeaveChoice.None);

        public void ConfirmLeave()
        {
            if (!PauseOpen) return;
            if (Leave == LeaveChoice.Title) ReturnToTitle();
            else if (Leave == LeaveChoice.Quit) Application.Quit();
        }

        private IEnumerator PlayerMotion()
        {
            InputLocked = true;
            Flashes = Battle.Events.ToArray();
            var movement = Flashes.FirstOrDefault(e => e.Kind == "move");
            var flip = Flashes.FirstOrDefault(e => e.Kind == "flip");
            if (flip?.From is Cell from && view.CanTurnPage)
            {
                yield return TurnPaper(from.side, true);
                Unlock();
                yield break;
            }
            float duration = Flashes.Any(e => e.Kind is "boss" or "phase" or "clear") ? bannerTime :
                movement != null ? playerStep * movement.Tiles.Length :
                Flashes.Any(e => e.Kind == "flip") ? pageTurnTime :
                Flashes.Any(e => e.Kind == "roll") ? rollTime :
                Flashes.Any(e => e.Kind == "attack") ? Mathf.Max(attackTime, damageTime) : damageTime;
            yield return Animate(duration, movement);
            Unlock();
        }

        private IEnumerator EnemyMotion()
        {
            InputLocked = true;
            var selectedBeforeTurn = Battle.Player;
            foreach (var frame in Battle.EnemyTurn())
            {
                Frame = frame;
                Flashes = Battle.Events.ToArray();
                float duration = frame.Kind switch
                {
                    "move" => enemyStep, "flip" => pageTurnTime, "attack" => attackTime,
                    "impact" or "guard" or "settle" or "summon" => damageTime, _ => framePause
                };
                yield return Animate(duration, null);
            }
            Frame = null;
            if (Battle.Player != selectedBeforeTurn) ViewedSide = Battle.Player.At.side;
            if (GuideStep == FirstBattleGuide.Step.EndTurn && Battle.Phase == Phase.Battle)
            {
                Battle.InjectPracticeDraft(3, 4, guide.FlipDie, 2, 5, 5);
                guide.TurnFinished();
            }
            Flashes = Battle.Events.ToArray();
            if (Flashes.Length > 0) yield return Animate(Flashes.Any(e => e.Kind is "phase" or "clear") ? bannerTime : rollTime, null);
            Unlock();
        }

        private IEnumerator Animate(float duration, BattleEvent movement)
        {
            var profile = view.Presentation;
            bool enhanced = profile != null && profile.enhanced;
            var attack = Flashes.FirstOrDefault(e => e.Kind == "attack");
            bool attacking = Frame?.Kind == "attack" || attack != null;
            bool text = Flashes.Any(e => e.Kind is "damage" or "heal" or "shield" or "absorb");
            bool strong = enhanced && (Frame?.Enemy?.Boss == true && Frame.Kind is "attack" or "impact" ||
                Flashes.Any(e => e.Kind == "damage" && e.Amount >= profile.strongDamage));
            float contact = 0;
            if (enhanced)
            {
                if (attacking)
                {
                    float speed = Mathf.Max(.5f, profile.attackSpeed);
                    contact = (Frame?.Style ?? attack?.Detail) == "projectile" ? .035f + profile.projectileSeconds / speed : .11f / speed;
                    duration = Mathf.Max(contact + .09f, duration / speed);
                }
                if (text) duration = Mathf.Max(duration, (attack == null ? 0 : contact) + profile.damageTextSeconds);
                if (profile.erase && Flashes.Any(e => e.Kind is "erase" or "knockout" or "boss"))
                    duration = Mathf.Max(duration, (attack == null ? 0 : contact) + profile.eraseSeconds * profile.bossEraseScale);
            }
            Refresh();
            view.StartAnimation(Frame, Flashes, contact, strong);
            audioPlayer.PlayBattle(Frame, Flashes);
            bool impactPlayed = false;
            for (float elapsed = 0; elapsed < duration;)
            {
                while (PauseOpen || SettingsOpen) yield return null;
                if (!impactPlayed && elapsed >= (attack == null ? 0 : contact) && text)
                {
                    impactPlayed = true;
                    if (enhanced) audioPlayer.PlayImpact(Flashes);
                    if (strong && profile.strongImpacts && profile.hitStopSeconds > 0 && Flashes.Any(e => e.Kind == "damage"))
                    {
                        view.Animate(Frame, movement, elapsed, duration, strong, contact);
                        for (float hold = 0; hold < profile.hitStopSeconds;)
                        {
                            yield return null;
                            if (!PauseOpen && !SettingsOpen) hold += Time.unscaledDeltaTime * Speed * presentationSpeed;
                        }
                        while (PauseOpen || SettingsOpen) yield return null;
                    }
                }
                view.Animate(Frame, movement, elapsed, duration, strong, contact);
                yield return null;
                if (!PauseOpen && !SettingsOpen) elapsed += Time.unscaledDeltaTime * Speed * presentationSpeed;
            }
            while (PauseOpen || SettingsOpen) yield return null;
            view.Animate(Frame, movement, duration, duration, strong, contact);
        }

        private IEnumerator TurnPaper(int fromSide, bool withEffects)
        {
            while (PauseOpen || SettingsOpen) yield return null;
            yield return new WaitForEndOfFrame();
            while (PauseOpen || SettingsOpen) yield return null;
            bool captured = view.CapturePage(fromSide);
            if (!captured && withEffects)
            {
                yield return Animate(pageTurnTime, null);
                yield break;
            }
            Refresh();
            if (!captured) yield break;
            audioPlayer.PlayPageFlip();
            float duration = Mathf.Max(.01f, view.Presentation.turnSeconds);
            if (withEffects)
            {
                view.StartAnimation(null, Flashes, 0, false);
                audioPlayer.PlayImpact(Flashes);
            }
            for (float elapsed = 0; elapsed < duration;)
            {
                while (PauseOpen || SettingsOpen) yield return null;
                view.AnimatePage(elapsed / duration);
                if (withEffects) view.Animate(null, null, elapsed, duration, false, 0);
                yield return null;
                if (!PauseOpen && !SettingsOpen) elapsed += Time.unscaledDeltaTime * Speed * presentationSpeed;
            }
            while (PauseOpen || SettingsOpen) yield return null;
            view.FinishPage();
        }

        private void Unlock()
        {
            Flashes = Array.Empty<BattleEvent>();
            InputLocked = false;
            if (Battle.Phase == Phase.Lost) audioPlayer.PlayDefeat();
            view.ClearEffects();
            Refresh();
        }

        private static Target GetOption(ActionPreview a, int index)
            => a != null && index >= 0 && index < a.Options.Count ? a.Options[index] : null;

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
                    return GameLanguage.Text("아군을 선택해 장착 카드를 바꿔 보세요. 주사위는 공용입니다. 양면 공격은 반대 면까지 닿습니다.");
                if (Battle.ChapterNumber == 2 && Battle.Alive.Any(e => e.Twin) && Battle.Turn <= 2)
                    return GameLanguage.Text("같은 턴에 양쪽 보스에게 체력 피해를 주면 공명 공격이 취소됩니다.");
                if (Battle.StageIndex == 0 && Battle.Turn == 1 && DieIndex >= 0 && !Battle.Used.Contains("attack"))
                    return GameLanguage.Text("기본 공격의 ‘양면 관통’으로 가까운 뒷면의 적을 공격할 수 있어요.");
                if (Battle.StageIndex == 2 && Battle.Turn == 1)
                    return GameLanguage.Text("적을 잉크 위에 남겨 두면 턴 정산 때 지형 피해를 줄 수 있어요.");
                if (Battle.Turn <= 2 && keeper?.shape == "crossLines")
                    return GameLanguage.Text("뒤집기 전에 도착할 면의 위험 칸도 확인하세요.");
                if (Battle.FlipAttackBonus > 0 && SelectedCard == null)
                    return GameLanguage.Format("페이지를 넘긴 아군은 이번 턴 도착한 면에서 첫 공격 피해 +{0}", Battle.FlipAttackBonus);
                return "";
            }
        }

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
            if (target == null)
                return feedback?.Invoke() ?? (action.Options.Any(o => o.Die >= 0) ? GameLanguage.Text("바꿀 주사위를 누르세요.") : "");
            if (target.Die >= 0 && action.ExtraTargets > extraDice.Count)
                return GameLanguage.Text("추가 대상 선택 가능");
            if (target.EchoTiles?.Length > 0)
                return GameLanguage.Format("반향 · 반대 면 대응 칸 {0}개", target.EchoTiles.Length);
            if (target.Hits?.Any(hit => hit.ShieldBypass > 0 && hit.Enemy.Shield > 0) == true)
                return GameLanguage.Format("보호막 {0}까지 무시", target.Hits.Max(hit => hit.ShieldBypass));
            if (target.At is Cell at)
            {
                if (Battle.TerrainAt(at) == "stain")
                    return GameLanguage.Format("턴 정산 피해 {0}", Battle.Rules.Terrain("stain").value);
                if (action.Card.Cross && Battle.Alive.Any(e => Battle.EnemyRanges(e).After.Contains(at)))
                    return GameLanguage.Text("도착할 면에 위험 지역 존재");
            }
            return "";
        }
    }
}
