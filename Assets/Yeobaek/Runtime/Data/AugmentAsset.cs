using UnityEngine;

namespace Yeobaek
{
    [CreateAssetMenu(menuName = "여백 전술/증강")]
    public sealed class AugmentAsset : ScriptableObject
    {
        [SerializeField] private Augment rules;
        [Tooltip("원본 효과 ID의 발동 조건을 설명합니다.")]
        [SerializeField] private string trigger;
        [SerializeField] private Sprite icon;
        public Augment Rules => rules;
        public Sprite Icon => icon;
    }
}
