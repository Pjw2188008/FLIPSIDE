using System;
using UnityEditor;
using UnityEngine;

namespace Yeobaek
{
    internal static class ContentFields
    {
        public static void Show(SerializedProperty root, string field, string label, bool expanded = false)
            => EditorGUILayout.PropertyField(root.FindPropertyRelative(field), new GUIContent(label), expanded);

        public static void Choose(SerializedProperty p, string label, string[] values, string[] labels)
        {
            int current = Array.IndexOf(values, p.stringValue);
            if (current < 0)
            {
                EditorGUILayout.PropertyField(p, new GUIContent(label));
                return;
            }
            int chosen = EditorGUILayout.Popup(label, current, labels);
            if (chosen != current) p.stringValue = values[chosen];
        }

        public static void Identity(SerializedProperty rules)
        {
            using (new EditorGUI.DisabledScope(true)) Show(rules, "id", "원본 효과 ID");
            Show(rules, "name", "이름");
        }
    }

    [CustomEditor(typeof(CardAsset))]
    internal sealed class CardInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var rules = serializedObject.FindProperty("rules");
            ContentFields.Identity(rules);
            ContentFields.Show(rules, "description", "설명");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("artwork"), new GUIContent("카드 이미지"));
            ContentFields.Choose(rules.FindPropertyRelative("type"), "카드 유형",
                new[] { "move", "attack", "guard", "flip", "special" }, new[] { "이동", "공격", "방어", "양면", "특수" });
            ContentFields.Choose(rules.FindPropertyRelative("condition"), "주사위 조건",
                new[] { "any", "low", "even", "odd", "three", "four", "five", "six" },
                new[] { "모든 숫자", "2 이하", "짝수", "홀수", "3 이상", "4 이상", "5 이상", "6" });
            ContentFields.Show(rules, "damage", "기본 피해 (-1은 눈금)");
            ContentFields.Show(rules, "distance", "이동 거리 (-1은 눈금)");
            ContentFields.Show(rules, "range", "공격 사거리");
            ContentFields.Show(rules, "shield", "보호막 (-1은 눈금)");
            ContentFields.Show(rules, "heal", "회복");
            if (rules.FindPropertyRelative("id").stringValue == "finish") ContentFields.Show(rules, "finishDamage", "체력 절반 이하 피해");
            if (rules.FindPropertyRelative("id").stringValue == "counter") ContentFields.Show(rules, "counterDamage", "반격 피해");
            ContentFields.Show(rules, "cross", "실제 양면 전환");
            ContentFields.Show(rules, "usesPerTurn", "턴당 사용 횟수 (0은 무제한)");
            ContentFields.Show(rules, "usesPerBattle", "전투당 사용 횟수 (0은 무제한)");
            serializedObject.ApplyModifiedProperties();
        }
    }

    [CustomEditor(typeof(AugmentAsset))]
    internal sealed class AugmentInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var rules = serializedObject.FindProperty("rules");
            ContentFields.Identity(rules);
            ContentFields.Show(rules, "description", "게임에 표시할 설명");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("trigger"), new GUIContent("효과와 발동 조건 메모"));
            ContentFields.Show(rules, "value", "효과 수치");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("icon"), new GUIContent("증강 아이콘"));
            serializedObject.ApplyModifiedProperties();
        }
    }

    [CustomEditor(typeof(EnemyAsset))]
    internal sealed class EnemyInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var rules = serializedObject.FindProperty("rules");
            ContentFields.Identity(rules);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("unitPrefab"), new GUIContent("캐릭터 Prefab"));
            ContentFields.Show(rules, "hp", "최대 체력");
            ContentFields.Show(rules, "damage", "기본 공격력");
            ContentFields.Show(rules, "movement", "최대 이동 칸");
            ContentFields.Show(rules, "range", "공격 사거리");
            ContentFields.Choose(rules.FindPropertyRelative("pattern"), "공격 유형",
                new[] { "adj", "line", "ranged", "eye", "area", "knight", "tracker", "boss" },
                new[] { "근접", "직선", "원거리", "관통 응시", "범위", "기사", "추적자", "보스" });
            ContentFields.Choose(rules.FindPropertyRelative("ai"), "AI 유형",
                new[] { "slime", "spear", "archer", "ghost", "eye", "golem", "knight", "tracker", "keeper" },
                new[] { "슬라임", "창병", "궁수", "망령", "눈동자", "골렘", "기사", "추적자", "보스" });
            ContentFields.Show(rules, "crossMovement", "양면 이동");
            ContentFields.Show(rules, "crossAttack", "양면 공격");
            string ai = rules.FindPropertyRelative("ai").stringValue;
            if (ai == "knight")
            {
                ContentFields.Show(rules, "shield", "보호막");
                ContentFields.Show(rules, "charge", "돌진 거리");
                ContentFields.Show(rules, "sweep", "회전 베기 피해");
            }
            if (ai == "tracker") ContentFields.Show(rules, "pulse", "관통 충격 피해");
            serializedObject.ApplyModifiedProperties();
        }
    }
}
