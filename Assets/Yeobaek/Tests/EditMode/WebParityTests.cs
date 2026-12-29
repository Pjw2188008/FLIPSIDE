using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Yeobaek.Tests
{
    // 실제 카탈로그에서 만든 전투로 캠페인 진행과 보스 규칙을 검증한다.

    /// <summary>실제 카탈로그에서 테스트용 전투를 만드는 공통 준비 코드다.</summary>
    internal static class AuthoredBattle
    {
        public static GameCatalog Catalog()
            => AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/Yeobaek/Data/Catalog.asset");

        public static Rules Rules() => Catalog().CreateRules();
    }

    /// <summary>캠페인 페이지 전환과 보스 패턴을 규칙 수준에서 확인한다.</summary>
    public sealed class CampaignTests
    {
        private static Battle ReachBossRound(int page, int round)
        {
            var battle = EnterSecondStage("shooter");
            battle.StartStage(page);
            for (int turn = 1; turn < round; turn++)
            {
                battle.Hero.At = new Cell(0, 0, 6);
                battle.Party[1].At = new Cell(1, 6, 6);
                foreach (var ally in battle.Party) ally.Hp = ally.Max;
                battle.InjectDice(1, 1, 1, 1, 1);
                Assert.That(battle.EndTurn(), Is.True);
                foreach (var summon in battle.Alive.Where(e => e.Summoned).ToArray()) summon.Hp = 0;
            }
            battle.InjectDice(1, 1, 1, 1, 1);
            return battle;
        }

        [TestCase(7, 6)]
        [TestCase(11, 5)]
        public void LaterBossPatternsCoverBothFacesWithDifferentShapesAndAnEscape(int page, int rounds)
        {
            for (int round = 1; round <= rounds; round++)
            {
                var battle = ReachBossRound(page, round);
                var bosses = battle.Alive.Where(e => e.Boss).ToArray();
                var pattern = battle.ActiveBossPattern(bosses[0]);
                var danger = bosses.SelectMany(e => battle.EnemyRanges(e).Now).ToHashSet();
                var front = danger.Where(q => q.side == 0).Select(q => q.Reverse).ToHashSet();
                var back = danger.Where(q => q.side == 1).ToHashSet();
                Assert.That(Battle.BossFaceShape(pattern, 0), Is.Not.EqualTo(Battle.BossFaceShape(pattern, 1)), pattern.id);
                Assert.That(front.SetEquals(back), Is.False, pattern.id);
                Assert.That(front.Count, Is.GreaterThan(6), pattern.id);
                Assert.That(back.Count, Is.GreaterThan(6), pattern.id);
                if (danger.Contains(battle.Hero.At))
                    Assert.That(battle.Describe("move", 0).Options.Any(option => option.At.HasValue && !danger.Contains(option.At.Value)),
                        Is.True, pattern.id);
                if (bosses.Length == 2)
                {
                    Assert.That(battle.EnemyRanges(bosses[0]).Now.Intersect(battle.EnemyRanges(bosses[1]).Now), Is.Empty);
                    bosses[1].Hp = 0;
                    Assert.That(battle.EnemyRanges(bosses[0]).Now.Select(q => q.side).Distinct().Count(), Is.EqualTo(2));
                }
            }
        }

        [Test]
        public void TwinSealBlocksBothCardAndPassageOnlyOnTheMarkedSide()
        {
            var battle = ReachBossRound(7, 5);
            Assert.That(battle.BossLocks, Is.EqualTo(new[] { (BossActionLock.Flip, 0) }));
            battle.Hero.At = battle.LinkCell(0);
            Assert.That(battle.Describe("flip", 0).Reason, Does.Contain("양면 전환이 봉인"));
            Assert.That(battle.Tear(), Is.False);
            Assert.That(battle.Describe("move", 0).Reason, Is.Empty);
            Assert.That(battle.SelectAlly(battle.Party[1].Id), Is.True);
            Assert.That(battle.FlipRestriction, Is.Empty);
        }

        [Test]
        public void DestroyerSealsGuardOnOneSideAndCanBeInterruptedAcrossBothFaces()
        {
            var guarded = ReachBossRound(11, 4);
            Assert.That(guarded.BossLocks, Is.EqualTo(new[] { (BossActionLock.Guard, 0) }));
            Assert.That(guarded.Describe("guard", 0).Reason, Does.Contain("방어 카드가 봉인"));
            guarded.Hero.At = guarded.Hero.At.Reverse;
            Assert.That(guarded.Describe("guard", 0).Reason, Is.Empty);

            var battle = ReachBossRound(11, 5);
            var boss = battle.Alive.Single(e => e.Boss);
            Assert.That(battle.BossCanBeInterrupted, Is.True);
            var aim = boss.At.Offset(1, 0);
            battle.Hero.At = aim;
            var ally = battle.Party[1];
            ally.At = aim.Reverse;
            int frontHit = battle.Describe("attack", 0).Match(boss.At);
            Assert.That(frontHit, Is.GreaterThanOrEqualTo(0));
            Assert.That(battle.Use("attack", 0, frontHit), Is.True);
            Assert.That(battle.ResonanceCancelled, Is.False);
            Assert.That(battle.SelectAlly(ally.Id), Is.True);
            int backHit = battle.Describe("throw", 1).Match(boss.At.Reverse);
            Assert.That(backHit, Is.GreaterThanOrEqualTo(0));
            Assert.That(battle.Use("throw", 1, backHit), Is.True);
            Assert.That(battle.ResonanceCancelled, Is.True);
            Assert.That(battle.EnemyRanges(boss).Now, Is.Empty);
        }

        [Test]
        public void BookmarksCarryOnlyOneChoiceIntoEachBossFight()
        {
            for (int chapter = 0; chapter < 4; chapter++)
            foreach (int side in new[] { 0, 1 })
            {
                var rules = AuthoredBattle.Rules();
                foreach (var page in rules.stages.Concat(rules.chapters.SelectMany(c => c.pages)))
                    page.rewards = System.Array.Empty<string>();
                var b = new Battle(rules, 42, varyEncounters: true);
                var legacy = new Battle(rules, 42, varyEncounters: true, bookmarks: false);
                foreach (var run in new[] { b, legacy })
                    Assert.That(run.StartDeveloperPage(chapter, 2, chapter == 0 ? null : "stylus"), Is.True);
                Assert.That(legacy.BookmarkTurnsLeft, Is.Zero);
                Assert.That(b.RolledDice, Is.EqualTo(legacy.RolledDice));
                var front = b.BookmarkCell(0).Value;
                var back = b.BookmarkCell(1).Value;
                b.InjectDice(4, 5, 6);
                if (side == 0)
                {
                    b.Player.At = b.BoardCells(0).First(q => q.Distance(front) == 1 && b.Free(q));
                    int move = b.Describe("move", -1, freeMove: true).Match(front);
                    Assert.That(b.Use("move", -1, move, freeMove: true), Is.True);
                }
                b.Player.At = back.Reverse;
                Assert.That(b.Use("flip", 0), Is.True);
                var choice = b.BookmarkForSide(side);
                Assert.That(b.CollectedBookmark, Is.EqualTo(choice));
                Assert.That(b.BookmarkTurnsLeft, Is.Zero);
                foreach (var run in new[] { b, legacy })
                {
                    Assert.That(run.ClearDeveloperEncounter(), Is.True);
                    foreach (var ally in run.Party) ally.Hp = ally.Max - 8;
                    Assert.That(run.NextStage(), Is.True);
                }
                Assert.That(b.BossBookmark, Is.EqualTo(choice));
                Assert.That(b.DiceToKeep - legacy.DiceToKeep, Is.EqualTo(choice == Bookmark.Dice ? 1 : 0));
                Assert.That(b.FreeMoveDistance - legacy.FreeMoveDistance, Is.EqualTo(choice == Bookmark.Stride ? 2 : 0));
                foreach (var ally in b.Party)
                {
                    Assert.That(ally.Shield, Is.EqualTo(choice == Bookmark.Guard ? 3 : 0));
                    Assert.That(ally.Max - ally.Hp, Is.EqualTo(choice == Bookmark.Mend ? 4 : 8));
                }
                // 보스 공격으로 전멸하지 않도록 효과 지속 시간만 분리해 확인한다.
                foreach (var ally in b.Party) ally.Hp = ally.Max = 500;
                for (int turn = 2; turn <= 3; turn++)
                {
                    b.InjectDice(1, 2, 3);
                    Assert.That(b.EndTurn(), Is.True);
                    Assert.That(b.Turn, Is.EqualTo(turn), $"{chapter} / {choice} / {b.Phase}");
                    Assert.That(b.BookmarkActive, Is.EqualTo(turn == 2 && choice != Bookmark.Mend));
                }
            }
        }

        [Test]
        public void VisitingTheLinkOnBothSidesShieldsThePartyOnce()
        {
            var battle = EnterSecondStage("shooter");
            var ally = battle.Party[1];
            battle.Hero.At = battle.LinkCell(0).Offset(0, 1);
            ally.At = battle.LinkCell(1).Offset(0, 1);
            battle.InjectDice(1, 1, 1, 1, 1);
            int front = battle.Describe("move", 0).Match(battle.LinkCell(0));
            Assert.That(front, Is.GreaterThanOrEqualTo(0));
            Assert.That(battle.Use("move", 0, front), Is.True);
            Assert.That(battle.LinkedSides, Is.EqualTo(1));
            Assert.That(battle.Hero.Shield, Is.Zero);
            Assert.That(battle.AtPagePassage, Is.True);
            Assert.That(battle.SelectAlly(ally.Id), Is.True);
            int back = battle.Describe("move", 1).Match(battle.LinkCell(1));
            Assert.That(back, Is.GreaterThanOrEqualTo(0));
            Assert.That(battle.Use("move", 1, back), Is.True);
            Assert.That(battle.LinkedSides, Is.EqualTo(3));
            Assert.That(battle.Party.Select(a => a.Shield), Is.EqualTo(new[] { 3, 3 }));
            Assert.That(battle.SelectAlly(battle.Hero.Id), Is.True);
            Assert.That(battle.Tear(), Is.False);
            ally.At = battle.LinkCell(1).Offset(0, 1);
            var dice = battle.Dice.ToArray();
            Assert.That(battle.Tear(), Is.True);
            Assert.That(battle.Hero.At, Is.EqualTo(battle.LinkCell(1)));
            Assert.That(battle.Dice, Is.EqualTo(dice));
            Assert.That(battle.Use("guard", 2), Is.True);
            Assert.That(ally.Shield, Is.EqualTo(3));
        }

        [TestCase(7, 3)]
        [TestCase(11, 4)]
        public void BossSummonForecastCanBeBlockedAndEndsWithTheBoss(int page, int round)
        {
            var battle = EnterSecondStage("shooter");
            battle.StartStage(page);
            for (int i = 1; i < round; i++)
            {
                battle.Hero.At = new Cell(0, 0, 6);
                battle.Party[1].At = new Cell(1, 0, 6);
                battle.InjectDice(1, 1, 1, 1, 1);
                Assert.That(battle.EndTurn(), Is.True);
            }
            var planned = battle.PlannedSummons.ToArray();
            Assert.That(planned.Length, Is.EqualTo(2));
            Assert.That(planned.Select(foe => foe.at.side), Is.EquivalentTo(new[] { 0, 1 }));
            battle.Hero.At = planned[0].at;
            battle.InjectDice(1, 1, 1, 1, 1);
            var frames = battle.EnemyTurn().ToArray();
            var spawned = battle.Alive.Single(e => e.Summoned);
            Assert.That(spawned.At, Is.EqualTo(planned[1].at));
            Assert.That(frames.Any(frame => frame.Enemy == spawned), Is.False);
            var boss = battle.Alive.First(e => e.Boss);
            foreach (var other in battle.Alive.Where(e => e.Boss && e != boss).ToArray()) other.Hp = 0;
            boss.Hp = 1;
            battle.Hero.At = boss.At.Offset(0, 1);
            battle.InjectDice(1, 1, 1, 1, 1);
            int hit = battle.Describe("attack", 0).Match(boss.At);
            Assert.That(hit, Is.GreaterThanOrEqualTo(0));
            Assert.That(battle.Use("attack", 0, hit), Is.True);
            Assert.That(battle.Alive, Is.Empty);
        }

        [Test]
        public void OpeningKeepsOppositeTargetsAndRestoresPreviousRosterForSavedRuns()
        {
            var catalog = AuthoredBattle.Catalog();
            var rules = catalog.CreateRules();
            var legacy = catalog.CreateRules(legacyOpening: true);
            Assert.That(legacy.stages.Select(p => p.foes.Length), Is.EqualTo(new[] { 4, 5, 6, 1 }));
            Assert.That(JsonUtility.ToJson(legacy.stages[3]), Is.EqualTo(JsonUtility.ToJson(rules.stages[3])));
            for (uint seed = 1; seed <= 32; seed++)
            {
                var battle = new Battle(rules, seed, varyEncounters: true);
                battle.StartStage();
                Assert.That(battle.Alive.Any(e => e.At.side == 1 && e.At.Distance(battle.Hero.At.Reverse) == 1), Is.True);
                foreach (int page in new[] { 1, 2 })
                {
                    battle.StartStage(page);
                    var eye = battle.Alive.Single(e => e.Type.id == "eye");
                    Assert.That(battle.Alive.Single(e => e.At == eye.At.Reverse).Type.id,
                        Is.EqualTo(page == 1 ? "archer" : "knight"));
                }
            }
        }

        [Test]
        public void ShuffledCampaignPagesVaryBySeedAndKeepAuthoredEncounterConstraints()
        {
            var rules = AuthoredBattle.Rules();
            var pages = rules.stages.Concat(rules.chapters.SelectMany(chapter => chapter.pages)).ToArray();
            for (int i = 0; i < pages.Length; i++)
            {
                var stage = pages[i];
                var first = new Battle(rules, 42, varyEncounters: true);
                var repeat = new Battle(rules, 42, varyEncounters: true);
                var other = new Battle(rules, 73, varyEncounters: true);
                first.StartStage(i);
                repeat.StartStage(i);
                other.StartStage(i);
                Assert.That(first.Enemies.Select(e => e.At), Is.EqualTo(repeat.Enemies.Select(e => e.At)), stage.name);
                Assert.That(first.Map, Is.EquivalentTo(repeat.Map), stage.name);
                Assert.That(first.Enemies.Select(e => (e.At.side, e.Type.id)),
                    Is.EquivalentTo(stage.foes.Select(e => (e.at.side, e.kind))), stage.name);
                Assert.That(stage.foes.Zip(first.Enemies, (foe, enemy) => foe.at.Distance(enemy.At) <= foe.layoutRadius),
                    Is.All.True, stage.name);
                Assert.That(first.Enemies.Select(e => e.At).Distinct().Count(), Is.EqualTo(stage.foes.Length), stage.name);
                Assert.That(first.Enemies.All(e => first.Contains(e.At) && !first.Blocked(e.At)), Is.True, stage.name);
                Assert.That(first.Hero.At, Is.EqualTo(stage.start), stage.name);
                Assert.That(first.Map.Values, Is.EquivalentTo(stage.map.Select(t => t.id)), stage.name);
                if (first.Enemies.Any(e => e.Boss))
                {
                    Assert.That(first.Enemies.Select(e => e.At), Is.EqualTo(stage.foes.Select(e => e.at)), stage.name);
                    Assert.That(first.Map.Select(t => (t.Key, t.Value)), Is.EquivalentTo(stage.map.Select(t => (t.at, t.id))), stage.name);
                }
                else
                    Assert.That(first.Enemies.Select(e => e.At).SequenceEqual(other.Enemies.Select(e => e.At)) &&
                        first.Map.All(t => other.TerrainAt(t.Key) == t.Value), Is.False, stage.name);
            }
        }

        [TestCase(4, "spear", "reverseEye", 0)]
        [TestCase(8, "spear", "eye", 0)]
        [TestCase(5, "inkSpider", "archer", 1)]
        public void RandomizedApproachesKeepThePlannedThreatAndAnOpenLanding(int page, string front, string back, int side)
        {
            var rules = AuthoredBattle.Rules();
            for (uint seed = 1; seed <= 16; seed++)
            {
                var battle = new Battle(rules, seed, varyEncounters: true);
                battle.StartStage(page);
                var frontThreat = battle.Enemies.Single(e => e.At.side == 0 && e.Type.id == front);
                var backThreat = battle.Enemies.Single(e => e.At.side == 1 && e.Type.id == back);
                var frontLink = battle.LinkCell(0);
                var backLink = battle.LinkCell(1);
                Assert.That(battle.Free(frontLink) && battle.Free(backLink), Is.True, $"seed {seed}");
                if (side == 0)
                    Assert.That(battle.EnemyRanges(frontThreat).Now, Does.Contain(frontLink), $"seed {seed}");
                else
                    Assert.That(frontThreat.At.Distance(frontLink), Is.LessThanOrEqualTo(3), $"seed {seed}");
                Assert.That(battle.EnemyRanges(backThreat).Now, Does.Contain(battle.LinkCell(side)), $"seed {seed}");
            }
        }

        [Test]
        public void InkAndPressurePagesKeepEnemiesOnTheirAuthoredEffectTiles()
        {
            var rules = AuthoredBattle.Rules();
            var battle = new Battle(rules, 23, varyEncounters: true);
            battle.StartStage(9);
            foreach (var at in new[] { new Cell(0, 3, 4), new Cell(1, 5, 4) })
            {
                Assert.That(battle.MapMarks, Does.Contain((at, MapMark.Active)));
                Assert.That(battle.FoeAt(at)?.Type.id, Is.EqualTo("erosionPredator"));
            }
            battle.StartStage(10);
            foreach (var at in new[] { new Cell(0, 4, 4), new Cell(1, 4, 4) })
            {
                Assert.That(battle.MapMarks, Does.Contain((at, MapMark.Active)));
                Assert.That(battle.FoeAt(at)?.Type.id, Is.EqualTo("reverseExecutor"));
            }
        }

        [Test]
        public void KeeperOpeningProvidesADiceFreePassageAndAlternatingWeakSide()
        {
            var b = new Battle(AuthoredBattle.Rules(), 42);
            b.StartStage(3);
            b.InjectDice(3, 4, 5);
            var keeper = b.Alive.Single();
            var tiles = b.EnemyRanges(keeper).Now;
            Assert.That(b.KeeperWeakSide, Is.EqualTo(0));
            Assert.That(tiles, Does.Contain(b.Player.At));
            Assert.That(tiles.Contains(b.Player.At.Reverse), Is.False);
            Assert.That(b.AtFoldPassage, Is.True);
            Assert.That(b.Tear(), Is.True);
            Assert.That(b.Dice, Is.EqualTo(new[] { 3, 4, 5 }));
            Assert.That(b.EnemyRanges(keeper).Now, Is.EqualTo(tiles));
            Assert.That(b.EndTurn(), Is.True);
            Assert.That(b.KeeperWeakSide, Is.EqualTo(1));
            Assert.That(b.AtFoldPassage, Is.False);
        }

        [TestCase("stylus", "heavy")]
        [TestCase("shooter", "throw")]
        public void TwinOpeningLetsEitherAllyCrossAndStainOpensThePairedFold(string recruit, string card)
        {
            var b = EnterSecondStage(recruit);
            b.StartStage(7);
            b.InjectDice(2, 3, 4, 5, 6);
            Assert.That(b.Party.All(a => a.At.side == 0), Is.True);
            Assert.That(b.SelectAlly(b.Party[1].Id), Is.True);
            var flank = b.Alive.Single(e => e.At.side == 0).At.Offset(1, 0);
            var move = b.Describe("move", -1, freeMove: true);
            Assert.That(b.Use("move", -1, move.Match(flank), freeMove: true), Is.True);
            Assert.That(b.Tear(), Is.True);
            var hit = b.Describe(card, 0).Options.Single().Hits.Single();
            Assert.That(hit.Enemy.At.side, Is.EqualTo(1));
            Assert.That(hit.FlipBonus, Is.EqualTo(b.FlipAttackBonus));
            var third = ReachBossRound(7, 3);
            third.Hero.At = new Cell(0, 3, 4);
            Assert.That(third.AtFoldPassage, Is.True);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AcrossPageComboUsesActualTargetAndIsSpentOnce(bool enabled)
        {
            var b = new Battle(AuthoredBattle.Rules(), 42, bossCombo: enabled);
            b.StartStage(11);
            var boss = b.Alive.Single(e => e.Type.sharedBoss);
            b.Map.Clear();
            b.Player.At = boss.At.Offset(-1, 0);
            b.InjectDice(3, 3, 3, 3);
            b.Loadout.Add("heavy");
            b.Loadout.Add("poke");
            Assert.That(b.Use("attack", 0), Is.True);
            if (enabled) Assert.That(b.ComboSide, Is.EqualTo(1 - b.Player.At.side));
            else Assert.That(b.ComboSide, Is.Null);
            Assert.That(b.Describe("heavy", 2).Options.Single().Hits.Single().ComboBonus, Is.Zero);
            Assert.That(b.Use("flip", 1), Is.True);
            var hit = b.Describe("heavy", 2).Options.Single().Hits.Single();
            Assert.That(hit.ComboBonus, Is.EqualTo(enabled ? Battle.FlipComboDamage : 0));
            int before = boss.Hp;
            Assert.That(b.Use("heavy", 2), Is.True);
            Assert.That(before - boss.Hp, Is.EqualTo(hit.Lost));
            Assert.That(b.ComboSide, Is.Null);
            Assert.That(b.Describe("poke", 3).Options.Single().Hits.Single().ComboBonus, Is.Zero);
            Assert.That(b.CanOpenCombo, Is.False);
        }

        [Test]
        public void EvadingKeeperGivesOneFreeFlipWithoutAnAugment()
        {
            var b = new Battle(AuthoredBattle.Rules(), 42);
            b.StartStage(3);
            var danger = b.EnemyRanges(b.Alive.Single()).Now;
            b.Player.At = b.BoardCells(0).First(q => !danger.Contains(q) && b.Free(q) && b.Free(q.Reverse));
            b.InjectDice(2, 3, 4);
            Assert.That(b.EndTurn(), Is.True);
            Assert.That(b.EvadeFlip, Is.True);
            b.InjectDice(1, 3, 4);
            Assert.That(b.Use("flip", -1, freeFlip: true), Is.True);
            Assert.That(b.Dice, Is.EqualTo(new[] { 1, 3, 4 }));
            Assert.That(b.CanFreeFlip, Is.False);
        }

        [Test]
        public void PiercingOpensOppositeComboAndUnusedOpportunityExpires()
        {
            var b = new Battle(AuthoredBattle.Rules(), 42);
            b.StartStage(11);
            b.Map.Clear();
            var boss = b.Alive.Single(e => e.Type.sharedBoss);
            b.Player.At = boss.At.Offset(-1, 0);
            b.Loadout.Add("heavy");
            b.InjectDice(2, 4, 5);
            Assert.That(b.Use("attack", 0, pierce: true), Is.True);
            Assert.That(b.ComboSide, Is.EqualTo(b.Player.At.side));
            var hit = b.Describe("heavy", 1).Options.Single().Hits.Single();
            Assert.That(hit.ComboBonus, Is.EqualTo(Battle.ComboDamage));
            Assert.That(b.EndTurn(), Is.True);
            Assert.That(b.ComboSide, Is.Null);
        }

        [Test]
        public void KeeperPassageDodgesCollapseAndBoostsOneLocalAttack()
        {
            var b = new Battle(AuthoredBattle.Rules(), 42);
            b.StartStage(3);
            var boss = b.Alive.Single();
            boss.Hp = 36;
            b.InjectDice(1, 2, 3);
            Assert.That(b.EndTurn(), Is.True);
            b.InjectDice(3, 4, 5);
            var landing = boss.At.Offset(-1, 0);
            int move = b.Describe("move", -1, freeMove: true).Match(landing);
            Assert.That(b.Use("move", -1, move, freeMove: true), Is.True);
            var danger = b.EnemyRanges(boss).Now;
            Assert.That(danger, Does.Contain(landing));
            Assert.That(danger.Contains(landing.Reverse), Is.False);
            Assert.That(b.Tear(), Is.True);
            Assert.That(b.Dice, Is.EqualTo(new[] { 3, 4, 5 }));
            Assert.That(b.Describe("attack", 0, pierce: true).Options.Single().Hits.Single().FlipBonus, Is.Zero);
            var hit = b.Describe("attack", 0).Options.Single().Hits.Single();
            Assert.That((hit.FlipBonus, hit.Weakness), Is.EqualTo((2, 3)));
            Assert.That(b.Use("attack", 0), Is.True);
            Assert.That(b.ReadyFlipAttackBonus, Is.Zero);
        }

        [Test]
        public void TwinLinkAllowsFreeCrossingWithinReachOfBothBosses()
        {
            var b = EnterSecondStage("stylus");
            b.StartStage(7);
            b.InjectDice(2, 2, 2, 2, 2);
            var link = b.LinkCell(0);
            Assert.That(b.EnemyRanges(b.Alive.Single(e => e.At.side == 0)).Now, Does.Contain(link));
            Assert.That(b.EnemyRanges(b.Alive.Single(e => e.At.side == 1)).Now.Contains(link.Reverse), Is.False);
            int move = b.Describe("move", -1, freeMove: true).Match(link);
            Assert.That(b.Use("move", -1, move, freeMove: true), Is.True);
            Assert.That(b.Describe("attack", 0).Options.Single().Hits.Single().Enemy.Twin, Is.True);
            Assert.That(b.Tear(), Is.True);
            Assert.That(b.LinkedSides, Is.EqualTo(3));
            Assert.That(b.Party.All(a => a.Shield >= b.Stage.pageLink.shield), Is.True);
            var hit = b.Describe("attack", 0).Options.Single().Hits.Single();
            Assert.That((hit.Enemy.At.side, hit.FlipBonus), Is.EqualTo((1, 2)));
        }

        [Serializable] private class Run { public uint seed; public int hp; public Command[] actions; }
        [Serializable] private class Command { public string id, value; public int die, option; public bool pierce, free; }

        [Test]
        public void HistoricalStarterReplayClearsEveryPageAndTheBossWithRotatingConditions()
        {
            var fixture = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Yeobaek/Tests/EditMode/TacticalStarterReplay.json");
            var run = JsonUtility.FromJson<Run>(fixture.text);
            var rules = AuthoredBattle.Catalog().CreateRules(legacyOpening: true);
            // Keep the encounter and attack data used when this exact replay was recorded.
            rules.chapters = Array.Empty<CampaignStage>();
            rules.stages[1].foes.Single(e => e.kind == "eye").kind = "ghost";
            rules.stages[2].foes.Single(e => e.at == new Cell(0, 0, 2)).kind = "spear";
            rules.stages[2].foes.Single(e => e.at == new Cell(1, 5, 5)).kind = "ghost";
            rules.stages[2].foes.Single(e => e.at == new Cell(0, 5, 2)).kind = "archer";
            rules.bossPhaseTwoPercent = 50;
            // 과거 패턴 복원이 다음 테스트에서 사용하는 카탈로그까지 바꾸지 않도록 복사한다.
            rules.bossPatterns = rules.bossPatterns.Select(pattern =>
                JsonUtility.FromJson<BossPattern>(JsonUtility.ToJson(pattern))).ToArray();
            foreach (var pattern in rules.bossPatterns)
            {
                pattern.frontShape = "";
                pattern.opensFoldPassages = false;
                if (pattern.id == "press") pattern.radius = 1;
            }
            foreach (var page in rules.stages) page.flipAttackBonus = 0;
            rules.bossPatterns.Single(pattern => pattern.id == "collapse").backShape = "";
            foreach (var tile in rules.stages[3].map)
            {
                if (tile.id == "tear") tile.at = new Cell(tile.at.side, 2, 2);
                else if (tile.at == new Cell(1, 1, 3)) tile.at = new Cell(1, 2, 3);
            }
            rules.bossPhaseTwo = new[] { "collapse", "crossLines", "row", "press", "column" };
            var attack = rules.Card("attack");
            attack.damageBoost = attack.pierceDamageBoost = DamageBoost.DieFace;
            rules.Card("heavy").damageBoost = DamageBoost.DieFace;
            rules.Card("heavy").shield = 0; // 이 기록을 만들 당시 강타에는 보호막이 없었다.
            // 녹화 당시 마지막 보상은 전투 승리 시 체력 5를 회복했다.
            rules.augments = rules.augments.Select(a => a.id == "recovery"
                ? JsonUtility.FromJson<Augment>(JsonUtility.ToJson(a)) : a).ToArray();
            rules.Augment("recovery").value = 5;
            var battle = new Battle(rules, run.seed, tacticalPlay: false);
            battle.StartStage();
            var savedCommands = new List<CampaignCommand>();
            battle.CommandCommitted += savedCommands.Add;
            var visited = new List<int> { battle.StageIndex };
            foreach (var command in run.actions)
            {
                bool succeeded = command.id switch
                {
                    "draft" => battle.ConfirmDice(command.value.Split(',').Select(int.Parse)),
                    "next" => battle.NextStage(),
                    "turn" => battle.EndTurn(),
                    "reward" => battle.ChooseReward(command.value),
                    "adjust" => battle.AdjustDie(command.die, command.option),
                    "chooseRoll" => battle.ChooseReroll(command.option),
                    _ => battle.Use(command.id, command.die, command.option, command.pierce, command.free)
                };
                Assert.That(succeeded, Is.True, $"PAGE {battle.StageIndex + 1}, turn {battle.Turn}: {command.id}");
                if (command.id == "next") visited.Add(battle.StageIndex);
            }
            Assert.That(visited, Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(battle.Phase, Is.EqualTo(Phase.Won));
            Assert.That(battle.Player.Hp, Is.EqualTo(run.hp));
            // 저장 명령만으로 페이지 전환, 보상, 주사위 난수열을 포함한 원정 전체를 재현한다.
            var restored = new Battle(rules, run.seed, tacticalPlay: false);
            restored.StartStage();
            foreach (var command in savedCommands)
                Assert.That(command.Apply(restored), Is.True, command.kind.ToString());
            Assert.That(restored.Phase, Is.EqualTo(Phase.Won));
            Assert.That(restored.Player.Hp, Is.EqualTo(run.hp));
            Assert.That(restored.Logs, Is.EqualTo(battle.Logs));
            Assert.That(restored.Collection, Is.EqualTo(battle.Collection));
            Assert.That(restored.Augments, Is.EqualTo(battle.Augments));
        }

        private static Battle EnterSecondStage(string recruit)
        {
            var battle = new Battle(AuthoredBattle.Rules(), 42, () => 2);
            battle.StartStage(3);
            Assert.That(battle.Width, Is.EqualTo(7));
            var boss = battle.Alive.Single();
            battle.Hero.At = boss.At.Offset(0, 1);
            boss.Hp = 1;
            battle.InjectDice(2, 3, 4);
            Assert.That(battle.Use("attack", 0), Is.True);
            Assert.That(battle.Phase, Is.EqualTo(Phase.Recruit));
            Assert.That(battle.Recruits.Select(r => r.id), Is.EquivalentTo(new[] { "stylus", "shooter" }));
            int hp = battle.Hero.Hp;
            Assert.That(battle.Recruit(recruit), Is.True);
            Assert.That(battle.Hero.Hp, Is.EqualTo(hp));
            return battle;
        }

        private static Battle SeparatedArchers(int count)
        {
            var battle = EnterSecondStage("stylus");
            battle.Map.Clear();
            battle.Enemies.Clear();
            for (int i = 0; i < count; i++)
                battle.Enemies.Add(battle.Spawn("archer", new Cell(1, 2 + i, 3), i));
            return battle;
        }

        private static void PassRound(Battle battle)
        {
            battle.InjectDice(2, 2, 2, 2, 2);
            Assert.That(battle.EndTurn(), Is.True);
        }

        [Test]
        public void OnlyOneStrandedEnemyCrossesAfterTwoQuietRoundsAndCannotAttackOnArrival()
        {
            var b = SeparatedArchers(2);
            PassRound(b); // Enemy HP changed when the encounter was reduced to its last pair.
            PassRound(b);
            Assert.That(b.Pursuer, Is.Null);
            PassRound(b);
            var enemy = b.Pursuer;
            Assert.That(enemy, Is.Not.Null);
            var landing = enemy.At.Reverse;
            Assert.That(b.EnemyRanges(enemy).Cross, Is.EqualTo(new[] { landing }));
            Assert.That(b.EnemyRanges(enemy).After, Is.Empty);
            Assert.That(b.PreviewEnemyAction(enemy).Value.ChangesSide, Is.True);
            Assert.That(b.PreviewEnemyAction(enemy).Value.Attacks, Is.False);
            PassRound(b);
            Assert.That(enemy.At, Is.EqualTo(landing));
            Assert.That(b.Alive.Count(e => e.At.side == 0), Is.EqualTo(1));
            Assert.That(b.Stats.Taken, Is.Zero);
            Assert.That(b.Pursuer, Is.Null);
        }

        [Test]
        public void PursuitWalksToAnOpenCrossingWhenAnAllyBlocksTheMirrorCell()
        {
            var b = SeparatedArchers(1);
            var enemy = b.Alive.Single();
            b.Hero.At = enemy.At.Reverse;
            for (int i = 0; i < 3; i++) PassRound(b);
            Assert.That(b.Pursuer, Is.SameAs(enemy));
            Assert.That(b.EnemyRanges(enemy).Cross, Is.Empty);
            var origin = enemy.At;
            PassRound(b);
            Assert.That(enemy.At.side, Is.EqualTo(origin.side));
            Assert.That(enemy.At.Distance(origin), Is.EqualTo(1));
            var landing = enemy.At.Reverse;
            Assert.That(b.Free(landing), Is.True);
            PassRound(b);
            Assert.That(enemy.At, Is.EqualTo(landing));
            Assert.That(b.Hero.At, Is.EqualTo(origin.Reverse));
        }

        [Test]
        public void PursuitStopsWhenAnAllyCrossesAndResetsOnTheNextPage()
        {
            var b = SeparatedArchers(1);
            for (int i = 0; i < 3; i++) PassRound(b);
            Assert.That(b.Pursuer, Is.Not.Null);
            b.InjectDice(2, 2, 2, 2, 2);
            Assert.That(b.Use("flip", 0), Is.True);
            Assert.That(b.Pursuer, Is.Null);
            Assert.That(b.EnemyRanges(b.Alive.Single()).Cross, Is.Empty);
            b.StartStage(7);
            Assert.That(b.Pursuer, Is.Null);
        }

        [TestCase("stylus", 24, "heavy")]
        [TestCase("shooter", 18, "throw")]
        public void RecruitsEnterSevenBySevenWithIndependentCardsAndSharedDice(string recruit, int hp, string card)
        {
            var battle = EnterSecondStage(recruit);
            var ally = battle.Party[1];
            Assert.That((battle.ChapterNumber, battle.PageNumber, battle.Width, battle.Height), Is.EqualTo((2, 1, 7, 7)));
            Assert.That((battle.RolledDice.Count, battle.DiceToKeep), Is.EqualTo((7, 5)));
            Assert.That(battle.BoardCells(1).Count(), Is.EqualTo(49));
            Assert.That((ally.Hp, ally.Max), Is.EqualTo((hp, hp)));
            Assert.That(ally.Loadout, Does.Contain(card));
            Assert.That(battle.ConfirmDice(new[] { 0, 1, 2, 3, 4 }), Is.True);
            Assert.That(battle.AdjustDie(4, 1), Is.True);
            Assert.That(battle.Use("move", -1, freeMove: true), Is.True);
            Assert.That(battle.SelectAlly(ally.Id), Is.True);
            Assert.That(battle.UsedUp("move"), Is.False);
            Assert.That(battle.AdjustDie(4, 1), Is.False);
            Assert.That(battle.CanFreeMove, Is.True);
            Assert.That(battle.Use("move", 0), Is.True);
            Assert.That(battle.Use("move", -1, freeMove: true), Is.False);
            Assert.That(battle.Use("flip", 0), Is.False);
            Assert.That(battle.SelectAlly(battle.Hero.Id), Is.True);
            Assert.That(battle.Dice[0], Is.Zero);
            Assert.That(battle.UsedUp("move"), Is.True);
        }

        [Test]
        public void EachAllyCanUseOneFreeBasicMoveAndKeepsTheSharedDice()
        {
            var battle = EnterSecondStage("stylus");
            var ally = battle.Party[1];
            battle.InjectDice(2, 3, 4, 5, 6);
            Assert.That(battle.Use("move", -1, freeMove: true), Is.True);
            Assert.That(battle.Use("move", 0), Is.False);

            Assert.That(battle.SelectAlly(ally.Id), Is.True);
            Assert.That(battle.Use("move", -1, freeMove: true), Is.True);
            Assert.That(battle.Use("move", -1, freeMove: true), Is.False);
            Assert.That(battle.Dice, Is.EqualTo(new[] { 2, 3, 4, 5, 6 }));
            Assert.That(battle.SelectAlly(battle.Hero.Id), Is.True);
            Assert.That(battle.CanFreeMove, Is.False);
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(battle.CanFreeMove, Is.True);
            Assert.That(battle.SelectAlly(ally.Id), Is.True);
            Assert.That(battle.CanFreeMove, Is.True);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SpiderHitsBothFacesAndDownedAllyReturnsForNextPage(bool downHero)
        {
            var battle = EnterSecondStage("stylus");
            battle.StartStage(5);
            var spider = battle.Alive.First(e => e.Type.id == "inkSpider");
            foreach (var enemy in battle.Alive.Where(e => e != spider).ToArray()) enemy.Hp = 0;
            battle.Map.Clear();
            spider.At = new Cell(0, 4, 4);
            battle.Hero.At = new Cell(0, 4, 5);
            var ally = battle.Party[1];
            ally.At = new Cell(1, 5, 4);
            var fallen = downHero ? battle.Hero : ally;
            var survivor = downHero ? ally : battle.Hero;
            Assert.That(battle.SelectAlly(fallen.Id), Is.True);
            fallen.Hp = 1;
            var danger = battle.EnemyRanges(spider);
            Assert.That(danger.Now.Contains(ally.At), Is.True);
            Assert.That(danger.Now.Contains(spider.At.Reverse), Is.False);
            int hp = survivor.Hp;
            battle.InjectDice(2, 2, 2, 2, 2);
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(battle.Phase, Is.EqualTo(Phase.Battle));
            Assert.That(battle.Player, Is.SameAs(survivor));
            Assert.That(survivor.Hp, Is.EqualTo(hp - 3));
            Assert.That(fallen.Hp, Is.Zero);
            Assert.That(battle.AllyAt(fallen.At), Is.Null);
            Assert.That(battle.SelectAlly(fallen.Id), Is.False);
            Assert.That((battle.RolledDice.Count, battle.DiceToKeep), Is.EqualTo((5, 3)));
            battle.StartStage(6);
            Assert.That(fallen.Hp, Is.EqualTo(fallen.Max / 2));
            Assert.That((battle.RolledDice.Count, battle.DiceToKeep), Is.EqualTo((7, 5)));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void StainsOnlyEndRunWhenLastAllyFalls(bool sameRound)
        {
            var battle = EnterSecondStage("shooter");
            battle.Map.Clear();
            battle.Enemies.Clear();
            battle.Enemies.Add(battle.Spawn("slime", new Cell(0, 6, 6), 0));
            var ally = battle.Party[1];
            ally.At = new Cell(1, 0, 0);
            battle.Hero.At = new Cell(0, 0, 0);
            battle.Hero.Hp = ally.Hp = 1;
            battle.Map[battle.Hero.At] = "stain";
            if (sameRound) battle.Map[ally.At] = "stain";
            battle.InjectDice(1, 2, 3, 4, 5);
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(battle.Hero.Hp, Is.Zero);
            if (!sameRound)
            {
                Assert.That(battle.Phase, Is.EqualTo(Phase.Battle));
                Assert.That(battle.Player, Is.SameAs(ally));
                Assert.That(battle.ConfirmDice(new[] { 0, 1, 2 }), Is.True);
                Assert.That(battle.Use("move", -1, freeMove: true), Is.True);
                battle.Map[ally.At] = "stain";
                Assert.That(battle.EndTurn(), Is.True);
            }
            Assert.That(battle.LivingAllies, Is.Empty);
            Assert.That(battle.Phase, Is.EqualTo(Phase.Lost));
        }

        [Test]
        public void FlipsAreIndependentAndPartyAugmentsApplyAtTheirOwnScope()
        {
            var battle = EnterSecondStage("shooter");
            battle.SetAugment("thick", true);
            battle.SetAugment("chance", true);
            battle.SetAugment("safe", true);
            battle.SetAugment("lightPage", true);
            battle.StartStage(4);
            var ally = battle.Party[1];
            Assert.That(battle.Party.Select(a => a.Max), Is.EqualTo(new[] { 36, 24 }));
            Assert.That(battle.Party.Select(a => a.Shield), Is.EqualTo(new[] { 1, 1 }));
            Assert.That((battle.RolledDice.Count, battle.DiceToKeep), Is.EqualTo((8, 6)));
            battle.Map.Clear();
            battle.Enemies.Clear();
            battle.Enemies.Add(battle.Spawn("slime", new Cell(0, 6, 6), 0));
            battle.InjectDice(2, 2, 2, 2, 2);
            ally.At = battle.Hero.At.Reverse;
            Assert.That(battle.Describe("flip", 1).Options, Is.Empty);
            ally.At = new Cell(0, 5, 6);
            Assert.That(battle.Use("flip", -1, freeFlip: true), Is.True);
            Assert.That(battle.SelectAlly(ally.Id), Is.True);
            Assert.That(battle.Use("flip", -1, freeFlip: true), Is.False);
            Assert.That(battle.Use("flip", 1), Is.True);
            Assert.That(battle.Player.At.side, Is.EqualTo(1));
            Assert.That(battle.Use("flip", 2), Is.False);
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(battle.CanFlip(ally), Is.False);
            Assert.That(battle.CanFlip(battle.Hero), Is.False);
        }

        [Test]
        public void CardRewardGoesToSelectedAllyAndUsesTheirLoadout()
        {
            var battle = EnterSecondStage("stylus");
            var ally = battle.Party[1];
            var enemy = battle.Alive.First();
            foreach (var other in battle.Alive.Where(e => e != enemy).ToArray()) other.Hp = 0;
            battle.Map.Clear();
            enemy.At = battle.Hero.At.Offset(0, 1);
            enemy.Hp = 1;
            battle.InjectDice(2, 2, 2, 2, 2);
            Assert.That(battle.Use("attack", 0), Is.True);
            Assert.That(battle.Phase, Is.EqualTo(Phase.Reward));
            Assert.That(battle.SelectAlly(ally.Id), Is.True);
            Assert.That(battle.Choices.Count(id => !ally.Collection.Contains(id) && !battle.Hero.Collection.Contains(id)),
                Is.GreaterThanOrEqualTo(2));
            string reward = battle.Choices.First(id => !ally.Collection.Contains(id) && !battle.Hero.Collection.Contains(id));
            Assert.That(battle.ChooseReward(reward), Is.True);
            Assert.That(ally.Loadout, Does.Contain(reward));
            Assert.That(battle.Hero.Collection.Contains(reward), Is.False);
            Assert.That(battle.Phase, Is.EqualTo(Phase.Loadout));
            Assert.That(battle.ToggleCard(reward), Is.True);
            Assert.That(ally.Collection, Does.Contain(reward));
            Assert.That(ally.Loadout.Contains(reward), Is.False);
        }

        [Test]
        public void InspectorBoardDimensionsCanExtendPastNine()
        {
            var battle = EnterSecondStage("stylus");
            battle.Stage.width = battle.Stage.height = 11;
            battle.StartStage(4);
            Assert.That(battle.BoardCells(0).Count(), Is.EqualTo(121));
            Assert.That(battle.Contains(new Cell(1, 10, 10)), Is.True);
            Assert.That(battle.Contains(new Cell(1, 11, 10)), Is.False);
        }

        [Test]
        public void ReverseEyeMovesThenHitsAcrossAnObstacle()
        {
            var battle = EnterSecondStage("shooter");
            var eye = battle.Alive.Single(e => e.Type.id == "reverseEye");
            foreach (var enemy in battle.Alive.Where(e => e != eye).ToArray()) enemy.Hp = 0;
            battle.Map.Clear();
            eye.At = new Cell(0, 2, 2);
            battle.Hero.At = new Cell(1, 2, 6);
            battle.Party[1].At = new Cell(1, 6, 6);
            battle.Map[new Cell(1, 2, 5)] = "wall";
            var danger = battle.EnemyRanges(eye);
            Assert.That(danger.Now.Contains(battle.Hero.At), Is.False);
            Assert.That(danger.After.Contains(battle.Hero.At), Is.True);
            battle.InjectDice(2, 2, 2, 2, 2);
            var frames = battle.EnemyTurn().ToArray();
            Assert.That(frames.Any(f => f.Kind == "move" && f.Enemy == eye), Is.True);
            Assert.That(battle.Hero.Hp, Is.EqualTo(battle.Hero.Max - 3));
        }

        [Test]
        public void PressureMageLinesAreBlockedIndependentlyOnEachFace()
        {
            var battle = EnterSecondStage("stylus");
            battle.StartStage(6);
            var mage = battle.Alive.First(e => e.Type.id == "pressureMage");
            foreach (var enemy in battle.Alive.Where(e => e != mage).ToArray()) enemy.Hp = 0;
            battle.Map.Clear();
            mage.At = new Cell(0, 3, 3);
            battle.Hero.At = new Cell(0, 5, 3);
            battle.Party[1].At = new Cell(1, 5, 3);
            battle.Map[new Cell(0, 4, 3)] = "wall";
            var danger = battle.EnemyRanges(mage);
            Assert.That(danger.Now.Contains(battle.Hero.At), Is.False);
            Assert.That(danger.Now.Contains(battle.Party[1].At), Is.True);
            battle.InjectDice(2, 2, 2, 2, 2);
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(battle.Hero.Hp, Is.EqualTo(battle.Hero.Max));
            Assert.That(battle.Party[1].Hp, Is.EqualTo(battle.Party[1].Max - 4));
        }

        [Test]
        public void PaperHunterSpendsItsTurnWhenCrossing()
        {
            var battle = EnterSecondStage("stylus");
            battle.StartStage(5);
            var hunter = battle.Alive.Single(e => e.Type.id == "paperHunter");
            foreach (var enemy in battle.Alive.Where(e => e != hunter).ToArray()) enemy.Hp = 0;
            battle.Map.Clear();
            hunter.At = new Cell(0, 4, 4);
            battle.Hero.At = new Cell(1, 4, 5);
            battle.Party[1].At = new Cell(1, 5, 4);
            battle.InjectDice(2, 2, 2, 2, 2);
            var danger = battle.EnemyRanges(hunter);
            Assert.That(danger.Cross, Is.EqualTo(new[] { hunter.At.Reverse }));
            Assert.That(danger.After, Is.Empty);
            var frames = battle.EnemyTurn().ToArray();
            Assert.That(frames.Count(f => f.Enemy == hunter), Is.EqualTo(1));
            Assert.That(frames.Any(f => f.Enemy == hunter && f.Kind == "flip"), Is.True);
            Assert.That(battle.Party.All(a => a.Hp == a.Max), Is.True);
        }

        [TestCase("stylus")]
        [TestCase("shooter")]
        public void TwinHealthIsIndependentAndTwoSidedDamageCancelsResonance(string recruit)
        {
            var battle = EnterSecondStage(recruit);
            battle.StartStage(7);
            var twins = battle.Alive.OrderBy(e => e.At.side).ToArray();
            Assert.That(twins.Select(e => e.Hp), Is.EqualTo(new[] { 65, 65 }));
            Assert.That(battle.EnemyRanges(twins[0]).Now, Is.EquivalentTo(battle.BoardCells(0).Where(c => Math.Abs(c.y - 3) <= 1)));
            Assert.That(battle.EnemyRanges(twins[1]).Now, Is.EquivalentTo(battle.BoardCells(1).Where(c => Math.Abs(c.x - 2) <= 1)));
            battle.Map.Clear();
            var hero = battle.Hero;
            hero.Loadout.Add("ink");
            hero.At = twins[0].At.Offset(0, 1);
            battle.InjectDice(2, 2, 2, 2, 2);
            Assert.That(battle.Use("attack", 0), Is.True);
            Assert.That(twins[1].Hp, Is.EqualTo(65));
            hero.At = new Cell(0, 0, 0);
            battle.Party[1].At = new Cell(1, 6, 6);
            battle.InjectDice(2, 2, 2, 2, 2);
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(battle.Turn, Is.EqualTo(2));
            Assert.That(battle.BossWarning(twins[0]), Is.EqualTo("공명 공격"));
            hero.At = twins[0].At.Offset(0, 1);
            battle.InjectDice(2, 2, 2, 2, 2);
            Assert.That(battle.Use("ink", 0), Is.True);
            Assert.That(battle.ResonanceCancelled, Is.True);
            Assert.That(battle.EnemyRanges(twins[0]).Now, Is.Empty);
            Assert.That(battle.EnemyRanges(twins[1]).Now, Is.Empty);
            Assert.That(battle.EndTurn(), Is.True);
            foreach (var twin in twins) twin.Hp = 1;
            battle.InjectDice(2, 2, 2, 2, 2);
            Assert.That(battle.Use("ink", 0), Is.True);
            Assert.That(battle.Phase, Is.EqualTo(Phase.Loadout));
            hero.Loadout.Remove("ink");
            var ally = battle.Party[1];
            var before = battle.Party.Select(a => (a.Hp, cards: string.Join(",", a.Loadout), owned: string.Join(",", a.Collection))).ToArray();
            var augments = battle.Augments.ToArray();
            Assert.That(battle.NextStage(), Is.True);
            Assert.That((battle.ChapterNumber, battle.PageNumber, battle.Width, battle.Height), Is.EqualTo((3, 1, 9, 9)));
            Assert.That((battle.RolledDice.Count, battle.DiceToKeep), Is.EqualTo((7, 5)));
            Assert.That(battle.Party[1], Is.SameAs(ally));
            Assert.That(battle.Party.Select(a => (a.Hp, string.Join(",", a.Loadout), string.Join(",", a.Collection))), Is.EqualTo(before));
            Assert.That(battle.Augments, Is.EqualTo(augments));
        }

        [Test]
        public void DestroyerTelegraphsBothSidesAndItsStormExposureIsSharedAndConsumedOnce()
        {
            var battle = EnterSecondStage("shooter");
            battle.StartStage(11);
            var boss = battle.Alive.Single();
            Assert.That(boss.Max, Is.EqualTo(150));
            Assert.That(battle.FoeAt(boss.At.Reverse), Is.SameAs(boss));
            var cut = battle.EnemyRanges(boss).Now.ToArray();
            Assert.That(cut.Length, Is.EqualTo(54));
            Assert.That(battle.SharedBossPattern(boss).damage, Is.EqualTo(6));
            battle.Hero.At = new Cell(0, 0, 8);
            battle.Party[1].At = new Cell(1, 8, 8);
            Assert.That(battle.EnemyRanges(boss).Now, Is.EqualTo(cut));
            battle.InjectDice(1, 1, 1, 1, 1);
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(battle.SharedBossPattern(boss).damage, Is.EqualTo(5));
            Assert.That(battle.EnemyRanges(boss).Now, Does.Contain(battle.Hero.At));
            Assert.That(battle.EnemyRanges(boss).Now.Any(q => q.side == 1), Is.True);
            battle.Hero.At = new Cell(0, 2, 8);
            battle.Party[1].At = new Cell(1, 6, 8);
            battle.InjectDice(1, 1, 1, 1, 1);
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(battle.SharedBossPattern(boss).damage, Is.EqualTo(4));
            var burst = battle.EnemyRanges(boss).Now;
            Assert.That(burst, Does.Contain(boss.At.Offset(0, 2)));
            Assert.That(burst.Contains(boss.At.Offset(0, 3)), Is.False);
            Assert.That(burst, Does.Contain(boss.At.Reverse.Offset(2, 2)));
            Assert.That(burst.Contains(boss.At.Reverse.Offset(3, 3)), Is.False);
            Assert.That(battle.PlannedSummons, Is.Empty);
            battle.InjectDice(1, 1, 1, 1, 1);
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(boss.Hp, Is.EqualTo(147));
            Assert.That(battle.PlannedSummons.Count(), Is.EqualTo(2));
            Assert.That(battle.CollapseBonus(boss), Is.EqualTo(2));

            battle.Hero.At = boss.At.Offset(0, 1);
            battle.Hero.Loadout.Add("ink");
            battle.InjectDice(1, 1, 1, 1, 1);
            var option = battle.Describe("ink", 0).Options.Single();
            var hit = option.Hits.Single();
            Assert.That(hit.Weakness, Is.EqualTo(2));
            Assert.That(battle.Use("ink", 0), Is.True);
            Assert.That(boss.Hp, Is.EqualTo(147 - hit.Total));
            Assert.That(battle.CollapseBonus(boss), Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PredatorPushesTowardInkAndStopsAtABlockedTile(bool blocked)
        {
            var battle = EnterSecondStage("shooter");
            battle.StartStage(9);
            var predator = battle.Alive.First(e => e.Type.id == "erosionPredator");
            battle.Enemies.RemoveAll(e => e != predator);
            battle.Map.Clear();
            battle.Hero.At = new Cell(0, 3, 5);
            battle.Party[1].At = new Cell(1, 8, 8);
            predator.At = battle.Hero.At.Offset(0, 1);
            predator.Type.movement = 0;
            var destination = battle.Hero.At.Offset(0, -1);
            if (blocked) battle.Map[destination] = "wall";
            Cell before = battle.Hero.At;
            int hp = battle.Hero.Hp;
            battle.InjectDice(1, 1, 1, 1, 1);
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(battle.Hero.At, Is.EqualTo(blocked ? before : destination));
            Assert.That(battle.Hero.Hp, Is.EqualTo(hp - (blocked ? 3 : 5)));
        }
    }
}
