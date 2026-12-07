using UnityEngine;

namespace Yeobaek
{
    [CreateAssetMenu(menuName = "여백 전술/지형")]
    public sealed class TerrainAsset : ScriptableObject
    {
        [SerializeField] private Terrain rules;
        [SerializeField] private TerrainView prefab;
        public Terrain Rules => rules;
        public TerrainView Prefab => prefab;
    }
}
