using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    // 스테이지의 페이지 순서와 영입 후보, 파티 규칙을 묶는다.
    [CreateAssetMenu(menuName = "여백 전술/공책")]
    public sealed class CampaignStageAsset : ScriptableObject
    {
        [SerializeField] private string title;
        [Min(1)] [SerializeField] private int maxAllies = 2;
        [Min(0)] [SerializeField] private int diceRollCount, diceKeepCount;
        [Tooltip("페이지를 전환한 아군이 도착한 면에서 그 턴에 처음 공격할 때 받는 추가 피해.")]
        [Min(0)] [SerializeField] private int flipAttackBonus;
        [SerializeField] private StageAsset[] pages = System.Array.Empty<StageAsset>();
        [SerializeField] private AllyAsset[] recruits = System.Array.Empty<AllyAsset>();
        [SerializeField] private BossPattern[] patterns = System.Array.Empty<BossPattern>();
        public AllyAsset[] Recruits => recruits;
        public StageAsset[] Pages => pages;
        public CampaignStage ToRules() => new CampaignStage
        {
            name = title, maxAllies = maxAllies, diceRollCount = diceRollCount, diceKeepCount = diceKeepCount,
            flipAttackBonus = flipAttackBonus,
            pages = pages.Where(p => p != null).Select(p => p.ToRules()).ToArray(),
            recruits = recruits.Where(a => a != null).Select(a => a.ToRules()).ToArray(), patterns = patterns
        };
    }
}
