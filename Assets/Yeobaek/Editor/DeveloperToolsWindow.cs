using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Yeobaek
{
    // Unity 재생 중 특정 전투를 열고 주사위와 아군 상태를 조작하는 에디터 창이다.
    internal sealed class DeveloperToolsWindow : EditorWindow
    {
        [SerializeField] private int chapterIndex, pageIndex, recruitIndex = 1;
        [SerializeField] private long seed = 42;
        [SerializeField] private bool varyEncounters = true;
        [SerializeField] private string dice = "";
        private GameCatalog catalog;
        private Rules rules;
        private Vector2 scroll;
        private string feedback;

        [MenuItem("Window/FLIPSIDE/개발자 도구")]
        private static void Open() => GetWindow<DeveloperToolsWindow>("FLIPSIDE 개발자 도구");

        private void OnInspectorUpdate()
        {
            if (EditorApplication.isPlaying) Repaint();
        }

        private void OnProjectChange() => rules = null;

        private void OnGUI()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("YeobaekTactics 씬을 Play Mode로 실행하세요. 타이틀에서도 페이지를 바로 시작할 수 있습니다.", MessageType.Info);
                return;
            }

            var game = FindFirstObjectByType<NotebookGame>();
            if (game == null || game.Battle == null)
            {
                EditorGUILayout.HelpBox("현재 Play Mode 씬에서 FLIPSIDE 전투를 찾을 수 없습니다.", MessageType.Info);
                return;
            }
            if (rules == null || catalog != game.Catalog)
            {
                catalog = game.Catalog;
                rules = catalog.CreateRules();
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawPagePicker(game);
            EditorGUILayout.Space();
            DrawBattleControls(game);
            EditorGUILayout.Space();
            DrawBattleState(game.Battle);
            EditorGUILayout.EndScrollView();
        }

        private void DrawPagePicker(NotebookGame game)
        {
            EditorGUILayout.LabelField("페이지 바로 시작", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("선택한 페이지에 새 테스트 런을 엽니다. 주인공과 영입 아군은 시작 체력과 시작 카드를 사용합니다.", MessageType.Info);
            var chapters = rules.chapters ?? Array.Empty<CampaignStage>();
            var chapterLabels = new[] { "STAGE 01" }.Concat(chapters.Select((c, i) => $"STAGE {i + 2:00} · {c.name}")).ToArray();
            int choice = EditorGUILayout.Popup("스테이지", Mathf.Clamp(chapterIndex, 0, chapters.Length), chapterLabels);
            if (choice != chapterIndex) pageIndex = 0;
            chapterIndex = choice;
            var chapter = chapterIndex == 0 ? null : chapters[chapterIndex - 1];
            var pages = chapter?.pages ?? rules.stages;
            var pageLabels = pages.Select((p, i) => $"PAGE {i + 1:00} · {p.name}").ToArray();
            if (pages.Length > 0)
                pageIndex = EditorGUILayout.Popup("페이지", Mathf.Clamp(pageIndex, 0, pages.Length - 1), pageLabels);

            string recruitId = null;
            var availableRecruits = rules.DeveloperRecruits(chapterIndex);
            if (availableRecruits.Length > 0)
            {
                var recruits = new[] { "주인공만" }.Concat(availableRecruits.Select(a => a.name)).ToArray();
                recruitIndex = EditorGUILayout.Popup("영입 아군", Mathf.Clamp(recruitIndex, 0, recruits.Length - 1), recruits);
                if (recruitIndex > 0) recruitId = availableRecruits[recruitIndex - 1].id;
            }
            seed = Math.Max(0L, Math.Min(uint.MaxValue, EditorGUILayout.LongField("고정 시드", seed)));
            varyEncounters = EditorGUILayout.Toggle("전장 배치 섞기", varyEncounters);
            using (new EditorGUI.DisabledScope(!game.CanUseDeveloperTools || pages.Length == 0))
                if (GUILayout.Button("이 페이지 시작"))
                    feedback = game.StartDeveloperPage(chapterIndex, pageIndex, recruitId, (uint)seed, varyEncounters)
                        ? null : "선택한 페이지나 영입 데이터를 확인하세요.";
        }

        private void DrawBattleControls(NotebookGame game)
        {
            EditorGUILayout.LabelField("전투 조작", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!game.CanEditDeveloperBattle))
            {
                int count = game.DeveloperDiceCount;
                dice = EditorGUILayout.TextField($"공용 주사위 {count}개", dice);
                EditorGUILayout.LabelField("1~6 사이 눈금을 공백이나 쉼표로 구분해 입력합니다.", EditorStyles.wordWrappedMiniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("입력한 눈금 적용")) ApplyDice(game, count);
                    if (GUILayout.Button("전부 6으로 채우기"))
                        feedback = game.SetDeveloperDice(Enumerable.Repeat(6, count).ToArray()) ? null : "전투의 주사위 상태를 확인하세요.";
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("생존 아군 체력 회복"))
                        feedback = game.RestoreDeveloperHealth() ? null : "현재 체력을 회복할 수 없습니다.";
                    if (GUILayout.Button("현재 전투 승리 처리"))
                        feedback = game.ClearDeveloperEncounter() ? null : "현재 전투를 승리 처리할 수 없습니다.";
                }
            }
            if (feedback != null) EditorGUILayout.HelpBox(feedback, MessageType.Warning);
        }

        private void ApplyDice(NotebookGame game, int count)
        {
            var tokens = dice.Split(new[] { ' ', ',', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            int[] faces = new int[tokens.Length];
            if (tokens.Length == count && tokens.Select((token, i) => int.TryParse(token, out faces[i])).All(valid => valid) &&
                game.SetDeveloperDice(faces))
                feedback = null;
            else
                feedback = $"1~6 사이 눈금 {count}개를 입력하세요.";
        }

        private static void DrawBattleState(Battle battle)
        {
            EditorGUILayout.LabelField("현재 상태", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"STAGE {battle.ChapterNumber:00} · PAGE {battle.PageNumber:00} · TURN {battle.Turn:00}", battle.Phase.ToString());
            if (battle.Phase == Phase.Title) return;
            foreach (var ally in battle.Party)
                EditorGUILayout.LabelField(ally == battle.Player ? $"▶ {ally.Name}" : ally.Name,
                    $"{ally.At} · 체력 {ally.Hp}/{ally.Max} · 보호막 {ally.Shield}");
            foreach (var enemy in battle.Alive)
                EditorGUILayout.LabelField(enemy.Type.name, $"{enemy.At} · 체력 {enemy.Hp}/{enemy.Max}");
        }
    }
}
