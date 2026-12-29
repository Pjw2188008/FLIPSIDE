using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    public enum Bookmark { None, Mend, Guard, Dice, Stride }

    // 페이지별 승리 조건과 양면 연결 지점, 보스의 부하 소환을 처리한다.
    public sealed partial class Battle
    {
        // 보스 직전 페이지의 선택 목표. 시드와 명령에서 다시 계산하므로 별도 저장 슬롯이 필요 없다.
        public bool BookmarksEnabled { get; }
        public const int BookmarkDeadline = 3, BookmarkDuration = 2;
        public const int BookmarkHeal = 4, BookmarkShield = 3, BookmarkStride = 2;
        public Bookmark CollectedBookmark { get; private set; }
        public Bookmark BossBookmark { get; private set; }
        private readonly Cell?[] bookmarks = new Cell?[2];
        public int BookmarkTurnsLeft => Phase == Phase.Battle && CollectedBookmark == Bookmark.None &&
            bookmarks[0].HasValue ? Math.Max(0, BookmarkDeadline + 1 - Turn) : 0;
        public Cell? BookmarkCell(int side) => BookmarkTurnsLeft > 0 ? bookmarks[side] : null;
        public Bookmark BookmarkForSide(int side) => side == 0
            ? (ChapterNumber is 1 or 3 ? Bookmark.Mend : Bookmark.Guard)
            : (ChapterNumber is 1 or 4 ? Bookmark.Dice : Bookmark.Stride);
        public Bookmark BookmarkAt(Cell at) => BookmarkCell(at.side) == at ? BookmarkForSide(at.side) : Bookmark.None;
        public bool BookmarkActive => BossBookmark != Bookmark.None && Turn <=
            (BossBookmark == Bookmark.Mend ? 1 : BookmarkDuration);

        private void PrepareBookmarks()
        {
            bookmarks[0] = bookmarks[1] = null;
            CollectedBookmark = Bookmark.None;
            if (!BookmarksEnabled || ChapterNumber > 4 || PageNumber != 3 || PageCount != 4 ||
                Stage.goal != EncounterGoal.DefeatAll || Enemies.Any(e => e.Boss)) return;

            // 시작 지점에서 걸어갈 수 있고 반대 면으로 넘어갈 수 있는 칸만 후보로 삼는다.
            // 찢김 예고와 연결점은 피하고, 전투와 별도의 난수로 보상과 주사위 순서를 보존한다.
            var random = new Random(unchecked((int)encounterSeed ^ (StageIndex + 1) * 7919));
            var avoid = new HashSet<Cell>(MapMarks.Select(m => m.cell));
            if (Layer(MapEffectKind.Tear) is MapLayer tear) avoid.UnionWith(MapZoneCells(tear, 0));
            bool Open(Cell at) => Free(at) && TerrainAt(at) == null && !avoid.Contains(at) &&
                (Stage.pageLink == null || at != LinkCell(at.side));
            var paths = LivingAllies.SelectMany(a => Points(a.At, 4))
                .Where(p => p.At.side == 0).GroupBy(p => p.At)
                .Select(g => g.OrderBy(p => p.Distance).First()).ToArray();
            var back = paths.Where(p => Open(p.At.Reverse) && Open(p.At))
                .OrderBy(p => Math.Abs(p.Distance - 3)).ThenBy(p => random.Next()).FirstOrDefault();
            if (back == null) return;
            var front = paths.Where(p => Open(p.At) && !back.Path.Contains(p.At))
                .OrderBy(p => Math.Abs(p.Distance - 2)).ThenBy(p => random.Next()).FirstOrDefault();
            if (front == null) return;
            bookmarks[0] = front.At;
            bookmarks[1] = back.At.Reverse;
        }

        private void CollectBookmark()
        {
            var reward = BookmarkAt(Player.At);
            if (reward != Bookmark.None) CollectedBookmark = reward;
        }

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
