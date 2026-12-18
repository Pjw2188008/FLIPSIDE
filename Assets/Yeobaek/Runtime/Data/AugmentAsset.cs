using UnityEngine;

namespace Yeobaek
{
    // 증강 규칙과 보상 화면에 표시할 이미지를 함께 보관한다.
    [CreateAssetMenu(menuName = "여백 전술/증강")]
    public sealed class AugmentAsset : ScriptableObject
    {
        [SerializeField] private Augment rules;
        [SerializeField] private Sprite icon;
        public Augment Rules => rules;
        public Sprite Icon => icon;
    }
}
