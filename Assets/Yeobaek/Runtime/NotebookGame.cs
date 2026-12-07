using System;
using System.Collections;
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
        public bool CanPause => Battle.Phase is Phase.Battle or Phase.Enemy or Phase.Reward or Phase.Loadout;
        public LeaveChoice Leave { get; private set; }
        public enum LeaveChoice { None, Title, Quit }
        public enum ThreatMode { Off, Attack, Movement, AfterMove, All }
        public ThreatMode Threat { get; private set; }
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
        public bool CanAct => !InputLocked && !HelpOpen && !PauseOpen && !SettingsOpen && Battle.Phase == Phase.Battle;
        public bool CanInspectEnemy => CanAct && (!InPractice || GuideStep is FirstBattleGuide.Step.Threat or FirstBattleGuide.Step.Ready);
        public bool CanEndTurn => CanAct && (!InPractice || GuideStep == FirstBattleGuide.Step.EndTurn);

        public bool FreeMoveSelected { get; private set; }
        public bool AdjustOpen { get; private set; }
        public bool CanOpenAdjustment => CanAct && Battle.Rules.tactics.AdjustmentLimit > 0 &&
            (!InPractice || GuideStep == FirstBattleGuide.Step.Adjust);
        public bool CanAdjust(int direction) => CanOpenAdjustment && AdjustOpen && Battle.CanAdjustDie(DieIndex, direction) &&
            (!InPractice || DieIndex == 1 && direction == 1);
        public bool CanChooseFreeMove => CanAct && AllowsCard("move") &&
            Battle.Describe("move", -1, freeMove: true).Reason.Length == 0;

        public ActionPreview Preview => SelectedCard == null ? null : Battle.Describe(SelectedCard, DieIndex, piercing, FreeMoveSelected);
        public Target SelectedTarget => GetOption(Preview, option);
        public Target HoverTarget => Hovered is Cell at && at.side == ViewedSide && Preview is ActionPreview a ? GetOption(a, a.Match(at)) : null;
        public bool CanApply => CanAct && Preview is ActionPreview a && a.Reason.Length == 0 &&
            (option >= 0 || a.Options.Count == 1 && a.Options[0].At == null && a.Options[0].Die < 0) &&
            AllowsTarget(a, GetOption(a, Mathf.Max(0, option)));
        public string MotionMessage => GameLanguage.Text(Flashes.Any(e => e.Kind == "clear") ? "이 페이지의 적을 모두 처치했습니다." :
            Flashes.Any(e => e.Kind == "phase") ? "보스 2페이즈" :
            Flashes.Any(e => e.Kind == "boss") ? "양면의 관리자 등장" : "");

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

        private void Refresh() => view.Render();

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
            var practice = practiceStage.ToRules();
            guide.Begin(practice.start, rules.tactics);
            rules.stages = new[] { practice };
            Battle = new Battle(rules, 42);
            Battle.StartStage();
            Battle.InjectDice(4, guide.AdjustmentPractice ? 1 : 2, 3);
            audioPlayer.SetMenuMusic(false);
            EnterBattle();
        }

        private void StartCampaign()
        {
            guide.Reset();
            Battle = new Battle(catalog.CreateRules(), fixedSeed ? seed : (uint?)null);
            Battle.StartStage();
            audioPlayer.SetMenuMusic(false);
            EnterBattle();
        }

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
            if (!CanAct || side is not (0 or 1)) return;
            ViewedSide = side;
            guide.Inspected(side);
            Hovered = null;
            Refresh();
        }

        public void SelectDie(int index)
        {
            if (!CanAct || index < 0 || index >= Battle.Dice.Length || Battle.Dice[index] == 0 || !AllowsDie(Battle.Dice[index])) return;
            PlayClick();
            int diceTarget = Preview?.Options.FindIndex(o => o.Die == index) ?? -1;
            if (diceTarget >= 0) option = diceTarget;
            else
            {
                DieIndex = DieIndex == index ? -1 : index;
                if (DieIndex >= 0 && !InPractice) FreeMoveSelected = false;
                option = -1;
                feedback = null;
                if (Preview is ActionPreview a && (a.Pierce || a.Card.cross || a.Card.id == "pierce") &&
                    (a.Options.Count > 0 || a.Blocked.Count > 0)) ViewedSide = Battle.Player.At.Reverse.side;
            }
            Refresh();
        }

        public bool AllowsDie(int value) => !InPractice || value == guide.RequiredDie;
        public bool AllowsCard(string id) => guide.AllowsCard(id);
        public bool AllowsTarget(ActionPreview action, Target target) => guide.AllowsAction(action, target);

        public bool CardAvailable(string id) => AllowsCard(id) && (Battle.Describe(id, DieIndex).Reason.Length == 0 ||
            id == "move" && CanChooseFreeMove || id == "attack" && Battle.Describe(id, DieIndex, true).Reason.Length == 0);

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
            if (!CanAct || !AllowsCard(id) || !Battle.Loadout.Contains(id) ||
                InPractice && DieIndex < 0 && !(id == "move" && guide.FreeMovePractice)) return;
            PlayClick();
            if (SelectedCard == id)
            {
                SelectedCard = null;
                FreeMoveSelected = piercing = false;
            }
            else
            {
                SelectedCard = id;
                FreeMoveSelected = id == "move" && CanChooseFreeMove && (DieIndex < 0 || InPractice && guide.FreeMovePractice);
                piercing = false;
                var a = Preview;
                if (id == "attack" && a.Reason.Length > 0 && Battle.Describe(id, DieIndex, true).Reason.Length == 0)
                {
                    piercing = true;
                    ViewedSide = Battle.Player.At.Reverse.side;
                }
                else if ((a.Card.cross || id == "pierce") && (a.Options.Count > 0 || a.Blocked.Count > 0))
                    ViewedSide = Battle.Player.At.Reverse.side;
                else if (id != "ink") ViewedSide = Battle.Player.At.side;
            }
            Hovered = null;
            option = -1;
            feedback = null;
            Refresh();
        }

        public void DropDie(string card, int index)
        {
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
            InspectSide(enabled ? Battle.Player.At.Reverse.side : Battle.Player.At.side);
        }

        public void ClickCell(Cell at)
        {
            if (!CanAct) return;
            var preview = Preview;
            if (preview != null)
            {
                option = preview.Match(at);
                if (option >= 0 && !AllowsTarget(preview, GetOption(preview, option))) option = -1;
                if (option >= 0) PlayClick();
                feedback = option < 0 && preview.Reason.Length == 0 ? () => GameLanguage.Text("강조된 칸을 선택하세요.") : null;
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

        public void HoverCell(Cell at)
        {
            if (!CanAct) return;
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
            if (!enemy.Boss) ViewedSide = enemy.At.side;
            if (enemy.At.side == Battle.Player.At.side) guide.InspectedEnemy();
        }

        public void HoverAugment(string description) { if (AugmentHint != description) { AugmentHint = description; Refresh(); } }
        public void ClearFocus() { FocusId = -1; Threat = ThreatMode.Off; Refresh(); }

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
        private void ClearSelection()
        {
            DieIndex = option = -1;
            SelectedCard = null;
            feedback = null;
            FreeMoveSelected = AdjustOpen = piercing = false;
        }

        public void ApplySelection()
        {
            if (!CanApply || !Battle.Use(SelectedCard, DieIndex, Mathf.Max(option, 0), piercing, FreeMoveSelected)) return;
            guide.ActionExecuted();
            if (Battle.Events.Any(e => e.Kind == "flip")) ViewedSide = Battle.Player.At.side;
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
            foreach (var frame in Battle.EnemyTurn())
            {
                Frame = frame;
                Flashes = Battle.Events.ToArray();
                float duration = frame.Kind switch
                {
                    "move" => enemyStep, "flip" => pageTurnTime, "attack" => attackTime,
                    "impact" or "guard" or "settle" => damageTime, _ => framePause
                };
                yield return Animate(duration, null);
            }
            Frame = null;
            if (GuideStep == FirstBattleGuide.Step.EndTurn && Battle.Phase == Phase.Battle)
            {
                Battle.InjectDice(4, guide.FlipDie, 2);
                guide.TurnFinished();
            }
            Flashes = Battle.Events.ToArray();
            if (Flashes.Length > 0) yield return Animate(Flashes.Any(e => e.Kind is "phase" or "clear") ? bannerTime : rollTime, null);
            Unlock();
        }

        private IEnumerator Animate(float duration, BattleEvent movement)
        {
            Refresh();
            view.StartAnimation(Frame, Flashes);
            audioPlayer.PlayBattle(Frame, Flashes);
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime * Speed * presentationSpeed)
            {
                while (PauseOpen || SettingsOpen) yield return null;
                view.Animate(Frame, movement, elapsed / duration);
                yield return null;
            }
            while (PauseOpen || SettingsOpen) yield return null;
            view.Animate(Frame, movement, 1);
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
                if (Battle.StageIndex == 0 && Battle.Turn == 1 && DieIndex >= 0 && !Battle.Used.Contains("attack"))
                    return GameLanguage.Text("기본 공격의 ‘양면 관통’으로 가까운 뒷면의 적을 공격할 수 있어요.");
                if (Battle.StageIndex == 2 && Battle.Turn == 1)
                    return GameLanguage.Text("적을 잉크 위에 남겨 두면 턴 정산 때 지형 피해를 줄 수 있어요.");
                if (Battle.StageIndex == 3 && Battle.Turn <= 2 && Battle.BossWarning(Battle.Enemies.FirstOrDefault()) == "엇갈린 줄")
                    return GameLanguage.Text("뒤집기 전에 도착할 면의 위험 칸도 확인하세요.");
                return "";
            }
        }

        public string DescribeAction(ActionPreview a)
        {
            if (a == null)
            {
                if (feedback != null) return feedback();
                if (InputLocked) return GameLanguage.Text(Frame?.Action ?? "전투 정산 중");
                if (Battle.Phase == Phase.Title) return "";
                if (!Battle.Dice.Any(x => x > 0)) return GameLanguage.Text(CanChooseFreeMove ?
                    "주사위를 다 썼어요. 무료 이동을 사용하거나 턴을 종료하세요." : "주사위를 다 썼어요. 턴 종료를 누르면 적이 움직여요.");
                return DieIndex < 0 ? GameLanguage.Text(CanChooseFreeMove ? "무료 이동을 사용하거나 주사위를 선택하세요." : "먼저 주사위 하나를 눌러 보세요.") :
                    GameLanguage.Format("주사위 {0} 선택됨 · 테두리가 강조된 카드를 고르세요.", Battle.Dice[DieIndex]);
            }
            string label = GameLanguage.Text(a.Card.name);
            if (a.FreeMove)
                return label + " · " + GameLanguage.Text("무료 이동") +
                    (a.MaxDistance > 0 ? " · " + GameLanguage.Format("최대 {0}칸", a.MaxDistance) : "");
            if (a.Die == 0) return label + " · " + GameLanguage.Text(a.Card.description);
            string effect = a.Card.id == "attack"
                ? GameLanguage.Format("일반 피해 {0} · 관통 피해 {1}", Battle.Rules.tactics.Damage(a.Card, a.Die), Math.Max(1, a.Die / 2))
                : GameLanguage.Text(a.Card.id == "guard" ? "기본 방어" : a.Card.description);
            return $"{label} · {GameLanguage.Text(Battle.ConditionName(a.Card))} · " +
                GameLanguage.Format("눈금 {0}", a.Die) + " · " + effect +
                (a.MaxDistance > 0 ? " · " + GameLanguage.Format("최대 {0}칸", a.MaxDistance) : "") +
                (a.Shield > 0 || a.Card.id == "guard" && a.Reason.Length == 0 ? " · " + GameLanguage.Format("보호막 +{0}", a.Shield) : "") +
                (a.Free ? " · " + GameLanguage.Text("주사위 유지") : "");
        }

        public string DescribeTarget(ActionPreview a, Target target)
        {
            if (a == null) return Battle.TerrainAt(Battle.Player.At) == "tear" ? GameLanguage.RuleMessage(Battle.TearError()) : "";
            if (a.Reason.Length > 0) return GameLanguage.RuleMessage(a.Reason);
            if (GuideStep == FirstBattleGuide.Step.Pierce && !a.Pierce) return GameLanguage.Text("양면 관통을 선택하세요.");
            if (target == null) return feedback?.Invoke() ?? GameLanguage.Text(a.Options.Any(o => o.Die >= 0) ? "바꿀 주사위를 누르세요." :
                CanApply ? "행동 실행을 누르세요." : "테두리가 표시된 칸을 누르세요.");
            if (target.Hits != null)
                return string.Join(" / ", target.Hits.Select(h => $"{GameLanguage.Text(h.Enemy.Type.name)} · " +
                    (h.Kill ? GameLanguage.Text("처치 가능") : GameLanguage.Format("체력 {0} → {1}", h.Enemy.Hp, h.Enemy.Hp - h.Lost)) +
                    (h.Absorbed > 0 ? " · " + GameLanguage.Format("보호막 {0} → {1}", h.Enemy.Shield, h.Enemy.Shield - h.Absorbed) : "") +
                    " · " + GameLanguage.Format("피해 {0}", h.Total) +
                    (h.Weakness > 0 ? " · " + GameLanguage.Format("약점 +{0}", h.Weakness) : "") +
                    (h.Bonuses.Count > 0 ? " · " + string.Join(", ", h.Bonuses.Select(b => $"{GameLanguage.Text(Battle.Rules.Augment(b.id).name)} +{b.value}")) : "")));
            if (target.Die >= 0) return GameLanguage.Format("주사위 {0} → {1}", Battle.Dice[target.Die], target.Value);
            if (target.At is Cell q)
                return GameLanguage.Position(q) + (target.Path != null ? " · " + GameLanguage.Format("이동 {0}칸", target.Path.Length) : "") +
                    (Battle.TerrainAt(q) == "stain" ? " · " + GameLanguage.Format("턴 정산 피해 {0}", Battle.Rules.Terrain("stain").value) : "") +
                    (a.Card.cross && Battle.Alive.Any(e => Battle.EnemyRanges(e).After.Contains(q)) ? " · " + GameLanguage.Text("도착할 면에 위험 지역 존재") : "");
            return "";
        }
    }
}
