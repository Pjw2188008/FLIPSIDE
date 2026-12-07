using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Yeobaek
{
    internal sealed class NotebookDataEditor : EditorWindow
    {
        private const string DataPath = "Assets/Yeobaek/Resources/YeobaekRules.json";

        private sealed class Draft : ScriptableObject
        {
            public Rules rules;
        }

        private Draft draft;
        private SerializedObject serialized;
        private Vector2 scroll;
        private string loadedText;

        [MenuItem("Tools/여백 전술/게임 데이터")]
        private static void Open() => GetWindow<NotebookDataEditor>("여백 전술 데이터");

        private void OnEnable() => Reload();

        private void OnDisable()
        {
            serialized?.Dispose();
            if (draft != null) DestroyImmediate(draft);
        }

        private void Reload()
        {
            if (draft == null)
            {
                draft = CreateInstance<Draft>();
                draft.hideFlags = HideFlags.HideAndDontSave;
                serialized = new SerializedObject(draft);
            }
            loadedText = File.ReadAllText(DataPath);
            draft.rules = JsonUtility.FromJson<Rules>(loadedText);
            serialized.Update();
        }

        private bool HasChanges => JsonUtility.ToJson(draft.rules) != JsonUtility.ToJson(JsonUtility.FromJson<Rules>(loadedText));

        private void OnGUI()
        {
            if (draft == null) return;
            serialized.Update();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.PropertyField(serialized.FindProperty("rules"), new GUIContent("전투 데이터"), true);
            EditorGUILayout.EndScrollView();
            serialized.ApplyModifiedProperties();

            var error = Validate(draft.rules);
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(error != null || !HasChanges))
                    if (GUILayout.Button("저장")) Save();
                if (GUILayout.Button("파일에서 다시 읽기") && (!HasChanges ||
                    EditorUtility.DisplayDialog("게임 데이터", "저장하지 않은 편집을 취소할까요?", "다시 읽기", "계속 편집")))
                    Reload();
            }
        }

        private void Save()
        {
            if (File.ReadAllText(DataPath) != loadedText)
            {
                EditorUtility.DisplayDialog("게임 데이터", "파일이 외부에서 변경됐습니다. 최신 파일을 다시 읽어 주세요.", "확인");
                return;
            }
            loadedText = JsonUtility.ToJson(draft.rules, true) + "\n";
            File.WriteAllText(DataPath, loadedText);
            AssetDatabase.ImportAsset(DataPath);
        }

        private static string Validate(Rules data)
        {
            if (data.stages.Length != 4 || data.cards.Length != 30 || data.augments.Length != 20)
                return "카드 30종, 증강 20종, 스테이지 4개를 유지하세요.";
            if (data.playerHp < 1 || data.dicePerTurn < 1 || data.loadoutLimit < data.starter.Length || data.augmentLimit < 1)
                return "플레이어 체력, 주사위와 장착 제한을 확인하세요.";
            var enemyIds = data.enemies.Select(e => e.id).ToHashSet();
            var terrainIds = data.terrain.Select(t => t.id).ToHashSet();
            var cardIds = data.cards.Select(c => c.id).ToHashSet();
            var patternIds = data.bossPatterns.Select(p => p.id).ToHashSet();
            if (cardIds.Count != data.cards.Length || data.augments.Select(a => a.id).Distinct().Count() != data.augments.Length)
                return "카드와 증강 ID는 중복될 수 없습니다.";
            if (data.starter.Concat(data.openingRewards.SelectMany(g => g.cards)).Any(c => !cardIds.Contains(c)))
                return "시작 카드 또는 보상에서 참조하는 카드 ID를 확인하세요.";
            if (data.bossPhaseOne.Length == 0 || data.bossPhaseTwo.Length == 0 ||
                data.bossPhaseOne.Concat(data.bossPhaseTwo).Any(p => !patternIds.Contains(p)))
                return "보스 페이즈에 하나 이상의 유효한 패턴이 필요합니다.";
            bool OnBoard(Cell q) => q.Inside && q.side is 0 or 1;
            foreach (var stage in data.stages)
            {
                if (!OnBoard(stage.start) || stage.foes.Any(f => !OnBoard(f.at) || !enemyIds.Contains(f.kind)) ||
                    stage.map.Any(t => !OnBoard(t.at) || !terrainIds.Contains(t.id)))
                    return $"{stage.name}의 좌표와 적·지형 ID를 확인하세요.";
                if (stage.rewards.Any(r => r is not ("card" or "augment")))
                    return $"{stage.name}의 보상은 card 또는 augment여야 합니다.";
            }
            return null;
        }
    }
}
