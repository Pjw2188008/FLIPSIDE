using UnityEngine;

namespace Yeobaek
{
    [CreateAssetMenu(menuName = "여백 전술/적")]
    public sealed class EnemyAsset : ScriptableObject
    {
        [SerializeField] private EnemyType rules;
        [SerializeField] private UnitView unitPrefab;
        public EnemyType Rules => rules;
        public UnitView UnitPrefab => unitPrefab;
    }
}
