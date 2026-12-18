using UnityEngine;

namespace Yeobaek
{
    // 적의 능력치·행동 설정과 전장에 표시할 프리팹을 연결한다.
    [CreateAssetMenu(menuName = "여백 전술/적")]
    public sealed class EnemyAsset : ScriptableObject
    {
        [SerializeField] private EnemyType rules;
        [SerializeField] private UnitView unitPrefab;
        public EnemyType Rules => rules;
        public UnitView UnitPrefab => unitPrefab;
    }
}
