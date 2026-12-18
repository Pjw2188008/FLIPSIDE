using UnityEngine;

namespace Yeobaek
{
    // 첫 스테이지 보스의 패턴과 페이즈별 실행 순서를 설정한다.
    [CreateAssetMenu(menuName = "여백 전술/보스 패턴")]
    public sealed class BossAsset : ScriptableObject
    {
        [SerializeField] private EnemyAsset enemy;
        [SerializeField] private BossPattern[] patterns;
        [Tooltip("패턴 ID를 실행 순서대로 입력합니다.")]
        [SerializeField] private string[] phaseOne, phaseTwo;
        [Range(1, 99)] [SerializeField] private int phaseTwoPercent = 50;
        [Min(0)] [SerializeField] private int weakness = 3;

        public EnemyAsset Enemy => enemy;
        public void Configure(Rules rules)
        {
            rules.bossPatterns = patterns;
            rules.bossPhaseOne = phaseOne;
            rules.bossPhaseTwo = phaseTwo;
            rules.bossPhaseTwoPercent = phaseTwoPercent;
            rules.bossWeakness = weakness;
        }
    }
}
