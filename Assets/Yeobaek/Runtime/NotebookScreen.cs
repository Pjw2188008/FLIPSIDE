using System;
using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    public sealed partial class NotebookGame
    {
        private const int Width = 1600, Height = 900;
        private static readonly Rect MainBoard = R(103, 162, 525, 525);
        private static readonly Rect MiniBoard = R(1054, 158, 175, 175);

        private void OnGUI()
        {
            if (Battle == null) return;
            Fill(R(0, 0, Screen.width, Screen.height), Background);
            float scale = Mathf.Min(Screen.width / (float)Width, Screen.height / (float)Height);
            if (scale <= 0) return;
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - Width * scale) / 2, (Screen.height - Height * scale) / 2, 0),
                Quaternion.identity, new Vector3(scale, scale, 1));
            Fill(R(0, 0, Width, Height), Background);
            pending = null;
            if (Battle.Phase == Phase.Title) DrawTitle();
            else
            {
                using (new GuiEnabled(!help && !fullLog && (Battle.Phase is Phase.Battle or Phase.Enemy || InputLocked)))
                    DrawBattle();
                if (!InputLocked) DrawOverlay();
            }
            GUI.matrix = matrix;
            var act = pending;
            pending = null;
            act?.Invoke();
        }

        private void DrawTitle()
        {
            Grid(R(28, 25, 1544, 850), 24, Hex(0xE2DED1));
            Panel(R(105, 100, 1390, 700));
            Fill(R(118, 102, 42, 698), Hex(0xECE5D5));
            Stroke(new Vector2(184, 100), new Vector2(184, 800), Fade(Red, .4f));
            for (int y = 133; y < 780; y += 48)
            {
                Fill(R(123, y, 16, 13), Hex(0x928C83));
                Fill(R(126, y + 3, 20, 6), Ink);
            }
            Text(R(226, 217, 560, 120), "여백 전술", 84, Ink, true);
            Fill(R(233, 345, 340, 5), Fade(Blue, .46f));
            Text(R(232, 383, 515, 62), "주사위 → 카드 → 칸 → 행동 실행", 28, Blue, true);
            Button(R(231, 505, 270, 58), "게임 시작", StartRun, primary: true);
            Button(R(231, 580, 270, 47), "게임 종료", Application.Quit);
            var front = R(845, 198, 476, 477);
            var back = R(915, 151, 476, 477);
            Panel(back, PalePurple);
            Panel(front, Hex(0xFBF9EC));
            Grid(Inset(back, 11), 43, Fade(Purple, .14f));
            Fill(front, Hex(0xFBF9EC));
            Grid(Inset(front, 10), 45, Fade(Blue, .25f));
            Edge(front, LineColor);
            Icon("hero", R(895, 345, 173, 173), Blue);
            Icon("slime", R(1103, 255, 164, 164), Red);
            Icon("spear", R(1150, 470, 114, 114), Red);
            Icon("cross", R(1024, 510, 58, 58), Purple);
            DrawDie(R(900, 237, 58, 58), 5, false, false);
        }

        private void DrawBattle()
        {
            var preview = Preview();
            var hovered = HoverTile();
            bool unlocked = !InputLocked && Battle.Phase == Phase.Battle;
            var hoveredEnemy = hovered.HasValue ? Battle.FoeAt(hovered.Value) : null;
            for (int i = 0; i < Battle.Enemies.Count; i++)
                if (i < 6 && IsHover(EnemyRow(i)) && Battle.Enemies[i].Hp > 0) hoveredEnemy = Battle.Enemies[i];
            var focus = Battle.Alive.FirstOrDefault(e => e.Id == focusedEnemy) ?? hoveredEnemy;
            if (help || fullLog || Battle.Phase is not (Phase.Battle or Phase.Enemy)) focus = null;
            var danger = Forecast(focus);
            var target = HoverTarget(preview, hovered, unlocked);
            DrawHeader();
            DrawPage(preview, target, danger, focus, unlocked);
            DrawSidebar(preview, danger, focus, unlocked);
            DrawTray(preview, target, unlocked);
            DrawBattleFeedback(hovered, danger);
        }

        private void DrawHeader()
        {
            Fill(R(0, 0, Width, 91), Paper);
            Fill(R(0, 90, Width, 1), LineColor);
            Text(R(31, 13, 215, 56), "여백 전술", 35, Ink, true);
            for (int i = 0; i < rules.stages.Length; i++)
            {
                Rect page = R(231 + i * 151, 24, 143, 42);
                if (i == Battle.StageIndex) Fill(page, PaleBlue);
                Center(page, $"{i + 1:00}  {rules.stages[i].name}", 16,
                    i == Battle.StageIndex ? Blue : i < Battle.StageIndex ? Green : Muted, i == Battle.StageIndex);
            }
            Text(R(862, 19, 94, 27), $"턴 {Battle.Turn:00}", 19, Ink, true);
            Text(R(964, 19, 147, 27), $"체력 {Battle.Player.Hp} / {Battle.Player.Max}", 19, Red, true);
            Fill(R(965, 52, 115, 5), PaleRed);
            Fill(R(965, 52, 115 * Battle.Player.Hp / Battle.Player.Max, 5), Red);
            Text(R(1123, 19, 105, 27), $"보호막 {Battle.Player.Shield}", 19, Teal, true);
            Text(R(1242, 19, 92, 27), $"적 {Battle.Alive.Count()}명", 19, Ink, true);
            Text(R(1346, 19, 112, 27), Cell.SideName(Battle.Player.At.side) + "에 위치", 17, Purple, true);
            Button(R(1472, 24, 99, 39), "조작법", () => OpenOverlay(true), !InputLocked);
        }

        private void DrawPage(ActionPreview preview, Target target, Zone[] danger, Enemy focus, bool unlocked)
        {
            Panel(R(30, 103, 987, 602));
            Fill(R(31, 104, 37, 600), Hex(0xECE4D4));
            for (int y = 123; y < 698; y += 31)
            {
                Fill(R(37, y, 22, 10), Hex(0xB6AB97));
                Stroke(new Vector2(40, y + 4), new Vector2(62, y + 4), Ink, 3);
            }
            Stroke(new Vector2(73, 103), new Vector2(73, 705), Fade(Red, .28f));
            Button(R(103, 114, 104, 30), "앞면", () => InspectSide(0), unlocked, ViewedSide == 0, Blue);
            Button(R(214, 114, 104, 30), "뒷면", () => InspectSide(1), unlocked, ViewedSide == 1, Purple);
            string sideStatus = ViewedSide == Battle.Player.At.side ? "캐릭터가 있는 면" : $"열람 중 · 캐릭터는 {Cell.SideName(Battle.Player.At.side)}";
            Text(R(332, 113, 291, 32), sideStatus, 16, Purple, true);
            for (int i = 0; i < 7; i++)
            {
                Center(R(MainBoard.x + i * 75, 146, 75, 15), (i + 1).ToString(), 12, Muted);
                Center(R(78, MainBoard.y + i * 75, 19, 75), (i + 1).ToString(), 12, Muted);
            }
            bool turnPage = frame == null && flashes.Any(e => e.Kind == "flip");
            var matrix = GUI.matrix;
            if (turnPage && Event.current.type == EventType.Repaint)
                GUIUtility.ScaleAroundPivot(new Vector2(Mathf.Lerp(.79f, 1, Progress), 1), new Vector2(MainBoard.x, MainBoard.center.y));
            DrawBoard(MainBoard, ViewedSide, false, preview, target, danger, focus, unlocked);
            GUI.matrix = matrix;
            Stroke(new Vector2(650, 121), new Vector2(650, 688), LineColor);
            Text(R(674, 128, 322, 40), Battle.Stage.subtitle, 25, Ink, true);
            Text(R(676, 182, 317, 30), "전장 표시", 18, Ink, true);
            Legend("move", "적 이동 거리", 221, Orange);
            Legend("now", "현재 공격 가능", 258, Red);
            Legend("after", "이동 후 공격 가능", 295, Red);
            Legend("pierce", "양면 관통", 332, Purple);
            Legend("cross", "적 양면 전환 위치", 369, Purple);
            Fill(R(676, 410, 287, 1), LineColor);
            string reminder = Tutorial();
            if (reminder.Length > 0)
            {
                Fill(R(674, 428, 295, 89), PaleGold);
                Text(R(687, 432, 266, 76), reminder, 17, Ink, wrap: true);
            }
            if (Battle.TerrainAt(Battle.Player.At) == "tear")
            {
                string reason = Battle.TearError();
                Button(R(674, 530, 295, 42), "찢어진 종이 통과", UseTear, unlocked && reason.Length == 0, true, Purple);
                if (reason.Length > 0) Text(R(674, 577, 294, 48), reason, 15, Purple, wrap: true);
            }
            string action = frame != null ? (frame.Enemy == null ? frame.Action :
                $"{frame.Index} / {frame.Total}  {frame.Enemy.Type.name} · {frame.Action}") :
                flashes.Any(e => e.Kind == "clear") ? "이 페이지의 적을 모두 처치했습니다." :
                flashes.Any(e => e.Kind == "phase") ? "보스 2페이즈" :
                flashes.Any(e => e.Kind == "boss") ? "양면의 관리자 등장" : "";
            if (action.Length > 0)
                Text(R(674, 626, 295, 57), action, 20, frame != null ? Red : Blue, true, wrap: true);
        }

        private void Legend(string icon, string label, float y, Color color)
        {
            Icon(icon, R(681, y, 24, 24), color);
            Text(R(718, y - 1, 253, 28), label, 16, color);
        }

        private Rect EnemyRow(int i) => R(1043, 414 + i * 26, 515, 24);

        private void DrawSidebar(ActionPreview preview, Zone[] danger, Enemy focus, bool unlocked)
        {
            Panel(R(1031, 103, 541, 247));
            Text(R(1048, 111, 174, 37), $"반대 면 · {Cell.SideName(1 - ViewedSide)}", 20, Purple, true);
            DrawBoard(MiniBoard, 1 - ViewedSide, true, preview, null, danger, focus, false);
            Area(MiniBoard, () => InspectSide(1 - ViewedSide), unlocked);
            var opposite = Battle.Player.At.Reverse;
            var occupant = Battle.FoeAt(opposite);
            string obstacle = occupant?.Type.name ?? (Battle.Blocked(opposite) ? rules.Terrain(Battle.TerrainAt(opposite)).name : null);
            string gate = Battle.FlipRestriction;
            if (gate.Length == 0) gate = obstacle == null ? "전환 가능 · 페이지 뒤집기 3 이상" : $"기본 전환 차단 · {obstacle}";
            Text(R(1252, 160, 301, 27), "클릭하여 크게 보기", 17, Purple, true);
            Text(R(1252, 194, 299, 26), $"대응 위치  {opposite}", 17, Muted);
            Text(R(1252, 229, 290, 45), gate, 17, Purple, wrap: true);
            if (Battle.Alive.FirstOrDefault(e => e.Boss) is Enemy boss)
                Text(R(1252, 282, 294, 48), $"{Battle.BossWarning(boss)} · {boss.BossPhase}페이즈", 19, Red, true, wrap: true);

            Panel(R(1031, 360, 541, 250));
            Text(R(1046, 362, 145, 24), "적 행동 범위", 18, Ink, true);
            Text(R(1308, 362, 86, 24), "전투 속도", 15, Muted);
            int[] speeds = { 1, 2, 4 };
            for (int i = 0; i < speeds.Length; i++)
            {
                int speed = speeds[i];
                Button(R(1391 + i * 55, 365, 47, 24), $"{speed}×", () => SetSpeed(speed), true, Speed == speed);
            }
            Button(R(1046, 387, 80, 24), "이동", () => showMove = !showMove, true, showMove);
            Button(R(1132, 387, 98, 24), "현재 공격", () => showNow = !showNow, true, showNow);
            Button(R(1236, 387, 111, 24), "이동 후 공격", () => showAfter = !showAfter, true, showAfter);
            Button(R(1353, 387, 100, 24), "전체 위험", () => allDanger = !allDanger, true, allDanger, Purple);
            Button(R(1459, 387, 96, 24), "선택 해제", () => focusedEnemy = -1, focusedEnemy >= 0);

            for (int i = 0; i < Battle.Enemies.Count && i < 6; i++)
            {
                var e = Battle.Enemies[i];
                if (e.Hp <= 0) continue;
                var row = EnemyRow(i);
                Fill(row, frame?.Enemy == e || focus == e ? PaleRed : Hex(0xFAF5EC));
                Icon(e.Type.id, R(row.x + 5, row.y + 1, 22, 22), Red);
                string side = e.Boss ? "양면" : Cell.SideName(e.At.side);
                string shield = e.Shield > 0 ? $"   보호막 {e.Shield}" : "";
                Text(R(row.x + 37, row.y, 455, row.height), $"{e.Type.name}  ·  {side}  ·  체력 {e.Hp}/{e.Max}{shield}", 14);
                Area(row, () => focusedEnemy = focusedEnemy == e.Id ? -1 : e.Id, unlocked);
            }
            if (focus != null)
            {
                var type = focus.Type;
                string details = focus.Boss
                    ? $"고정 범위 · 공유 체력 · 약점  {Cell.SideName(Battle.Turn % 2 == 1 ? 0 : 1)}"
                    : $"공격 {type.damage}  ·  이동 {type.movement}  ·  사거리 {type.range}  ·  이동 후 공격 {(Battle.AttackAfterMove(focus) ? "가능" : "불가")}";
                Text(R(1048, 575, 500, 27), details, 14, Red);
            }

            Panel(R(1031, 620, 541, 85));
            Text(R(1047, 624, 145, 30), $"보유 증강 {Battle.Augments.Count}/{rules.augmentLimit}", 18, Ink, true);
            Button(R(1421, 628, 135, 28), "전투 기록", () => OpenOverlay(false), !InputLocked);
            if (Battle.Augments.Count == 0) Text(R(1047, 660, 233, 28), "보유 증강 없음", 15, Muted);
            for (int i = 0; i < Battle.Augments.Count; i++)
            {
                var augment = rules.Augment(Battle.Augments[i]);
                var tag = R(1047 + i * 102, 658, 98, 30);
                Fill(tag, flashes.Any(e => e.Kind == "augment" && e.Detail == augment.id) ? PaleGold : PalePurple);
                Center(tag, augment.name, 13, Purple, true);
                if (IsHover(tag)) Text(R(1210, 625, 205, 28), augment.description, 13, Purple, wrap: true);
            }
        }

        private void DrawTray(ActionPreview preview, Target target, bool unlocked)
        {
            Panel(R(30, 719, 1542, 158));
            Text(R(48, 727, 185, 25), $"주사위  {Battle.Dice.Count(n => n > 0)}개 남음", 16, Ink, true);
            for (int i = 0; i < Battle.Dice.Length; i++)
            {
                int index = i;
                var r = R(49 + i * 47, 759, 40, 40);
                var matrix = GUI.matrix;
                if (flashes.Any(e => e.Kind == "roll")) GUIUtility.RotateAroundPivot(Mathf.Sin(Progress * Mathf.PI * 3) * 14 * (1 - Progress), r.center);
                int value = flashes.Any(e => e.Kind == "roll") && Progress < .6f ? 1 + (i + (int)(Progress * 20)) % 6 : Battle.Dice[i];
                DrawDie(r, value, die == i, preview?.Options.Any(o => o.Die == i) == true);
                GUI.matrix = matrix;
                Area(r, () => SelectDie(index), unlocked && Battle.Dice[i] > 0);
            }

            Text(R(323, 727, 250, 25), $"장착 카드  {Battle.Loadout.Count}/{rules.loadoutLimit}", 16, Ink, true);
            for (int i = 0; i < rules.loadoutLimit; i++)
            {
                var rect = R(323 + i * 161, 751, 154, 55);
                if (i >= Battle.Loadout.Count)
                {
                    Edge(rect, LineColor);
                    Center(rect, "빈 슬롯", 14, Muted);
                    continue;
                }
                string id = Battle.Loadout[i];
                var card = rules.Card(id);
                bool hasAction = die >= 0 && (Battle.Describe(id, die).Reason.Length == 0 || id == "attack" && Battle.Describe(id, die, true).Reason.Length == 0);
                bool used = Battle.Used.Contains(id);
                Color color = CardColor(card);
                Fill(rect, lastCard == id && InputLocked ? PaleGold : id == selectedCard ? PalePurple :
                    used || die >= 0 && !hasAction ? Background : Paper);
                Edge(rect, id == selectedCard ? Purple : hasAction ? color : LineColor, hasAction || id == selectedCard ? 2 : 1);
                Text(R(rect.x + 8, rect.y + 4, 138, 23), card.name, 16, color, true);
                Text(R(rect.x + 8, rect.y + 28, 138, 19), used ? "사용 완료" : $"{CardType(card)} · {card.ConditionName}", 13, Muted);
                Area(rect, () => SelectCard(id), unlocked && die >= 0);
            }
            Button(R(1307, 736, 243, 39), frame != null ? "적 행동 중" : "턴 종료", () => RequestEndTurn(), unlocked, true);
            Button(R(1307, 780, 243, 28), "행동 취소", ClearSelection, unlocked && (die >= 0 || selectedCard != null));

            Fill(R(48, 816, 1504, 1), LineColor);
            if (preview == null)
            {
                string prompt = feedback ?? (InputLocked ? (frame?.Action ?? "전투 정산 중") :
                    !Battle.Dice.Any(n => n > 0) ? "주사위를 다 썼어요. 턴을 끝내면 적이 움직입니다." :
                    die < 0 ? "주사위 하나를 선택하세요." : $"주사위 {Battle.Dice[die]} 선택됨 · 테두리가 강조된 카드를 고르세요.");
                Text(R(49, 823, 1490, 43), prompt, 17, Blue, true, wrap: true);
                return;
            }
            float start = 49;
            if (preview.Card.id == "attack")
            {
                Button(R(start, 824, 100, 31), "일반 공격", () => SetAttackMode(false), unlocked, !piercing);
                Button(R(start + 106, 824, 111, 31), "양면 관통", () => SetAttackMode(true), unlocked, piercing, Purple);
                start += 228;
            }
            string description = preview.Pierce ? "대응 칸과 상하좌우의 적 한 명에게 피해" : preview.Card.description;
            string status = preview.Reason.Length > 0 ? preview.Reason : feedback ?? DescribeTarget(preview, target);
            string numbers = $"눈금 {preview.Die} · {description}";
            if (preview.MaxDistance > 0) numbers += $" · 최대 {preview.MaxDistance}칸";
            if (preview.Shield > 0) numbers += $" · 보호막 +{preview.Shield}";
            if (preview.Heal > 0) numbers += $" · 체력 +{preview.Heal}";
            if (preview.Free) numbers += " · 주사위 유지";
            Text(R(start, 820, 1332 - start, 21), numbers, 14, Ink, true);
            Text(R(start, 841, 1332 - start, 29), status, 14, preview.Reason.Length == 0 ? Blue : Red, wrap: true);
            bool noTarget = preview.Options.Count == 1 && preview.Options[0].At == null && preview.Options[0].Die < 0;
            if (preview.Reason.Length == 0 && (selectedOption >= 0 || noTarget))
            {
                int option = Math.Max(0, selectedOption);
                Button(R(1360, 824, 191, 39), "행동 실행", () => Apply(option), unlocked, true);
            }
        }

        private string DescribeTarget(ActionPreview preview, Target target)
        {
            if (target == null) return preview.Options.Any(o => o.Die >= 0) ? "변경할 주사위를 고르세요." :
                preview.Options.Any(o => o.At.HasValue) ? "강조된 칸을 선택하세요." : "행동 실행을 누르세요.";
            if (target.Hits != null)
                return string.Join(" / ", target.Hits.Select(hit => $"{hit.Enemy.Type.name} · " +
                    (hit.Kill ? "처치" : $"체력 {hit.Enemy.Hp} → {hit.Enemy.Hp - hit.Lost}") +
                    (hit.Absorbed > 0 ? $" · 보호막 {hit.Enemy.Shield} → {hit.Enemy.Shield - hit.Absorbed}" : "") +
                    $" · 피해 {hit.Total}" + (hit.Weakness > 0 ? $" · 약점 +{hit.Weakness}" : "") +
                    (hit.Bonuses.Count > 0 ? " · " + string.Join(", ", hit.Bonuses.Select(b => $"{rules.Augment(b.id).name} +{b.value}")) : "")));
            if (target.Die >= 0) return $"주사위 {Battle.Dice[target.Die]} → {target.Value}";
            if (target.At is Cell q)
            {
                bool danger = Battle.Alive.Any(e => Battle.EnemyRanges(e).After.Contains(q));
                return q + (target.Path != null ? $" · 이동 {target.Path.Length}칸" : "") +
                    (Battle.TerrainAt(q) == "stain" ? $" · 턴 정산 피해 {rules.Terrain("stain").value}" : "") +
                    (preview.Card.cross && danger ? " · 도착할 면에 위험 지역 존재" : "");
            }
            return "";
        }

        private static string CardType(Card card) => card.type switch
        {
            "move" => "이동", "attack" => "공격", "guard" => "방어", "flip" => "양면", _ => "특수"
        };

        private static Color CardColor(Card card) => card.type switch
        {
            "move" => Blue, "attack" => Red, "guard" => Teal, "flip" => Purple, _ => Orange
        };

        private static readonly int[][] Pips =
        {
            Array.Empty<int>(), new[] { 4 }, new[] { 0, 8 }, new[] { 0, 4, 8 }, new[] { 0, 2, 6, 8 },
            new[] { 0, 2, 4, 6, 8 }, new[] { 0, 2, 3, 5, 6, 8 }
        };

        private void DrawDie(Rect r, int value, bool selected, bool target)
        {
            Fill(R(r.x + 1, r.y + 3, r.width, r.height), LineColor);
            Fill(r, selected ? PaleBlue : target ? PalePurple : value > 0 ? Paper : Background);
            Edge(r, selected ? Blue : target ? Purple : Muted, selected || target ? 2 : 1);
            if (value == 0) Center(r, "–", 19, Muted);
            foreach (int pip in Pips[value])
            {
                float size = r.width * .128f;
                Fill(R(r.x + (pip % 3 + .82f) * r.width / 3.7f - size / 2,
                    r.y + (pip / 3 + .82f) * r.height / 3.7f - size / 2, size, size), Ink);
            }
        }
    }
}
