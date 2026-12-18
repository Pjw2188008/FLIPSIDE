using System;
using UnityEditor;
using UnityEngine;

namespace Yeobaek
{
    // 카드·증강·적의 종류에 맞춰 Inspector 편집 항목을 구성한다.

    /// <summary>여러 Inspector가 공통으로 사용하는 식별자와 선택 입력란이다.</summary>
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

    /// <summary>카드 종류에 맞는 효과와 강화 항목을 표시한다.</summary>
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
            ContentFields.Show(rules, "action", "기본 효과 유형");
            ContentFields.Show(rules, "distance", "기본 이동 거리");
            ContentFields.Show(rules, "range", "기본 사거리");
            ContentFields.Show(rules, "damage", "기본 피해");
            ContentFields.Show(rules, "shield", "기본 보호막");
            ContentFields.Show(rules, "heal", "기본 회복");
            ContentFields.Show(rules, "push", "기본 밀치기 거리");
            ContentFields.Show(rules, "counterDamage", "기본 반격 피해");
            ContentFields.Show(rules, "adjust", "기본 눈금 수정량");
            ContentFields.Show(rules, "lowHpBonus", "대상 체력 절반 이하 추가 피해");
            ContentFields.Show(rules, "afterFlipBonus", "전환한 턴 추가 피해");
            ContentFields.Show(rules, "precisionMaxFace", "보호막 무시 최대 눈금 (0은 미사용)");
            ContentFields.Show(rules, "shieldBypass", "무시할 보호막");
            ContentFields.Show(rules, "echoFace", "반향 발동 눈금");
            ContentFields.Show(rules, "echoDamage", "반대 면 반향 피해");
            if (rules.FindPropertyRelative("id").stringValue == "attack")
            {
                ContentFields.Show(rules, "pierceDamage", "양면 관통 기본 피해");
                ContentFields.Show(rules, "pierceDamageBoost", "양면 관통 강화 방식");
                ContentFields.Show(rules, "pierceBoost", "양면 관통 고정 강화 피해");
            }
            EditorGUILayout.Space();
            ContentFields.Show(rules, "boostCondition", "강화 조건 유형");
            ContentFields.Show(rules, "boostFace", "강화 조건 숫자");
            ContentFields.Show(rules, "boostEffect", "강화 효과 유형");
            if (rules.FindPropertyRelative("boostEffect").enumValueIndex == (int)EffectBonus.Damage)
                ContentFields.Show(rules, "damageBoost", "피해 강화 방식");
            ContentFields.Show(rules, "boostValue", "고정 강화 효과 수치");
            ContentFields.Show(rules, "usesPerTurn", "턴당 사용 횟수 (0은 무제한)");
            ContentFields.Show(rules, "usesPerBattle", "전투당 사용 횟수 (0은 무제한)");
            serializedObject.ApplyModifiedProperties();
        }
    }

    /// <summary>증강의 발동 방식에 필요한 항목을 표시한다.</summary>
    [CustomEditor(typeof(AugmentAsset))]
    internal sealed class AugmentInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var rules = serializedObject.FindProperty("rules");
            ContentFields.Identity(rules);
            ContentFields.Show(rules, "description", "게임에 표시할 설명");
            ContentFields.Show(rules, "effect", "효과와 발동 조건 유형");
            ContentFields.Show(rules, "threshold", "조건 눈금·체력 비율·턴 간격");
            ContentFields.Show(rules, "value", "효과 수치");
            if (rules.FindPropertyRelative("effect").enumValueIndex == (int)AugmentEffect.CrossDamage)
                ContentFields.Show(rules, "echoDamage", "관통 적 반대 면 반향 피해");
            if (rules.FindPropertyRelative("effect").enumValueIndex == (int)AugmentEffect.AfterMoveDamage)
            {
                ContentFields.Show(rules, "crossAssistDamage", "반대 면 아군 협공 추가 피해");
                ContentFields.Show(rules, "crossAssistRange", "대응 좌표 기준 협공 거리");
            }
            EditorGUILayout.PropertyField(serializedObject.FindProperty("icon"), new GUIContent("증강 아이콘"));
            serializedObject.ApplyModifiedProperties();
        }
    }

    /// <summary>적의 행동 유형과 능력치 편집을 연결한다.</summary>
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
                new[] { "근접", "직선", "원거리", "관통 응시", "범위", "기사", "추적자", "보스", "여백 약탈자", "접힘 추적자", "붕괴 감시자", "공책의 지배자" });
            ContentFields.Choose(rules.FindPropertyRelative("ai"), "AI 유형",
                new[] { "slime", "spear", "archer", "ghost", "eye", "golem", "knight", "tracker", "keeper", "raider", "foldHunter", "watcher", "commander" },
                new[] { "슬라임", "창병", "궁수", "망령", "눈동자", "골렘", "기사", "추적자", "보스" });
            ContentFields.Show(rules, "crossMovement", "양면 이동");
            ContentFields.Show(rules, "crossAttack", "양면 공격");
            ContentFields.Show(rules, "description", "전투 정보");
            ContentFields.Show(rules, "push", "공격 후 밀치기");
            ContentFields.Show(rules, "supportShield", "주변 적에게 주는 보호막 (0은 미사용)");
            ContentFields.Show(rules, "supportRange", "보호막 지원 거리");
            ContentFields.Show(rules, "preferPressureEcho", "필압 공격 우선");
            ContentFields.Show(rules, "sharedBoss", "양면 공유 체력 보스");
            if (rules.FindPropertyRelative("sharedBoss").boolValue)
                ContentFields.Show(rules, "stormExposureBonus", "폭풍 후 최초 공격 추가 피해");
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
