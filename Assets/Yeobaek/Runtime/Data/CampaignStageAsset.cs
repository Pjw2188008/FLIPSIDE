using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    [CreateAssetMenu(menuName = "여백 전술/공책")]
    public sealed class CampaignStageAsset : ScriptableObject
    {
        [SerializeField] private string title;
        [Min(1)] [SerializeField] private int maxAllies = 2;
        [SerializeField] private StageAsset[] pages;
        [SerializeField] private AllyAsset[] recruits;
        [SerializeField] private BossPattern[] patterns;
        public AllyAsset[] Recruits => recruits;
        public CampaignStage ToRules() => new CampaignStage
        {
            name = title, maxAllies = maxAllies,
            pages = pages.Where(p => p != null).Select(p => p.ToRules()).ToArray(),
            recruits = recruits.Where(a => a != null).Select(a => a.ToRules()).ToArray(), patterns = patterns
        };
    }
}
