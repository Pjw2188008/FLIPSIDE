using System.Linq;
using NUnit.Framework;

namespace Yeobaek.Tests
{
    // 마지막 스테이지의 중첩 지도 효과와 보스 명령을 검증한다.
    public class StageFourTests
    {
        private static Battle Page(int page, string first = null)
        {
            var rules = AuthoredBattle.Rules();
            if (first != null)
                rules.chapters[2].pages[3].commandPhases[0].sequence = new[] { first, "cut" };
            var battle = new Battle(rules, 42);
            Assert.That(battle.StartDeveloperPage(3, page - 1, "stylus"), Is.True);
            battle.InjectDice(2, 3, 4, 5, 6);
            return battle;
        }

        [TestCase(1, 9, MapEffectKind.Ink, MapEffectKind.Blessing)]
        [TestCase(2, 10, MapEffectKind.Fold, MapEffectKind.Pressure)]
        [TestCase(3, 11, MapEffectKind.Storm, MapEffectKind.Tear)]
        [TestCase(4, 7, MapEffectKind.Fold, MapEffectKind.Tear)]
        public void AuthoredFacesAndLayers(int page, int count, MapEffectKind first, MapEffectKind second)
        {
            var b = Page(page);
            Assert.That(b.Alive.Count(), Is.EqualTo(count));
            Assert.That(b.Layers.Select(l => l.Rules.kind), Is.EqualTo(new[] { first, second }));
            Assert.That(b.BoardCells(0).Concat(b.BoardCells(1)).Count(), Is.EqualTo(242));
            Assert.That(b.Alive.All(e => AuthoredBattle.Catalog().Enemy(e.Type.id).UnitPrefab != null), Is.True);
        }

        [Test]
        public void FoldedStrikeEchoesExactlyOnce()
        {
            var b = Page(2);
            b.Player.At = new Cell(0, 4, 5);
            var near = b.FoeAt(new Cell(0, 4, 4));
            var far = b.FoeAt(near.At.Reverse);
            near.Shield = far.Shield = 0;
            int front = near.Hp, back = far.Hp;
            var preview = b.Describe("attack", 0);
            var choice = preview.Match(far.At);
            Assert.That(choice, Is.GreaterThanOrEqualTo(0));
            Assert.That(b.MapPressurePreview(preview.Options[choice]).Single().cell, Is.EqualTo(near.At));
            Assert.That(b.Use("attack", 0, choice), Is.True);
            Assert.That((front - near.Hp, back - far.Hp), Is.EqualTo((2, 4)));
        }

        [Test]
        public void OverlapResolvesInPageOrderWithIndependentTimers()
        {
            var b = Page(1);
            b.Stage.mapEffect.interval = 1;
            b.Stage.secondEffect.interval = 2;
            b.Stage.secondEffect.zones[0].cells = b.Stage.mapEffect.zones[0].cells;
            b.StartStage(b.StageIndex);
            b.InjectDice(2, 3, 4, 5, 6);
            b.Enemies.Clear();
            b.Enemies.Add(b.Spawn("slime", new Cell(1, 0, 0), 0));
            b.Player.At = b.Stage.mapEffect.zones[0].cells.First();
            int hp = b.Player.Hp;
            Assert.That(b.NextShift(b.Layers[0]), Is.EqualTo(1));
            Assert.That(b.NextShift(b.Layers[1]), Is.EqualTo(2));
            Assert.That(b.EndTurn(), Is.True);
            Assert.That((hp - b.Player.Hp, b.Player.Shield), Is.EqualTo((2, 3)));
        }

        [Test]
        public void SovereignDiesOnOneFaceAndEndsFightWithTroopsLeft()
        {
            var b = Page(4);
            var boss = b.Alive.Single(e => e.Commander);
            Assert.That(boss.Hp, Is.EqualTo(132));
            Assert.That(b.FoeAt(boss.At.Reverse), Is.Null);
            Assert.That(b.Stage.strongholds.Distinct().Count(), Is.EqualTo(6));
            Assert.That(b.FlipAttackBonus, Is.EqualTo(3));
            // 마지막 거점에서 첫 거점으로 돌아올 때도 전환 후 기본 이동 거리 안에 둔다.
            var route = b.Stage.strongholds;
            for (int i = 0; i < route.Length; i++)
            {
                var next = route[(i + 1) % route.Length];
                Assert.That(next.side, Is.Not.EqualTo(route[i].side));
                Assert.That(route[i].Reverse.Distance(next), Is.LessThanOrEqualTo(b.Rules.Card("move").distance));
            }
            b.Player.At = boss.At.Offset(0, 1);
            boss.Hp = 1;
            Assert.That(b.Use("attack", 0, b.Describe("attack", 0).Match(boss.At)), Is.True);
            Assert.That(b.Phase, Is.EqualTo(Phase.Won));
            Assert.That(b.Layers, Is.Empty);
            Assert.That(b.Alive.Count(), Is.EqualTo(6));
        }

        [Test]
        public void KillBreaksOneFrozenPressureCentre()
        {
            var b = Page(4, "living");
            var boss = b.Alive.Single(e => e.Commander);
            var target = b.Orders.Keys.First();
            var remaining = b.Orders.Values.Last();
            var tiles = b.EnemyRanges(boss).Now;
            target.At = new Cell(0, 4, 6);
            target.Shield = 0;
            target.Hp = 1;
            Assert.That(b.EnemyRanges(boss).Now, Is.EqualTo(tiles));
            Assert.That(b.Use("attack", 0, b.Describe("attack", 0).Match(target.At)), Is.True);
            Assert.That(b.Orders.Count, Is.EqualTo(1));
            Assert.That(b.EnemyRanges(boss).Now, Is.EquivalentTo(b.BoardCells(0).Concat(b.BoardCells(1))
                .Where(q => q.Distance(remaining) == 1)));
        }

        [Test]
        public void DrainBypassesShieldAndCannotRaiseBossAboveMaximum()
        {
            var b = Page(4, "drain");
            var boss = b.Alive.Single(e => e.Commander);
            var victim = b.Orders.Keys.Single();
            boss.Hp = 129;
            victim.Hp = 5;
            victim.Shield = 7;
            using var turn = b.EnemyTurn().GetEnumerator();
            Assert.That(turn.MoveNext(), Is.True);
            Assert.That((victim.Hp, victim.Shield, boss.Hp), Is.EqualTo((0, 7, 132)));
        }

        [Test]
        public void FoldSpendsOnlySuccessfulTransfers()
        {
            var b = Page(4, "foldOrder");
            var first = b.Orders.Keys.First();
            var second = b.Orders.Keys.Last();
            var to = first.At.Reverse;
            b.Player.At = second.At.Reverse;
            var frames = b.EnemyTurn().ToArray();
            Assert.That(first.At, Is.EqualTo(to));
            Assert.That(frames.Count(f => f.Enemy == first), Is.EqualTo(1));
            Assert.That(frames.Any(f => f.Enemy == second), Is.True);
        }

        [Test]
        public void StormDamagesBeforeTearingAndOccupiedCellsWait()
        {
            var b = Page(3);
            b.Stage.mapEffect.interval = b.Stage.secondEffect.interval = 1;
            b.StartStage(b.StageIndex);
            b.Enemies.Clear();
            b.Enemies.Add(b.Spawn("slime", new Cell(1, 0, 0), 0));
            var tile = new Cell(0, 4, 6);
            b.Hero.At = tile;
            int hp = b.Hero.Hp;
            b.InjectDice(1, 2, 3, 4, 5);
            Assert.That(b.EndTurn(), Is.True);
            Assert.That(hp - b.Hero.Hp, Is.EqualTo(3));
            Assert.That(b.MapMarks, Does.Contain((tile, MapMark.Pending)));
            b.InjectDice(1, 2, 3, 4, 5);
            Assert.That(b.Use("move", -1, freeMove: true), Is.True);
            Assert.That(b.MapMarks.Where(m => m.cell == tile).Single().kind, Is.EqualTo(MapMark.Removed));
            Assert.That(b.Blocked(tile), Is.True);
        }

        [Test]
        public void EmptyRosterSkipsOrdersAndLocksBothFinalLines()
        {
            var b = Page(4);
            var boss = b.Alive.Single(e => e.Commander);
            b.Enemies.RemoveAll(e => !e.Commander);
            boss.Hp = 44;
            Assert.That(b.EndTurn(), Is.True);
            Assert.That((boss.BossPhase, b.Command.id), Is.EqualTo((3, "final")));
            var lines = b.EnemyRanges(boss).Now.ToArray();
            Assert.That(lines.Count(q => q.side == 0), Is.EqualTo(11));
            Assert.That(lines.Count(q => q.side == 1), Is.EqualTo(11));
            b.Hero.At = b.NextStronghold.Value;
            Assert.That(b.EnemyRanges(boss).Now, Is.EqualTo(lines));
            b.InjectDice(1, 2, 3, 4, 5);
            Assert.That(b.EndTurn(), Is.True);
            Assert.That(b.Command.id, Is.EqualTo("cut"));
            Assert.That(boss.Hp, Is.EqualTo(44));
        }

        [Test]
        public void CollapseFollowsTheAnnouncedTearsOnly()
        {
            var b = Page(4, "collapse");
            Assert.That(b.Command.id, Is.EqualTo("cut"));
            b.Stage.secondEffect.interval = 1;
            b.StartStage(b.StageIndex);
            Assert.That(b.Command.id, Is.EqualTo("collapse"));
            var centres = b.MapMarks.Where(m => m.kind == MapMark.Forecast).Select(m => m.cell).ToArray();
            Assert.That(centres.Length, Is.EqualTo(4));
            Assert.That(centres.Intersect(b.Stage.strongholds), Is.Empty);
            var danger = b.EnemyRanges(b.Alive.Single(e => e.Commander)).Now;
            Assert.That(danger, Is.EquivalentTo(b.BoardCells(0).Concat(b.BoardCells(1))
                .Where(q => centres.Any(c => c.side == q.side && c.Distance(q) <= 1))));
        }

        [Test]
        public void PhaseTransitionLeavesForecastIntactAndNeverReverses()
        {
            var b = Page(4);
            var boss = b.Alive.Single(e => e.Commander);
            boss.Hp = 88;
            Assert.That(b.Command.id, Is.EqualTo("order"));
            Assert.That(b.EndTurn(), Is.True);
            Assert.That((boss.BossPhase, b.Command.id), Is.EqualTo((2, "living")));
            Assert.That(b.NextStronghold.HasValue, Is.True);
            var from = boss.At;
            b.Player.At = b.NextStronghold.Value;
            boss.Hp = 93;
            b.InjectDice(1, 2, 3, 4, 5);
            Assert.That(b.EndTurn(), Is.True);
            Assert.That(boss.At, Is.EqualTo(from));
            Assert.That(boss.BossPhase, Is.EqualTo(2));
            Assert.That(b.Command.id, Is.EqualTo("drain"));
        }
    }
}
