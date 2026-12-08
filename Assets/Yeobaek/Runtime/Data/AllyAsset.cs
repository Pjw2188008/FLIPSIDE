using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    [CreateAssetMenu(menuName = "여백 전술/아군")]
    public sealed class AllyAsset : ScriptableObject
    {
        [SerializeField] private string id, title, role;
        [TextArea] [SerializeField] private string description;
        [Min(1)] [SerializeField] private int health;
        [SerializeField] private UnitView unitPrefab;
        [SerializeField] private Sprite portrait;
        [SerializeField] private CardAsset[] startingCards;
        public string Id => id;
        public UnitView UnitPrefab => unitPrefab;
        public Sprite Portrait => portrait;
        public AllyType ToRules() => new AllyType
        {
            id = id, name = title, role = role, description = description, hp = health,
            cards = startingCards.Where(c => c != null).Select(c => c.Rules.id).ToArray()
        };
    }
}
