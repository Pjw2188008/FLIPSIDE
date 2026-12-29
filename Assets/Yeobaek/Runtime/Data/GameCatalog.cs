using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    // 에셋을 ID로 찾고 새 게임에서 독립적으로 사용할 규칙을 만든다.
    [CreateAssetMenu(menuName = "여백 전술/게임 데이터 모음")]
    public sealed class GameCatalog : ScriptableObject
    {
        [SerializeField] private CardAsset[] cards;
        [SerializeField] private AugmentAsset[] augments;
        [SerializeField] private EnemyAsset[] enemies;
        [SerializeField] private TerrainAsset[] terrain;
        [SerializeField] private StageAsset[] stages;
        [SerializeField] private CampaignStageAsset[] chapters = System.Array.Empty<CampaignStageAsset>();
        [SerializeField] private BossAsset boss;
        [SerializeField] private CardAsset[] starterCards;
        [SerializeField] private RewardGroup[] openingRewards;
        [Min(1)] [SerializeField] private int playerHp = 30, dicePerTurn = 3, loadoutLimit = 6, augmentLimit = 5;

        [Min(1)] [SerializeField] private int diceRollCount = 5;
        [Min(0)] [SerializeField] private int extraDiceRolled = 1, extraDiceKept = 1;
        [Min(0)] [SerializeField] private int extraRollPerAlly = 2, extraKeepPerAlly = 2;
        [Range(1, 100)] [SerializeField] private int revivalPercent = 50;

        [SerializeField] private TacticalRules tactics = new TacticalRules();

        public CardAsset Card(string id) => cards.FirstOrDefault(x => x.Rules.id == id);
        public AugmentAsset Augment(string id) => augments.FirstOrDefault(x => x.Rules.id == id);
        public TerrainAsset Terrain(string id) => terrain.FirstOrDefault(x => x.Rules.id == id);
        public EnemyAsset Enemy(string id) => boss.Enemy.Rules.id == id ? boss.Enemy : enemies.FirstOrDefault(x => x.Rules.id == id);
        public AllyAsset Ally(string id) => chapters.SelectMany(c => c.Recruits).FirstOrDefault(a => a.Id == id);
        public MapEffectAsset MapEffect(int stageIndex, bool secondary = false)
        {
            var page = stages.Concat(chapters.SelectMany(c => c.Pages.Where(p => p != null)))
            .ElementAtOrDefault(stageIndex);
            return secondary ? page?.OtherEffect : page?.MapEffect;
        }

        // 새 판에 넘길 규칙을 복사해 카드 조건이나 연습용 설정 변경이 원본 에셋에 남지 않게 한다.
        public Rules CreateRules(bool legacyOpening = false)
        {
            var rules = new Rules
            {
                tactics = tactics,
                cards = cards.Select(x => x.Rules).ToArray(), augments = augments.Select(x => x.Rules).ToArray(),
                enemies = enemies.Append(boss.Enemy).Select(x => x.Rules).ToArray(), terrain = terrain.Select(x => x.Rules).ToArray(),
                stages = stages.Select(x => x.ToRules(legacyOpening)).ToArray(), starter = starterCards.Select(x => x.Rules.id).ToArray(),
                chapters = chapters.Select(x => x.ToRules()).ToArray(),
                extraRollPerAlly = extraRollPerAlly, extraKeepPerAlly = extraKeepPerAlly, revivalPercent = revivalPercent,
                openingRewards = openingRewards, playerHp = playerHp, dicePerTurn = dicePerTurn,
                diceRollCount = diceRollCount, extraDiceRolled = extraDiceRolled, extraDiceKept = extraDiceKept,
                loadoutLimit = loadoutLimit, augmentLimit = augmentLimit
            };
            boss.Configure(rules);
            // The engine owns its copy. It never mutates an authored asset or another run.
            var copy = JsonUtility.FromJson<Rules>(JsonUtility.ToJson(rules));
            // Unity's inline serialization may turn a null reference into a default object.
            foreach (var pair in rules.stages.Concat(rules.chapters.SelectMany(c => c.pages))
                .Zip(copy.stages.Concat(copy.chapters.SelectMany(c => c.pages)), (source, target) => (source, target)))
            {
                if (pair.source.mapEffect == null) pair.target.mapEffect = null;
                if (pair.source.secondEffect == null) pair.target.secondEffect = null;
                if (pair.source.pageLink == null) pair.target.pageLink = null;
            }
            return copy;
        }
    }
}
