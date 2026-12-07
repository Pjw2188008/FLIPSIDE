using System;
using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    public sealed partial class NotebookGame
    {
        private void OpenOverlay(bool instructions)
        {
            help = instructions;
            fullLog = !instructions;
            scroll = fullLog ? new Vector2(0, 999999) : Vector2.zero;
        }

        private void DrawOverlay()
        {
            if (help) { DrawHelp(); return; }
            if (fullLog) { DrawLog(); return; }
            switch (Battle.Phase)
            {
                case Phase.Reward: DrawRewards(); break;
                case Phase.Loadout: DrawLoadout(); break;
                case Phase.Won:
                case Phase.Lost: DrawResults(); break;
            }
        }

        private void Modal(Rect rect)
        {
            Fill(R(0, 0, Width, Height), Fade(Ink, .47f));
            Panel(rect);
            Fill(R(rect.x + 1, rect.y + 1, rect.width - 2, 6), Blue);
        }

        private void DrawHelp()
        {
            Modal(R(354, 160, 892, 574));
            Text(R(398, 192, 786, 55), "조작법", 38, Ink, true);
            string[] steps =
            {
                "주사위를 고르면 쓸 수 있는 카드가 강조됩니다. 카드와 대상 칸을 고른 뒤 행동을 실행하세요.",
                "작은 지도를 클릭하면 반대 면을 크게 열람합니다. 실제로 이동하려면 반대 면으로 전환하는 카드를 사용하세요.",
                "적에게 마우스를 올리면 이동 및 공격 가능 범위가 나타납니다. 남은 주사위가 있어도 턴을 끝낼 수 있습니다.",
                "기본 공격의 양면 관통은 반대 면 대응 칸과 상하좌우를 공격합니다. 눈금 절반을 버림하고 최소 피해는 1입니다.",
                "페이지를 뒤집은 턴과 그 다음 턴에는 다시 뒤집을 수 없습니다."
            };
            for (int i = 0; i < steps.Length; i++)
                Text(R(399, 264 + i * 63, 787, 48), steps[i], 20, Ink, wrap: true);
            Button(R(986, 654, 198, 47), "게임으로", () => help = false, primary: true);
        }

        private void DrawLog()
        {
            Modal(R(347, 93, 906, 708));
            Text(R(387, 117, 780, 55), "전투 기록", 34, Ink, true);
            scroll = GUI.BeginScrollView(R(388, 185, 828, 524), scroll, R(0, 0, 805, Mathf.Max(511, Battle.Logs.Count * 29)));
            for (int i = 0; i < Battle.Logs.Count; i++)
                Text(R(8, i * 29, 780, 29), Battle.Logs[i], 16, i == Battle.Logs.Count - 1 ? Blue : Muted);
            GUI.EndScrollView();
            Button(R(1013, 726, 193, 44), "닫기", () => fullLog = false, primary: true);
        }

        private void DrawRewards()
        {
            Modal(R(280, 230, 1040, 437));
            bool card = Battle.RewardType == "card";
            Text(R(323, 257, 960, 31), $"{Battle.StageIndex + 1:00}  {Battle.Stage.name} 완료", 18, Blue, true);
            Text(R(323, 292, 960, 62), card ? "새 카드 고르기" : "증강 고르기", 42, Ink, true);
            Text(R(325, 359, 950, 41), card ? "한 장을 고르세요. 빈 슬롯이 있으면 자동으로 장착합니다." :
                "앞으로 계속 적용할 효과를 하나 고르세요.", 20, Muted);
            for (int i = 0; i < Battle.Choices.Count; i++)
            {
                string id = Battle.Choices[i];
                var rect = R(324 + i * 318, 430, 303, 171);
                var c = rules.Card(id);
                var augment = rules.Augment(id);
                Fill(rect, IsHover(rect) ? PaleBlue : Hex(0xF8F4E8));
                Edge(rect, IsHover(rect) ? Blue : LineColor, 2);
                string category = card ? $"{CardType(c)} · {c.ConditionName}" : "패시브 증강";
                string role = card && Battle.StageIndex == 0 ? rules.openingRewards.FirstOrDefault(g => g.cards.Contains(id))?.label : null;
                if (role != null) category += $" · {role}";
                Text(R(rect.x + 17, rect.y + 14, 270, 27), category, 15, card ? CardColor(c) : Purple, true);
                Text(R(rect.x + 17, rect.y + 45, 269, 44), card ? c.name : augment.name, 27, Ink, true);
                Text(R(rect.x + 17, rect.y + 91, 267, 67), card ? c.description : augment.description, 17, Muted, wrap: true);
                Area(rect, () => Battle.ChooseReward(id));
            }
        }

        private void DrawLoadout()
        {
            Modal(R(247, 134, 1106, 633));
            Text(R(291, 164, 1009, 49), "다음 전투에 가져갈 카드", 37, Ink, true);
            Text(R(291, 224, 1009, 35), $"클릭하여 장착하거나 빼세요.  {Battle.Loadout.Count} / {rules.loadoutLimit}장 장착", 20, Muted);
            for (int i = 0; i < Battle.Collection.Count; i++)
            {
                string id = Battle.Collection[i];
                var card = rules.Card(id);
                var rect = R(291 + i % 3 * 343, 278 + i / 3 * 109, 329, 99);
                bool equipped = Battle.Loadout.Contains(id);
                Fill(rect, equipped ? PaleBlue : Paper);
                Edge(rect, equipped ? Blue : LineColor, 2);
                Text(R(rect.x + 12, rect.y + 7, 300, 26), card.name, 20, CardColor(card), true);
                Text(R(rect.x + 12, rect.y + 34, 300, 21), $"{card.ConditionName} · {(equipped ? "장착" : "보관함")}", 15, Muted);
                Text(R(rect.x + 12, rect.y + 57, 300, 34), card.description, 15, Ink, wrap: true);
                Area(rect, () => Battle.ToggleCard(id), equipped || Battle.Loadout.Count < rules.loadoutLimit);
            }
            string error = Battle.LoadoutError();
            Text(R(291, 673, 768, 54), error.Length == 0 ? "장착 조건 충족" : error, 17, error.Length == 0 ? Green : Red, wrap: true);
            Button(R(1080, 678, 217, 48), "다음 페이지", () => EnterBattle(() => Battle.NextStage()), error.Length == 0, true);
        }

        private void DrawResults()
        {
            Modal(R(276, 111, 1048, 675));
            var stats = Battle.Stats;
            var time = stats.End - stats.Start;
            Text(R(322, 140, 950, 73), Battle.Phase == Phase.Won ? "공책 클리어" : "전투 패배", 52,
                Battle.Phase == Phase.Won ? Blue : Red, true);
            var rows = new (string label, string value)[]
            {
                ("도달 페이지", $"{Battle.StageIndex + 1:00} · {Battle.Stage.name}"),
                ("플레이 시간", $"{(int)time.TotalMinutes}분 {time.Seconds}초"),
                ("총 전투 턴", $"{stats.Turns}"),
                ("처치한 적", $"{stats.Kills}"),
                ("사용한 주사위", $"{stats.Dice}"),
                ("양면 전환", $"{stats.Flips}"),
                ("가한 체력 피해", $"{stats.Dealt}"),
                ("받은 체력 피해", $"{stats.Taken}"),
                ("얻은 보호막", $"{stats.Shield}")
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var r = R(322 + i % 3 * 321, 226 + i / 3 * 66, 307, 57);
                Fill(r, Hex(0xF6F1E5));
                Text(R(r.x + 11, r.y + 4, r.width - 22, 20), rows[i].label, 14, Muted);
                Text(R(r.x + 11, r.y + 24, r.width - 22, 26), rows[i].value, 19, Ink, true);
            }
            string cards = string.Join(" · ", stats.Cards.OrderByDescending(c => c.Value).Select(c => $"{rules.Card(c.Key).name} {c.Value}회"));
            string augments = string.Join(", ", Battle.Augments.Select(id => rules.Augment(id).name));
            Text(R(324, 438, 944, 52), "카드 사용 기록  " + (cards.Length == 0 ? "없음" : cards), 17, Ink, wrap: true);
            Text(R(324, 500, 944, 37), "최종 장착 카드  " + string.Join(", ", Battle.Loadout.Select(id => rules.Card(id).name)), 17, Ink);
            Text(R(324, 548, 944, 37), "최종 보유 증강  " + (augments.Length == 0 ? "없음" : augments), 17, Ink);
            Text(R(324, 594, 944, 37), "보유 카드  " + string.Join(", ", Battle.Collection.Select(id => rules.Card(id).name)), 17, Ink);
            Button(R(322, 692, 221, 50), "다시 시작", StartRun, primary: true);
            Button(R(560, 692, 234, 50), "타이틀로 돌아가기", () => Battle = new Battle(rules));
            Button(R(1048, 692, 217, 50), "전투 기록", () => OpenOverlay(false));
        }
    }
}
