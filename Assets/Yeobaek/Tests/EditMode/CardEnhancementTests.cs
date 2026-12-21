using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Yeobaek.Tests
{
    // 각 카드와 눈금 조합에 대해 강화 결과와 실제 실행을 비교한다.
    public sealed class CardEnhancementTests
    {
        // ID, boosting faces, base value, boosted value (null for roll-based damage).
        private static readonly (string id, string faces, int basic, int? boosted)[] cards =
        {
            ("move", "456", 3, 5), ("step", "12", 3, 4), ("rush", "246", 4, 6),
            ("leap", "3456", 2, 3), ("dodge", "135", 2, 4), ("pursue", "456", 4, 6),
            ("attack", "12", 3, null), ("heavy", "56", 4, null), ("poke", "135", 2, null),
            ("throw", "246", 2, null), ("slash", "246", 2, null), ("spin", "456", 2, null),
            ("push", "246", 1, 2), ("finish", "3456", 3, null), ("guard", "246", 3, 6),
            ("quickGuard", "12", 2, 4), ("wall", "56", 4, 6), ("counter", "246", 3, 6),
            ("heal", "3456", 2, 4), ("flip", "12", 0, 3), ("escape", "135", 2, 4),
            ("sideLeap", "246", 0, 3), ("pierce", "56", 2, null), ("ink", "56", 2, null),
            ("swap", "6", 0, null), ("shadow", "135", 2, null), ("reroll", "12", 1, 2),
            ("raise", "12", 3, 4), ("invert", "246", 0, 1), ("erase", "3456", 2, 3)
        };

        public static IEnumerable<TestCaseData> CardFaces()
        {
            foreach (var card in cards)
                for (int die = 1; die <= 6; die++)
                {
                    bool boosted = card.faces.Contains(die.ToString());
                    int bonus = die <= 2 ? 1 : die <= 4 ? 2 : 3;
                    int expected = boosted ? card.boosted ?? (card.basic + bonus) : card.basic;
                    yield return new TestCaseData(card.id, die, boosted, expected)
                        .SetName($"Card_{card.id}_with_{die}");
                }
        }

        private static Battle Setup(string id, int value, Func<int> roll = null)
        {
            var battle = new Battle(AuthoredBattle.Rules(), 42, roll);
            battle.StartStage();
            battle.Map.Clear();
            battle.Player.At = new Cell(0, 2, 3);
            battle.Player.Hp = 20;
            battle.Enemies.Clear();
            var enemyAt = id is "pierce" or "swap" ? battle.Player.At.Reverse : battle.Player.At.Offset(1, 0);
            var enemy = battle.Spawn("slime", enemyAt, 0);
            enemy.Hp = enemy.Max = 25;
            battle.Enemies.Add(enemy);
            battle.Enemies.Add(battle.Spawn("ghost", new Cell(1, 6, 6), 1));
            battle.InjectDice(value, 2, 4);
            if (!battle.Loadout.Contains(id)) battle.Loadout.Add(id);
            if (id == "erase") battle.Map[battle.Player.At.Offset(0, -1)] = "erasable";
            return battle;
        }

        [TestCase("heavy")]
        [TestCase("poke")]
        [TestCase("finish")]
        [TestCase("spin")]
        public void CloseAttacksGrantOneShieldPaymentEvenWithMultipleTargets(string id)
        {
            var battle = Setup(id, 6);
            if (id == "spin")
                battle.Enemies[1].At = battle.Player.At.Offset(-1, 0);
            battle.SetAugment("film", true);
            var preview = battle.Describe(id, 0);
            Assert.That(preview.Options.Single().Hits.Count, Is.EqualTo(id == "spin" ? 2 : 1));
            Assert.That(preview.Shield, Is.EqualTo(2));
            Assert.That(battle.Use(id, 0), Is.True);
            Assert.That(battle.Player.Shield, Is.EqualTo(2));
        }

        [TestCaseSource(nameof(CardFaces))]
        public void EveryCardExecutesWithEveryFace(string id, int die, bool boosted, int expected)
        {
            var battle = Setup(id, die);
            var preview = battle.Describe(id, 0);
            Assert.That(preview.Reason, Is.Empty);
            Assert.That(preview.Boosted, Is.EqualTo(boosted));
            var target = preview.Options[0];
            int effect = id switch
            {
                "dodge" or "guard" or "quickGuard" or "wall" or "flip" or "sideLeap" or "escape" => preview.Shield,
                "move" or "step" or "rush" or "leap" or "pursue" => preview.MaxDistance,
                "counter" => preview.Counter, "heal" => preview.Heal, "push" => preview.Push,
                "reroll" => preview.Rolls, "raise" => target.Value, "invert" => preview.ExtraTargets,
                "erase" => preview.RangeLimit,
                _ => target.Hits?.Single().Total ?? 0
            };
            Assert.That(effect, Is.EqualTo(expected));
            var enemy = battle.Enemies[0];
            int hp = enemy.Hp, shield = battle.Player.Shield, playerHp = battle.Player.Hp;
            Assert.That(battle.Use(id, 0), Is.True);
            Assert.That(hp - enemy.Hp, Is.EqualTo(target.Hits?.FirstOrDefault(h => h.Enemy == enemy)?.Lost ?? 0));
            Assert.That(battle.Player.Shield - shield, Is.EqualTo(preview.Shield));
            Assert.That(battle.Player.Hp - playerHp, Is.EqualTo(preview.Heal));
            if (battle.ChoosingReroll) Assert.That(battle.ChooseReroll(0), Is.True);
            Assert.That(battle.Use(id, 1), Is.False);
            Assert.That(battle.Stats.Dice, Is.EqualTo(1));
        }

        [Test]
        public void RerollConsumesOneActionAndWaitsForExplicitChoice()
        {
            var rolls = new Queue<int>(new[] { 1, 1, 1, 1, 1, 3, 6 });
            var battle = Setup("reroll", 2, rolls.Dequeue);
            Assert.That(battle.Use("reroll", 0), Is.True);
            Assert.That(battle.RerollOptions, Is.EqualTo(new[] { 3, 6 }));
            Assert.That(battle.Dice[0], Is.Zero);
            Assert.That(battle.EndTurn(), Is.False);
            Assert.That(battle.AdjustDie(1, 1), Is.False);
            Assert.That(battle.Use("guard", 1), Is.False);
            Assert.That(battle.ChooseReroll(1), Is.True);
            Assert.That(battle.Dice, Is.EqualTo(new[] { 6, 2, 4 }));
            Assert.That(battle.ChooseReroll(0), Is.False);
            Assert.That(battle.Use("reroll", 1), Is.False);
        }

        [Test]
        public void InvertCanChooseAnotherTargetAndCorrectionWithNoEffectIsRejected()
        {
            var battle = Setup("invert", 2);
            Assert.That(battle.Use("invert", 0, extraDice: new[] { 1 }), Is.False);
            Assert.That(battle.Dice, Is.EqualTo(new[] { 2, 2, 4 }));
            Assert.That(battle.Use("invert", 0, extraDice: new[] { 2 }), Is.True);
            Assert.That(battle.Dice, Is.EqualTo(new[] { 0, 5, 3 }));
            var only = Setup("invert", 2);
            only.InjectDice(2, 0, 4);
            Assert.That(only.Use("invert", 0), Is.True);
            Assert.That(only.Dice, Is.EqualTo(new[] { 0, 0, 3 }));
            var correction = Setup("raise", 1);
            correction.InjectDice(1, 6, 0);
            Assert.That(correction.Use("raise", 0), Is.False);
            Assert.That(correction.Dice, Is.EqualTo(new[] { 1, 6, 0 }));
            Assert.That(correction.Stats.Dice, Is.Zero);
        }

        [Test]
        public void FreeFlipNeverBoostsAndPaidFlipCanBoostDespiteAugment()
        {
            var free = Setup("flip", 2);
            free.SetAugment("lightPage", true);
            var action = free.Describe("flip", 0, freeFlip: true);
            Assert.That(action.Boosted, Is.False);
            Assert.That(action.Shield, Is.Zero);
            Assert.That(free.Use("flip", 0, freeFlip: true), Is.True);
            Assert.That(free.Dice[0], Is.EqualTo(2));
            Assert.That(free.CanFreeFlip, Is.False);
            Assert.That(free.Describe("flip", 0).Reason, Is.Not.Empty);

            var paid = Setup("flip", 2);
            paid.SetAugment("lightPage", true);
            Assert.That(paid.Use("flip", 0), Is.True);
            Assert.That(paid.Player.Shield, Is.EqualTo(3));
            Assert.That(paid.Dice[0], Is.Zero);
        }

        [Test]
        public void BoostedPushStopsAtOccupiedTileAndInkHitsTwoSidedBossOnce()
        {
            var push = Setup("push", 2);
            push.Map[new Cell(0, 5, 3)] = "wall";
            Assert.That(push.Use("push", 0), Is.True);
            Assert.That(push.Enemies[0].At, Is.EqualTo(new Cell(0, 4, 3)));

            var ink = Setup("ink", 6);
            var boss = ink.Spawn("keeper", ink.Player.At.Offset(1, 0), 3);
            ink.Enemies.RemoveAt(0);
            ink.Enemies.Add(boss);
            var preview = ink.Describe("ink", 0);
            Assert.That(preview.Options[0].Hits.Count(h => h.Enemy == boss), Is.EqualTo(1));
            int hp = boss.Hp;
            Assert.That(ink.Use("ink", 0), Is.True);
            Assert.That(hp - boss.Hp, Is.EqualTo(5 + ink.Rules.bossWeakness));
        }

        [TestCase(1, false)]
        [TestCase(2, true)]
        public void FlipBonusRewardsActualCrossingAndOnlyTheFirstAttackOnTheNewSide(int chapter, bool usePassage)
        {
            var battle = new Battle(AuthoredBattle.Rules(), 42, () => 6);
            Assert.That(battle.StartDeveloperPage(chapter, 0, "shooter"), Is.True);
            battle.Map.Clear();
            battle.Enemies.Clear();
            var origin = new Cell(0, 2, 3);
            battle.Player.At = origin;
            battle.Party[1].At = new Cell(0, 0, 0);
            var back = battle.Spawn("slime", origin.Reverse.Offset(1, 0), 0);
            back.Hp = back.Max = 20;
            battle.Enemies.Add(back);
            battle.Enemies.Add(battle.Spawn("slime", origin.Offset(0, 1), 1));
            battle.Loadout.AddRange(new[] { "heavy", "poke" });
            battle.InjectDice(6, 6, 6, 1, 6);

            Assert.That(battle.Describe("attack", 1, pierce: true).Options.Single().Hits.Single().FlipBonus, Is.Zero);
            battle.Map[origin.Reverse] = "wall";
            Assert.That(battle.Use("flip", 0), Is.False);
            Assert.That(battle.ReadyFlipAttackBonus, Is.Zero);
            battle.Map.Remove(origin.Reverse);
            if (usePassage) battle.Map[origin] = "tear";
            Assert.That(usePassage ? battle.Tear() : battle.Use("flip", 0), Is.True);
            Assert.That(battle.ReadyFlipAttackBonus, Is.EqualTo(2));
            Assert.That(battle.SelectAlly(battle.Party[1].Id), Is.True);
            Assert.That(battle.ReadyFlipAttackBonus, Is.Zero);
            Assert.That(battle.SelectAlly(battle.Hero.Id), Is.True);

            Assert.That(battle.Describe("attack", 1, pierce: true).Options.Single().Hits.Single().FlipBonus, Is.Zero);
            Assert.That(battle.Use("attack", 1, pierce: true), Is.True);
            Assert.That(battle.ReadyFlipAttackBonus, Is.EqualTo(2));
            var hit = battle.Describe("heavy", 2).Options.Single().Hits.Single();
            Assert.That(hit.FlipBonus, Is.EqualTo(2));
            Assert.That(hit.Total, Is.EqualTo(9));
            Assert.That(battle.Use("heavy", 2), Is.True);
            Assert.That(back.Hp, Is.EqualTo(11));
            Assert.That(battle.Describe("poke", 3).Options.Single().Hits.Single().FlipBonus, Is.Zero);
        }
    }
}
