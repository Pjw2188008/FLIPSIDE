using UnityEngine;

namespace Yeobaek
{
    // 페이지와 전투 연출에 쓰는 Inspector 설정을 모은다.
    [CreateAssetMenu(menuName = "FLIPSIDE/전투 연출")]
    public sealed class BattlePresentation : ScriptableObject
    {
        [Header("연출 켜기")]
        public bool enhanced = true;
        public bool paperTurn = true, attackMotion = true, reactions = true, erase = true,
            particles = true, strongImpacts = true, inkOnReverse = true;

        [Header("종이 전환")]
        [Min(.01f)] public float turnSeconds = .43f;
        public bool reverseTurnDirection;
        [Range(0, .5f)] public float curl = .23f;
        [Range(0, 1)] public float shadow = .24f;
        [Range(0, .05f)] public float edgeFlutter = .012f;

        [Header("공격과 피격")]
        [Range(.5f, 2)] public float attackSpeed = 1;
        [Range(0, 1)] public float meleeReach = .27f;
        [Range(0, 1)] public float hitRecoil = .11f;
        [Min(.01f)] public float flashSeconds = .12f;
        [Min(.01f)] public float projectileSeconds = .19f;
        [Min(0)] public float damageTextSeconds = .39f;
        [Min(.1f)] public float damageTextScale = 1.1f;
        [Min(1)] public int strongDamage = 7;
        [Min(0)] public float hitStopSeconds = .055f;
        [Min(0)] public float shakePixels = 3.2f;
        [Min(.01f)] public float eraseSeconds = .34f;
        [Min(1)] public float bossEraseScale = 1.45f;

        [Header("종이 VFX")]
        public PaperFlecks flecksPrefab;
        public Color graphite = new Color(.31f, .26f, .31f);
        public Color heal = new Color(.29f, .51f, .35f);
        public Color guard = new Color(.31f, .45f, .48f);
        public Color reverseInk = new Color(.37f, .30f, .49f);
        public Color paper = new Color(.77f, .68f, .52f);
    }
}
