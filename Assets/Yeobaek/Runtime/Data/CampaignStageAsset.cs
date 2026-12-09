using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    [CreateAssetMenu(menuName = "여백 전술/공책")]
    public sealed class CampaignStageAsset : ScriptableObject
    {
        [SerializeField] private string title;
        [Min(1)] [SerializeField] private int maxAllies = 2;
        [Min(0)] [SerializeField] private int diceRollCount, diceKeepCount;
        [SerializeField] private StageAsset[] pages = System.Array.Empty<StageAsset>();
        [SerializeField] private AllyAsset[] recruits = System.Array.Empty<AllyAsset>();
        [SerializeField] private BossPattern[] patterns = System.Array.Empty<BossPattern>();
        public AllyAsset[] Recruits => recruits;
        public StageAsset[] Pages => pages;
        public CampaignStage ToRules() => new CampaignStage
        {
            name = title, maxAllies = maxAllies, diceRollCount = diceRollCount, diceKeepCount = diceKeepCount,
            pages = pages.Where(p => p != null).Select(p => p.ToRules()).ToArray(),
            recruits = recruits.Where(a => a != null).Select(a => a.ToRules()).ToArray(), patterns = patterns
        };
    }
}
