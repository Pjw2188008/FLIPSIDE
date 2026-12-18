using UnityEngine;

namespace Yeobaek
{
    // 카드 한 장의 전투 규칙과 표시용 그림을 연결한다.
    [CreateAssetMenu(menuName = "여백 전술/카드")]
    public sealed class CardAsset : ScriptableObject
    {
        [SerializeField] private Card rules;
        [SerializeField] private Sprite artwork;
        public Card Rules => rules;
        public Sprite Artwork => artwork;
    }
}
