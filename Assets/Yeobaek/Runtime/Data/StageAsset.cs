using System;
using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    // 한 페이지의 양면 배치, 목표, 지형, 소환과 보상을 편집한다.
    [CreateAssetMenu(menuName = "여백 전술/스테이지")]
    public sealed class StageAsset : ScriptableObject
    {
        [Serializable]
        public sealed class EnemyPlacement
        {
            public EnemyAsset enemy;
            public Vector2Int coordinate;
            [Min(0)] public int layoutRadius = Placement.DefaultLayoutRadius;
        }

        [Serializable]
        public sealed class TerrainPlacement
        {
            public TerrainAsset terrain;
            public Vector2Int coordinate;
        }

        [Serializable]
        public sealed class Face
        {
            public EnemyPlacement[] foes = Array.Empty<EnemyPlacement>();
            // 개편 전 저장의 명령은 당시 적 순서와 위치로만 재생할 수 있다.
            [HideInInspector] public EnemyPlacement[] legacyFoes = Array.Empty<EnemyPlacement>();
            public TerrainPlacement[] terrain = Array.Empty<TerrainPlacement>();
        }

        public enum Reward { Card, Augment }

        [Serializable] private sealed class SummonWave
        {
            public EnemyPlacement[] front = Array.Empty<EnemyPlacement>(), back = Array.Empty<EnemyPlacement>();
        }

        [SerializeField] private string title, subtitle;
        [Min(1)] [SerializeField] private int width = 7, height = 7;
        [Tooltip("0 = 앞면, 1 = 뒷면. x와 y는 왼쪽 위 (0, 0) 기준입니다.")]
        [SerializeField] private Cell playerStart;
        [SerializeField] private Cell[] allyStarts = Array.Empty<Cell>();
        [SerializeField] private Face front = new Face(), back = new Face();
        [SerializeField] private Reward[] rewards = Array.Empty<Reward>();
        [SerializeField] private MapEffectAsset mapEffect;
        [SerializeField] private MapZone[] mapZones = Array.Empty<MapZone>();
        [SerializeField] private MapLine[] mapLines = Array.Empty<MapLine>();
        [SerializeField] private bool usePageLink;
        [SerializeField] private PageLink pageLink = new PageLink();
        [Tooltip("0이면 스테이지 설정을 사용합니다. 전환 후 도착한 면에서 첫 공격에 적용됩니다.")]
        [Min(0)] [SerializeField] private int flipAttackBonus;
        [Min(0)] [SerializeField] private int summonInterval, summonLimit;
        [SerializeField] private SummonWave[] bossWaves = Array.Empty<SummonWave>();
        [SerializeField] private EncounterGoal goal;
        [Min(1)] [SerializeField] private int survivalRounds = 1;
        [SerializeField] private Cell escape;
        [SerializeField] private MapEffectAsset secondEffect;
        [SerializeField] private MapZone[] secondZones = Array.Empty<MapZone>();
        [SerializeField] private MapLine[] secondLines = Array.Empty<MapLine>();
        [Min(0)] [SerializeField] private int firstInterval, secondInterval;
        [SerializeField] private bool secondFirst;
        [SerializeField] private Cell[] strongholds = Array.Empty<Cell>();
        [SerializeField] private CommandPhase[] commandPhases = Array.Empty<CommandPhase>();
        private bool Pair => mapEffect && secondEffect && mapEffect.Rules.kind != secondEffect.Rules.kind;
        public MapEffectAsset MapEffect => Pair && secondFirst ? secondEffect : mapEffect;
        public MapEffectAsset OtherEffect => !Pair ? null : secondFirst ? mapEffect : secondEffect;

        private MapEffectRules Layout(MapEffectAsset asset)
        {
            if (!asset) return null;
            bool first = asset == mapEffect;
            var copy = asset.Rules.WithLayout(first ? mapZones : secondZones, first ? mapLines : secondLines);
            int interval = first ? firstInterval : secondInterval;
            if (interval > 0) copy.interval = interval;
            return copy;
        }

        public Stage ToRules(bool legacyOpening = false)
        {
            return new Stage
            {
                name = title, subtitle = subtitle, start = playerStart, width = width, height = height, allyStarts = allyStarts,
                foes = new[] { front, back }.SelectMany((face, side) =>
                    (legacyOpening && face.legacyFoes.Length > 0 ? face.legacyFoes : face.foes)
                    .Where(p => p.enemy != null).Select(p => new Placement
                    { kind = p.enemy.Rules.id, at = At(side, p.coordinate), layoutRadius = p.layoutRadius })).ToArray(),
                map = new[] { front, back }.SelectMany((face, side) => face.terrain
                    .Where(p => p.terrain != null).Select(p => new Tile { id = p.terrain.Rules.id, at = At(side, p.coordinate) })).ToArray(),
                rewards = rewards.Select(r => r == Reward.Card ? "card" : "augment").ToArray(),
                mapEffect = Layout(MapEffect), secondEffect = Layout(OtherEffect),
                strongholds = strongholds, commandPhases = commandPhases,
                pageLink = usePageLink ? pageLink : null,
                flipAttackBonus = flipAttackBonus,
                goal = goal, survivalRounds = survivalRounds, escape = escape,
                summonInterval = summonInterval, summonLimit = summonLimit,
                bossWaves = bossWaves.Select(wave => new BossWave
                {
                    foes = new[] { wave.front, wave.back }.SelectMany((face, side) => face.Where(p => p.enemy != null)
                        .Select(p => new Placement { kind = p.enemy.Rules.id, at = At(side, p.coordinate) })).ToArray()
                }).ToArray()
            };
        }

        private static Cell At(int side, Vector2Int coordinate) => new Cell(side, coordinate.x, coordinate.y);
    }
}
