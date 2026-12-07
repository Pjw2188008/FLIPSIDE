using UnityEngine;

namespace Yeobaek
{
    [CreateAssetMenu(menuName = "여백 전술/카드")]
    public sealed class CardAsset : ScriptableObject
    {
        [SerializeField] private Card rules;
        [SerializeField] private Sprite artwork;
        public Card Rules => rules;
        public Sprite Artwork => artwork;
    }
}
