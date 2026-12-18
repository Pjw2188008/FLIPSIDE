using UnityEngine;

namespace Yeobaek
{
    // 지형의 동작에 필요한 값과 타일의 표시 정보를 보관한다.
    [CreateAssetMenu(menuName = "여백 전술/지형")]
    public sealed class TerrainAsset : ScriptableObject
    {
        [SerializeField] private Terrain rules;
        [SerializeField] private TerrainView prefab;
        public Terrain Rules => rules;
        public TerrainView Prefab => prefab;
    }
}
