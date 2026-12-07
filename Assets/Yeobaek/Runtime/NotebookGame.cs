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
        public FirstBattleGuide.Step GuideStep => Battle.Phase == Phase.Battle || Battle.Phase == Phase.Enemy
            ? guide.GetStep(DieIndex, Preview, CanApply) : FirstBattleGuide.Step.None;
        public Battle Battle { get; private set; }
        public int ViewedSide { get; private set; }
        public int Speed { get; private set; } = 1;
        public bool InputLocked { get; private set; }
        public bool HelpOpen { get; private set; }
        public bool LogOpen { get; private set; }
        public int DieIndex { get; private set; } = -1;
        public string SelectedCard { get; private set; }
        public int FocusId { get; private set; } = -1;
        public bool AllDanger { get; private set; }
        public bool ShowMove { get; private set; } = true;
        public bool ShowNow { get; private set; } = true;
        public bool ShowAfter { get; private set; } = true;
        public Cell? Hovered { get; private set; }
        public string AugmentHint { get; private set; }
        public TurnFrame Frame { get; private set; }
        public BattleEvent[] Flashes { get; private set; } = Array.Empty<BattleEvent>();
        public bool CanAct => !InputLocked && !HelpOpen && !LogOpen && !SettingsOpen && Battle.Phase == Phase.Battle;
        public Enemy HoverEnemy => hoveredEnemy ?? (Hovered.HasValue ? Battle.FoeAt(Hovered.Value) : null);

        public ActionPreview Preview => SelectedCard == null ? null : Battle.Describe(SelectedCard, DieIndex, piercing);
        public Target SelectedTarget => GetOption(Preview, option);
        public Target HoverTarget => Hovered is Cell at && at.side == ViewedSide && Preview is ActionPreview a ? GetOption(a, a.Match(at)) : null;
        public bool CanApply => CanAct && Preview is ActionPreview a && a.Reason.Length == 0 &&
            (option >= 0 || a.Options.Count == 1 && a.Options[0].At == null && a.Options[0].Die < 0);
        public string MotionMessage => Flashes.Any(e => e.Kind == "clear") ? "이 페이지의 적을 모두 처치했습니다." :
            Flashes.Any(e => e.Kind == "phase") ? "보스 2페이즈" :
            Flashes.Any(e => e.Kind == "boss") ? "양면의 관리자 등장" : "";

        private readonly FirstBattleGuide guide = new FirstBattleGuide();
        private int guideFinishedTurn = -1;
        private bool guideTurnPending;
        private int option = -1;
        private bool piercing;
        private Enemy hoveredEnemy;
        private string feedback;

        private void Awake()
        {
            Battle = new Battle(catalog.CreateRules());
            settings.Load();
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
                if (HelpOpen || LogOpen || SettingsOpen) CloseOverlay();
                else CancelSelection();
            }
            if (keyboard.spaceKey.wasPressedThisFrame && CanAct &&
                EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>() == null)
                RequestEndTurn();
        }

        private void Refresh() => view.Render();

        public void StartRun() => BeginRun(false);
        public void StartTutorial() => BeginRun(true);

        private void BeginRun(bool tutorial)
        {
            if (InputLocked || SettingsOpen || HelpOpen || LogOpen || Battle.Phase is not (Phase.Title or Phase.Won or Phase.Lost)) return;
            PlayClick();
            Battle = new Battle(catalog.CreateRules(), fixedSeed ? seed : (uint?)null);
            guide.Begin(tutorial);
            guideFinishedTurn = -1;
            guideTurnPending = false;
            audioPlayer.SetMenuMusic(false);
            Battle.StartStage();
            EnterBattle();
        }

        public void ReturnToTitle()
        {
            if (InputLocked) return;
            Battle = new Battle(catalog.CreateRules());
            ViewedSide = 0;
            FocusId = -1;
            HelpOpen = LogOpen = SettingsOpen = false;
            guide.ResetRun();
            guideFinishedTurn = -1;
            guideTurnPending = false;
            audioPlayer.SetMenuMusic(true);
            hoveredEnemy = null;
            Hovered = null;
            view.ResetActors();
            ClearSelection();
            Refresh();
        }

        public void NextPage()
        {
            if (!InputLocked && Battle.NextStage()) { guide.Finish(); EnterBattle(); }
        }

        private void EnterBattle()
        {
            ViewedSide = Battle.Player.At.side;
            FocusId = -1;
            Hovered = null;
            hoveredEnemy = null;
            AugmentHint = "";
            view.ResetActors();
            ClearSelection();
            StartCoroutine(PlayerMotion());
        }

        public void InspectSide(int side)
        {
            if (!CanAct || side is not (0 or 1)) return;
            ViewedSide = side;
            Hovered = null;
            Refresh();
        }

        public void SelectDie(int index)
        {
            if (!CanAct || index < 0 || index >= Battle.Dice.Length || Battle.Dice[index] == 0) return;
            PlayClick();
            int diceTarget = Preview?.Options.FindIndex(o => o.Die == index) ?? -1;
            if (diceTarget >= 0) option = diceTarget;
            else
            {
                DieIndex = DieIndex == index ? -1 : index;
                option = -1;
                feedback = null;
                if (Preview is ActionPreview a && (a.Pierce || a.Card.cross || a.Card.id == "pierce") &&
                    (a.Options.Count > 0 || a.Blocked.Count > 0)) ViewedSide = Battle.Player.At.Reverse.side;
            }
            Refresh();
        }

        public bool CardAvailable(string id) => Battle.Describe(id, DieIndex).Reason.Length == 0 ||
            id == "attack" && Battle.Describe(id, DieIndex, true).Reason.Length == 0;

        public void SelectCard(string id)
        {
            if (!CanAct) return;
            PlayClick();
            if (SelectedCard == id)
            {
                SelectedCard = null;
                piercing = false;
            }
            else
            {
                SelectedCard = id;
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
            if (!CanAct || index < 0 || index >= Battle.Dice.Length || Battle.Dice[index] == 0) return;
            DieIndex = index;
            SelectedCard = null;
            SelectCard(card);
        }

        public void SetAttackMode(bool enabled)
        {
            if (!CanAct || SelectedCard != "attack") return;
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
                if (option >= 0) PlayClick();
                feedback = option < 0 && preview.Reason.Length == 0 ? "강조된 칸을 선택하세요." : null;
            }
            else
            {
                var enemy = Battle.FoeAt(at);
                if (enemy != null) CompleteThreatStep();
                FocusId = enemy != null && FocusId != enemy.Id ? enemy.Id : -1;
                var tile = Battle.Rules.Terrain(Battle.TerrainAt(at));
                feedback = tile == null ? null : $"{tile.name} · {tile.description}";
            }
            Refresh();
        }

        public void HoverCell(Cell at)
        {
            if (!CanAct) return;
            Hovered = at;
            if (Battle.FoeAt(at) != null) CompleteThreatStep();
            Refresh();
        }
        public void ExitCell(Cell at) { if (Hovered == at) { Hovered = null; Refresh(); } }

        public void SelectEnemy(Enemy enemy)
        {
            if (!CanAct) return;
            CompleteThreatStep();
            FocusId = FocusId == enemy.Id ? -1 : enemy.Id;
            if (FocusId >= 0 && !enemy.Boss) ViewedSide = enemy.At.side;
            Refresh();
        }

        public void HoverEnemyRow(Enemy enemy)
        {
            if (!CanAct || hoveredEnemy == enemy) return;
            hoveredEnemy = enemy;
            CompleteThreatStep();
            Refresh();
        }
        public void ExitEnemyRow(Enemy enemy) { if (hoveredEnemy == enemy) { hoveredEnemy = null; Refresh(); } }
        public void HoverAugment(string description) { if (AugmentHint != description) { AugmentHint = description; Refresh(); } }
        public void ClearFocus() { FocusId = -1; hoveredEnemy = null; Refresh(); }
        public void ToggleAllDanger()
        {
            AllDanger = !AllDanger;
            if (AllDanger && Battle.Alive.Any()) CompleteThreatStep();
            Refresh();
        }
        public void ToggleRange(Marker range)
        {
            if (range == Marker.Move) ShowMove = !ShowMove;
            else if (range == Marker.Now) ShowNow = !ShowNow;
            else if (range == Marker.After) ShowAfter = !ShowAfter;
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
            SelectedCard = feedback = null;
            piercing = false;
        }

        public void ApplySelection()
        {
            if (!CanApply || !Battle.Use(SelectedCard, DieIndex, Mathf.Max(option, 0), piercing)) return;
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
            if (!CanAct) return false;
            PlayClick();
            guideTurnPending = true;
            ClearSelection();
            Hovered = null;
            hoveredEnemy = null;
            StartCoroutine(EnemyMotion());
            return true;
        }

        public void ChooseReward(string id) { if (!InputLocked && Battle.ChooseReward(id)) Refresh(); }
        public void ToggleCard(string id) { if (!InputLocked && Battle.ToggleCard(id)) Refresh(); }
        public void OpenHelp() { if (!InputLocked) { HelpOpen = true; Refresh(); } }
        public void OpenLog() { if (!InputLocked) { LogOpen = true; Refresh(); } }
        public void OpenSettings()
        {
            if (InputLocked || SettingsOpen) return;
            PlayClick();
            SettingsOpen = true;
            Refresh();
        }

        public void CloseOverlay()
        {
            if (SettingsOpen) settings.Save();
            HelpOpen = LogOpen = SettingsOpen = false;
            Refresh();
        }

        public void PlayClick() => audioPlayer.Click();

        public void SkipGuide()
        {
            if (!CanAct) return;
            guide.Finish();
            Refresh();
        }

        private void CompleteThreatStep()
        {
            if (guide.CheckThreat()) guideFinishedTurn = Battle.Turn;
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
                view.Animate(Frame, movement, elapsed / duration);
                yield return null;
            }
            view.Animate(Frame, movement, 1);
        }

        private void Unlock()
        {
            Flashes = Array.Empty<BattleEvent>();
            InputLocked = false;
            if (Battle.Phase == Phase.Lost) audioPlayer.PlayDefeat();
            if (guideTurnPending)
            {
                guideTurnPending = false;
                if (Battle.Phase == Phase.Battle) guide.TurnFinished();
            }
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
                if (Battle.StageIndex == 0 && Battle.Turn == guideFinishedTurn)
                    return "조작 연습 완료! 적의 위험 범위를 계속 확인하며 전투를 이어가세요.";
                if (Battle.StageIndex == 0 && Battle.Turn == 1 && DieIndex >= 0 && !Battle.Used.Contains("attack"))
                    return "기본 공격의 ‘양면 관통’으로 가까운 뒷면의 적을 공격할 수 있어요.";
                if (Battle.StageIndex == 2 && Battle.Turn == 1) return "적을 잉크 위에 남겨 두면 턴 정산 때 지형 피해를 줄 수 있어요.";
                if (Battle.StageIndex == 3 && Battle.Turn <= 2 && Battle.BossWarning(Battle.Enemies.FirstOrDefault()) == "엇갈린 줄")
                    return "뒤집기 전에 도착할 면의 위험 칸도 확인하세요.";
                return "";
            }
        }

        public string DescribeAction(ActionPreview a)
        {
            if (a == null) return feedback ?? (InputLocked ? Frame?.Action ?? "전투 정산 중" :
                Battle.Phase == Phase.Title ? "" : !Battle.Dice.Any(x => x > 0) ? "주사위를 다 썼어요. 턴 종료를 누르면 적이 움직여요." :
                DieIndex < 0 ? "먼저 주사위 하나를 눌러 보세요." : $"주사위 {Battle.Dice[DieIndex]} 선택됨 · 테두리가 강조된 카드를 고르세요.");
            return $"{a.Card.name} · {a.Card.ConditionName} · 눈금 {a.Die} · " +
                (a.Pierce ? "반대 면의 대응 칸과 상하좌우 관통" : a.Card.description) +
                (a.MaxDistance > 0 ? $" · 최대 {a.MaxDistance}칸" : "") +
                (a.Shield > 0 ? $" · 보호막 +{a.Shield}" : "") + (a.Free ? " · 주사위 유지" : "");
        }

        public string DescribeTarget(ActionPreview a, Target target)
        {
            if (a == null) return Battle.TerrainAt(Battle.Player.At) == "tear" ? Battle.TearError() : "";
            if (a.Reason.Length > 0) return a.Reason;
            if (target == null) return feedback ?? (a.Options.Any(o => o.Die >= 0) ? "바꿀 주사위를 누르세요." :
                CanApply ? "행동 실행을 누르세요." : "테두리가 표시된 칸을 누르세요.");
            if (target.Hits != null)
                return string.Join(" / ", target.Hits.Select(h => $"{h.Enemy.Type.name} · " +
                    (h.Kill ? "처치 가능" : $"체력 {h.Enemy.Hp} → {h.Enemy.Hp - h.Lost}") +
                    (h.Absorbed > 0 ? $" · 보호막 {h.Enemy.Shield} → {h.Enemy.Shield - h.Absorbed}" : "") +
                    $" · 피해 {h.Total}" + (h.Weakness > 0 ? $" · 약점 +{h.Weakness}" : "") +
                    (h.Bonuses.Count > 0 ? " · " + string.Join(", ", h.Bonuses.Select(b => $"{Battle.Rules.Augment(b.id).name} +{b.value}")) : "")));
            if (target.Die >= 0) return $"주사위 {Battle.Dice[target.Die]} → {target.Value}";
            if (target.At is Cell q)
                return q + (target.Path != null ? $" · 이동 {target.Path.Length}칸" : "") +
                    (Battle.TerrainAt(q) == "stain" ? $" · 턴 정산 피해 {Battle.Rules.Terrain("stain").value}" : "") +
                    (a.Card.cross && Battle.Alive.Any(e => Battle.EnemyRanges(e).After.Contains(q)) ? " · 도착할 면에 위험 지역 존재" : "");
            return "";
        }
    }
}
