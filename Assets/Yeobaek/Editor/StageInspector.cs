using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Yeobaek
{
    // 페이지 에셋의 앞면과 뒷면을 모눈판에서 편집하게 한다.
    [CustomEditor(typeof(StageAsset))]
    internal sealed class StageInspector : Editor
    {
        private int side, x = 2, y = 4;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("title"), new GUIContent("스테이지 이름"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("subtitle"), new GUIContent("전투 제목"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("width"), new GUIContent("전장 너비"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("height"), new GUIContent("전장 높이"));
            var goal = serializedObject.FindProperty("goal");
            EditorGUILayout.PropertyField(goal, new GUIContent("전투 목표"));
            if (goal.enumValueIndex == (int)EncounterGoal.Survive)
                EditorGUILayout.PropertyField(serializedObject.FindProperty("survivalRounds"), new GUIContent("생존 라운드"));
            if (goal.enumValueIndex == (int)EncounterGoal.Escape)
                EditorGUILayout.PropertyField(serializedObject.FindProperty("escape"), new GUIContent("주인공 탈출 칸"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("mapEffect"), new GUIContent("맵 효과"));
            void Field(string key, string label) => EditorGUILayout.PropertyField(serializedObject.FindProperty(key), new GUIContent(label), true);
            Field("firstInterval", "첫 효과 주기 (0 = 기본)");
            Field("secondEffect", "두 번째 맵 효과");
            if (serializedObject.FindProperty("secondEffect").objectReferenceValue != null)
            {
                Field("secondInterval", "두 번째 주기 (0 = 기본)");
                Field("secondZones", "두 번째 구역");
                Field("secondLines", "두 번째 폭풍 줄");
                Field("secondFirst", "두 번째 효과 먼저 처리");
                if (((StageAsset)target).OtherEffect == null)
                    EditorGUILayout.HelpBox("서로 다른 두 효과를 지정하세요. 중복 효과는 적용하지 않습니다.", MessageType.Warning);
            }
            Field("strongholds", "보스 거점 (순서대로 이동)");
            Field("commandPhases", "지휘관 페이즈 · 패턴 ID 순서");
            var usePageLink = serializedObject.FindProperty("usePageLink");
            EditorGUILayout.PropertyField(usePageLink, new GUIContent("양면 연결점 사용"));
            if (usePageLink.boolValue)
                EditorGUILayout.PropertyField(serializedObject.FindProperty("pageLink"), new GUIContent("연결점 좌표와 보호막"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("summonInterval"), new GUIContent("보스 소환 주기"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("summonLimit"), new GUIContent("소환된 적 동시 한도"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("bossWaves"), new GUIContent("보스 소환 파동"), true);
            if (serializedObject.FindProperty("mapEffect").objectReferenceValue != null)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("mapZones"), new GUIContent("구역 덮어쓰기 (선택)"), true);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("mapLines"), new GUIContent("폭풍 줄 덮어쓰기 (선택)"), true);
            }
            EditorGUILayout.PropertyField(serializedObject.FindProperty("allyStarts"), new GUIContent("추가 아군 시작 위치"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("rewards"), new GUIContent("보상 순서"));
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("양면 배치", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("한 칸을 선택해 수정합니다. 두 면에서 같은 좌표가 함께 강조됩니다. P는 플레이어, E는 적, ■는 지형입니다.", MessageType.Info);
            bool together = EditorGUIUtility.currentViewWidth >= 80 + 48 * serializedObject.FindProperty("width").intValue;
            if (together) EditorGUILayout.BeginHorizontal();
            DrawFace(0);
            DrawFace(1);
            if (together) EditorGUILayout.EndHorizontal();
            DrawSelection();
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawFace(int face)
        {
            var layout = serializedObject.FindProperty(face == 0 ? "front" : "back");
            var start = serializedObject.FindProperty("playerStart");
            int width = serializedObject.FindProperty("width").intValue;
            int height = serializedObject.FindProperty("height").intValue;
            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField(Cell.SideName(face), EditorStyles.miniBoldLabel);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("", GUILayout.Width(15));
            for (int i = 1; i <= width; i++) GUILayout.Label(i.ToString(), EditorStyles.centeredGreyMiniLabel, GUILayout.Width(23));
            EditorGUILayout.EndHorizontal();
            for (int row = 0; row < height; row++)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label((row + 1).ToString(), GUILayout.Width(15));
                for (int col = 0; col < width; col++)
                {
                    var point = new Vector2Int(col, row);
                    bool player = start.FindPropertyRelative("side").intValue == face &&
                        start.FindPropertyRelative("x").intValue == col && start.FindPropertyRelative("y").intValue == row;
                    var enemy = Entry(layout.FindPropertyRelative("foes"), point, "enemy");
                    var terrain = Entry(layout.FindPropertyRelative("terrain"), point, "terrain");
                    var previous = GUI.backgroundColor;
                    if (col == x && row == y) GUI.backgroundColor = face == side ? new Color(.55f, .70f, 1) : new Color(.82f, .64f, .95f);
                    string mark = player ? "P" : enemy != null ? "E" : terrain != null ? "■" : "";
                    string tooltip = player ? "플레이어 시작" : enemy?.name ?? terrain?.name ?? "빈 칸";
                    if (GUILayout.Button(new GUIContent(mark, tooltip), GUILayout.Width(23), GUILayout.Height(23)))
                    { side = face; x = col; y = row; GUI.FocusControl(null); }
                    GUI.backgroundColor = previous;
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawSelection()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"{Cell.SideName(side)} ({x + 1}, {y + 1})", EditorStyles.boldLabel);
            var coordinate = new Vector2Int(x, y);
            var layout = serializedObject.FindProperty(side == 0 ? "front" : "back");
            var foes = layout.FindPropertyRelative("foes");
            SetAt<EnemyAsset>("적", foes, coordinate, "enemy");
            int enemyIndex = IndexOf(foes, coordinate);
            if (enemyIndex >= 0)
                EditorGUILayout.PropertyField(foes.GetArrayElementAtIndex(enemyIndex).FindPropertyRelative("layoutRadius"),
                    new GUIContent("무작위 배치 반경", "이 칸에서 이동할 수 있는 최대 칸 수입니다. 0이면 시작 위치가 고정됩니다."));
            SetAt<TerrainAsset>("장애물 / 특수 지형", layout.FindPropertyRelative("terrain"), coordinate, "terrain");
            if (GUILayout.Button("플레이어 시작 칸으로 지정"))
            {
                var start = serializedObject.FindProperty("playerStart");
                start.FindPropertyRelative("side").intValue = side;
                start.FindPropertyRelative("x").intValue = x;
                start.FindPropertyRelative("y").intValue = y;
            }
            var startAt = serializedObject.FindProperty("playerStart");
            string title = Cell.SideName(startAt.FindPropertyRelative("side").intValue);
            EditorGUILayout.LabelField("플레이어 시작", $"{title} ({startAt.FindPropertyRelative("x").intValue + 1}, {startAt.FindPropertyRelative("y").intValue + 1})");
            if (EditorGUILayout.Foldout(raw, "배치 목록 직접 편집")) raw = true;
            else raw = false;
            if (!raw) return;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("front"), new GUIContent("앞면"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("back"), new GUIContent("뒷면"), true);
        }

        private bool raw;
        private static int IndexOf(SerializedProperty list, Vector2Int point)
         {
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).FindPropertyRelative("coordinate").vector2IntValue == point) return i;
            return -1;
        }

        private static Object Entry(SerializedProperty list, Vector2Int point, string field)
        {
            int i = IndexOf(list, point);
            return i >= 0 ? list.GetArrayElementAtIndex(i).FindPropertyRelative(field).objectReferenceValue : null;
        }

        private static void SetAt<T>(string label, SerializedProperty list, Vector2Int point, string field) where T : Object
        {
            int i = IndexOf(list, point);
            var old = i >= 0 ? list.GetArrayElementAtIndex(i).FindPropertyRelative(field).objectReferenceValue : null;
            var value = EditorGUILayout.ObjectField(label, old, typeof(T), false);
            if (value == old) return;
            if (value == null) { list.DeleteArrayElementAtIndex(i); return; }
            bool added = i < 0;
            if (added) { i = list.arraySize; list.InsertArrayElementAtIndex(i); }
            var entry = list.GetArrayElementAtIndex(i);
            if (added && field == "enemy") entry.FindPropertyRelative("layoutRadius").intValue = Placement.DefaultLayoutRadius;
            entry.FindPropertyRelative("coordinate").vector2IntValue = point;
            entry.FindPropertyRelative(field).objectReferenceValue = value;
        }
    }
}
