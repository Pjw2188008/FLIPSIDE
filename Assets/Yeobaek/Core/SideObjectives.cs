using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    // 페이지별 승리 조건과 양면 연결 지점, 보스의 부하 소환을 처리한다.
    public sealed partial class Battle
    {
        private readonly List<Placement> plannedSummons = new List<Placement>();
        public IReadOnlyList<Placement> PlannedSummons => plannedSummons;
        public int LinkedSides { get; private set; }
        public bool LinkVisited(int side) => (LinkedSides & (1 << side)) != 0;
        public Cell LinkCell(int side) => new Cell(side, Stage.pageLink.x, Stage.pageLink.y);
        public Cell? EscapeGoal => Stage.goal == EncounterGoal.Escape && Contains(Stage.escape) ? Stage.escape : null;
        public int SurvivalRoundsLeft => Stage.goal == EncounterGoal.Survive ? Math.Max(0, Stage.survivalRounds - Turn + 1) : 0;

        private bool EncounterComplete(bool completedRound) => Stage.goal switch
        {
            EncounterGoal.Survive => completedRound && SurvivalRoundsLeft <= 1,
            EncounterGoal.Escape => Hero.Hp > 0 ? EscapeGoal == Hero.At : LivingAllies.Any(a => EscapeGoal == a.At),
            _ => Enemies.Any(e => e.Commander) ? !Alive.Any(e => e.Commander) : !Alive.Any()
        };
        public int SummonedCount => Alive.Count(enemy => enemy.Summoned);
        public int RoundsUntilSummon => Stage.summonInterval <= 0 ? 0 :
            (Stage.summonInterval - Turn % Stage.summonInterval) % Stage.summonInterval;

        private void VisitPageLink(Ally ally)
        {
            var link = Stage.pageLink;
            if (link == null || ally.Hp <= 0 || ally.At != LinkCell(ally.At.side) || LinkVisited(ally.At.side)) return;
            LinkedSides |= 1 << ally.At.side;
            if (LinkedSides != 3) return;
            foreach (var member in LivingAllies) GainShield(Math.Max(0, link.shield), member);
            Emit("pageLink", ally.At);
        }

        private bool CanSummonOn(int side) => Alive.Any(enemy => enemy.Boss && (enemy.MirrorBoss || enemy.At.side == side));

        private void ForecastSummons()
        {
            plannedSummons.Clear();
            int interval = Stage.summonInterval;
            var waves = Stage.bossWaves;
            if (interval <= 0 || Turn % interval != 0 || Stage.summonLimit <= 0 || waves == null || waves.Length == 0) return;
            var seen = new HashSet<Cell>();
            plannedSummons.AddRange(waves[(Turn / interval - 1) % waves.Length].foes
                .Where(foe => Contains(foe.at) && !Blocked(foe.at) && !IsBossType(Rules.Enemy(foe.kind)) &&
                    CanSummonOn(foe.at.side) && seen.Add(foe.at)));
        }

        private void ResolveSummons()
        {
            int remaining = Stage.summonLimit - SummonedCount;
            foreach (var placement in plannedSummons)
            {
                if (remaining <= 0) break;
                if (!CanSummonOn(placement.at.side) || !Free(placement.at)) continue;
                var enemy = Spawn(placement.kind, placement.at, Enemies.Count == 0 ? 0 : Enemies.Max(e => e.Id) + 1);
                enemy.Summoned = true;
                Enemies.Add(enemy);
                Emit("summon", placement.at, detail: placement.kind);
                remaining--;
            }
            plannedSummons.Clear();
        }

        private void DismissSummons()
        {
            if (Stage.summonInterval <= 0 || !Enemies.Any(e => e.Boss) || Alive.Any(e => e.Boss)) return;
            foreach (var enemy in Alive.Where(e => e.Summoned).ToArray())
            {
                enemy.Hp = 0;
                Emit("erase", enemy.At);
            }
            plannedSummons.Clear();
        }
    }
}
