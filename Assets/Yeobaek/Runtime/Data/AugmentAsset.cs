using UnityEngine;

namespace Yeobaek
{
    [CreateAssetMenu(menuName = "여백 전술/증강")]
    public sealed class AugmentAsset : ScriptableObject
    {
        [SerializeField] private Augment rules;
        [SerializeField] private Sprite icon;
        public Augment Rules => rules;
        public Sprite Icon => icon;
    }
}
