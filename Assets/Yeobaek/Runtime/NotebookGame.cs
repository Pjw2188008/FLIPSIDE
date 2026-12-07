using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    public sealed partial class NotebookGame : MonoBehaviour
    {
        [SerializeField] private TextAsset rulesFile;
        [SerializeField] private bool fixedSeed;
        [SerializeField] private uint seed = 42;

        public Battle Battle { get; private set; }
        public int ViewedSide { get; private set; }
        public int Speed { get; private set; } = 1;
        public bool InputLocked { get; private set; }

        private Rules rules;
        private int die = -1, selectedOption = -1, focusedEnemy = -1;
        private string selectedCard, lastCard;
        private bool piercing, allDanger, showMove = true, showNow = true, showAfter = true;
        private bool help, fullLog;
        private Vector2 scroll;
        private TurnFrame frame;
        private float motion, motionDuration;
        private BattleEvent[] flashes = Array.Empty<BattleEvent>();
        private BattleEvent movement, strike;
        private Action pending;
        private string feedback;
        private bool openingHintShown, inkHintShown, bossHintShown, showInkHint, showBossHint;

        private void Awake()
        {
            var asset = rulesFile != null ? rulesFile : Resources.Load<TextAsset>("YeobaekRules");
            rules = JsonUtility.FromJson<Rules>(asset.text);
            Battle = new Battle(rules);
            InitialisePaper();
        }

        private void OnDestroy() => ReleasePaper();

        public void StartRun()
        {
            if (InputLocked || Battle.Phase is not (Phase.Title or Phase.Won or Phase.Lost)) return;
            Battle = new Battle(rules, fixedSeed ? seed : (uint?)null);
            openingHintShown = inkHintShown = bossHintShown = showInkHint = showBossHint = false;
            help = fullLog = false;
            EnterBattle(() => Battle.StartStage());
        }

        public void InspectSide(int side)
        {
            if (!InputLocked && Battle.Phase == Phase.Battle && side is 0 or 1) ViewedSide = side;
        }

        private void EnterBattle(Action enter)
        {
            enter();
            ViewedSide = Battle.Player.At.side;
            focusedEnemy = -1;
            lastCard = null;
            ClearSelection();
            StartCoroutine(PlayerMotion());
        }

        private void ClearSelection()
        {
            die = selectedOption = -1;
            selectedCard = feedback = null;
            piercing = false;
        }

        private void SelectDie(int index)
        {
            if (Preview()?.Options.FindIndex(o => o.Die == index) is int choice && choice >= 0)
            {
                selectedOption = choice;
                return;
            }
            die = die == index ? -1 : index;
            selectedOption = -1;
            feedback = null;
        }

        private ActionPreview Preview() => selectedCard == null ? null : Battle.Describe(selectedCard, die, piercing);

        private void SelectCard(string id)
        {
            if (selectedCard == id) { selectedCard = null; selectedOption = -1; return; }
            selectedCard = id;
            selectedOption = -1;
            piercing = id == "attack" && Preview().Reason.Length > 0 && Battle.Describe(id, die, true).Reason.Length == 0;
            var card = rules.Card(id);
            if (card.cross || id == "pierce" || piercing) ViewedSide = Battle.Player.At.Reverse.side;
            else if (id != "ink") ViewedSide = Battle.Player.At.side;
            feedback = null;
        }

        private void SetAttackMode(bool enabled)
        {
            piercing = enabled;
            selectedOption = -1;
            ViewedSide = enabled ? Battle.Player.At.Reverse.side : Battle.Player.At.side;
        }

        private void SelectTile(Cell q)
        {
            var preview = Preview();
            int option = preview?.Match(q) ?? -1;
            if (preview != null)
            {
                selectedOption = option;
                feedback = option < 0 && preview.Reason.Length == 0 ? "강조된 칸을 선택하세요." : null;
                return;
            }
            var enemy = Battle.FoeAt(q);
            if (enemy != null) focusedEnemy = focusedEnemy == enemy.Id ? -1 : enemy.Id;
            var tile = rules.Terrain(Battle.TerrainAt(q));
            feedback = tile == null ? null : $"{tile.name} · {tile.description}";
        }

        private void Apply(int option)
        {
            if (InputLocked || !Battle.Use(selectedCard, die, option, piercing)) return;
            lastCard = selectedCard;
            if (Battle.Events.Any(e => e.Kind == "flip")) ViewedSide = Battle.Player.At.side;
            ClearSelection();
            StartCoroutine(PlayerMotion());
        }

        private void UseTear()
        {
            if (InputLocked || !Battle.Tear()) return;
            ViewedSide = Battle.Player.At.side;
            ClearSelection();
            StartCoroutine(PlayerMotion());
        }

        public bool RequestEndTurn()
        {
            if (InputLocked || Battle.Phase != Phase.Battle) return false;
            ClearSelection();
            lastCard = null;
            StartCoroutine(EnemyMotion());
            return true;
        }

        public void SetSpeed(int value)
        {
            if (value is 1 or 2 or 4) Speed = value;
        }

        private void SetFlashes()
        {
            flashes = Battle.Events.ToArray();
            movement = flashes.FirstOrDefault(e => e.Kind is "move" or "flip" or "push");
            strike = flashes.FirstOrDefault(e => e.Kind == "attack");
        }

        private IEnumerator PlayerMotion()
        {
            InputLocked = true;
            SetFlashes();
            float duration = flashes.Any(e => e.Kind is "boss" or "phase" or "clear") ? .62f :
                movement?.Kind == "move" ? Mathf.Min(.52f, .11f * movement.Tiles.Length + .09f) : .29f;
            yield return Animate(duration);
            ClearMotion();
            InputLocked = false;
        }

        private IEnumerator EnemyMotion()
        {
            InputLocked = true;
            foreach (var step in Battle.EnemyTurn())
            {
                frame = step;
                SetFlashes();
                float duration = step.Kind switch
                {
                    "move" => .16f, "flip" => .25f, "attack" => .3f, "impact" => .23f,
                    "guard" or "settle" => .24f, _ => .12f
                };
                yield return Animate(duration);
            }
            frame = null;
            SetFlashes();
            if (flashes.Length > 0) yield return Animate(flashes.Any(e => e.Kind is "clear" or "phase") ? .62f : .29f);
            ClearMotion();
            InputLocked = false;
        }

        private IEnumerator Animate(float duration)
        {
            motion = 0;
            motionDuration = duration;
            while (motion < motionDuration)
            {
                yield return null;
                motion += Time.unscaledDeltaTime * Speed;
            }
        }

        private void ClearMotion()
        {
            flashes = Array.Empty<BattleEvent>();
            movement = strike = null;
            motion = motionDuration = 0;
        }

        private float Progress => motionDuration <= 0 ? 1 : Mathf.Clamp01(motion / motionDuration);

        private string Tutorial()
        {
            if (Battle.StageIndex == 0 && !openingHintShown)
            {
                if (Battle.Turn > 1 || Battle.Used.Contains("attack")) openingHintShown = true;
                else if (die >= 0) return "기본 공격에서 ‘양면 관통’을 고르면 가까운 뒷면의 적을 공격할 수 있어요.";
            }
            if (Battle.StageIndex == 2 && !inkHintShown && Battle.Turn == 1)
            {
                inkHintShown = showInkHint = true;
            }
            if (showInkHint && Battle.Turn > 1) showInkHint = false;
            if (Battle.StageIndex == 2 && showInkHint) return "적을 잉크 번짐 칸에 남겨 두면 턴 정산 때 지형 피해를 줄 수 있어요.";
            if (Battle.StageIndex == 3)
            {
                if (Battle.BossWarning(Battle.Enemies[0]) == "엇갈린 줄" && !bossHintShown) bossHintShown = showBossHint = true;
                if (showBossHint && Battle.BossWarning(Battle.Enemies[0]) == "엇갈린 줄")
                    return "뒤집기 전에 도착할 면의 위험 칸도 확인하세요.";
            }
            return "";
        }
    }
}
