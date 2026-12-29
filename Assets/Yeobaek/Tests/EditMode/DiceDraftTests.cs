using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Yeobaek.Tests
{
    // 주사위 확정 전후에 허용되는 입력과 다음 턴의 초기화를 검증한다.
    public sealed class DiceDraftTests
    {
        [Test]
        public void DraftBlocksActionsAndKeepsOnlyDistinctSlotsInRollOrder()
        {
            var rolled = new Queue<int>(new[] { 2, 5, 2, 6, 1 });
            var battle = new Battle(AuthoredBattle.Rules(), 42, rolled.Dequeue);
            battle.StartStage();
            Assert.That(battle.RolledDice, Is.EqualTo(new[] { 2, 5, 2, 6, 1 }));
            Assert.That(battle.Dice, Is.Empty);
            Assert.That(battle.Use("guard", 0), Is.False);
            Assert.That(battle.Use("move", -1, freeMove: true), Is.False);
            Assert.That(battle.EndTurn(), Is.False);
            Assert.That(battle.AdjustDie(0, 1), Is.False);
            battle.SetAugment("luck", true);
            Assert.That(battle.ShiftDie(AugmentEffect.LuckShift, 4), Is.False);
            Assert.That(battle.ConfirmDice(new[] { 1, 2 }), Is.False);
            Assert.That(battle.ConfirmDice(new[] { 1, 1, 2 }), Is.False);
            Assert.That(battle.ConfirmDice(new[] { 1, 2, 5 }), Is.False);
            Assert.That(battle.ConfirmDice(new[] { 4, 2, 0 }), Is.True);
            Assert.That(battle.Dice, Is.EqualTo(new[] { 2, 2, 1 }));
            Assert.That(battle.RolledDice, Is.Empty);
            Assert.That(battle.ConfirmDice(new[] { 1, 2, 3 }), Is.False);
            Assert.That(battle.AdjustDie(4, 1), Is.False);
            Assert.That(battle.AdjustDie(2, 1), Is.True);
            Assert.That(battle.Dice, Is.EqualTo(new[] { 2, 2, 2 }));
            Assert.That(battle.Use("guard", 2), Is.True);
            Assert.That(battle.AdjustDie(2, -1), Is.False);
        }

        [Test]
        public void EachNextTurnDiscardsUnspentDiceAndPresentsFiveNewCandidates()
        {
            var rolls = new Queue<int>(new[] { 1, 1, 1, 1, 1, 2, 3, 4, 5, 6 });
            var battle = new Battle(AuthoredBattle.Rules(), 42, rolls.Dequeue);
            battle.StartStage();
            Assert.That(battle.ConfirmDice(new[] { 0, 1, 2 }), Is.True);
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(battle.Dice, Is.Empty);
            Assert.That(battle.RolledDice, Is.EqualTo(new[] { 2, 3, 4, 5, 6 }));
        }

        [Test]
        public void StarterConditionsRotateAtTurnStartAndRewardConditionsStayAuthored()
        {
            var battle = new Battle(AuthoredBattle.Rules(), 42, () => 1);
            battle.StartStage();
            var attack = battle.Rules.Card("attack");
            var reward = battle.Rules.Card("heavy");
            battle.Loadout.Add(reward.id);
            var starters = battle.Rules.starter.Select(battle.Rules.Card).ToArray();
            var first = starters.Select(battle.BoostCondition).ToArray();

            Assert.That(battle.CardEffects(attack, 1).Damage, Is.EqualTo(4));
            Assert.That(battle.ConfirmDice(new[] { 0, 1, 2 }), Is.True);
            Assert.That(starters.Select(battle.BoostCondition), Is.EqualTo(first));
            Assert.That(battle.EndTurn(), Is.True);

            Assert.That(battle.DraftPending, Is.True);
            Assert.That(starters.Select((card, i) => battle.BoostCondition(card) != first[i]).All(changed => changed), Is.True);
            Assert.That(battle.BoostCondition(reward), Is.EqualTo((reward.boostCondition, reward.boostFace)));
            Assert.That(battle.CardEffects(attack, 1).Damage, Is.EqualTo(3));
            Assert.That(battle.CardEffects(attack, 4).Damage, Is.EqualTo(5));
            Assert.That(battle.CardEffects(attack, 4, pierce: true).Damage, Is.EqualTo(4));
            Assert.That(battle.CardEffects(reward, 5).Damage, Is.EqualTo(7));
            Assert.That(attack.boostCondition, Is.EqualTo(DieCondition.AtMost));
        }

        [Test]
        public void InspectorRollAndKeepBonusesAreIndependent()
        {
            var rules = AuthoredBattle.Rules();
            rules.diceRollCount = 7;
            rules.dicePerTurn = 2;
            rules.extraDiceRolled = 2;
            rules.extraDiceKept = 3;
            var battle = new Battle(rules, 42, () => 1);
            battle.SetAugment("chance", true);
            battle.StartStage();
            Assert.That(battle.RolledDice.Count, Is.EqualTo(9));
            Assert.That(battle.DiceToKeep, Is.EqualTo(5));
            Assert.That(battle.ConfirmDice(Enumerable.Range(0, 5)), Is.True);
        }

        [TestCase(true, 2, 5, 2)]
        [TestCase(true, 1, 6, 2)]
        [TestCase(true, 3, 6, 1)]
        [TestCase(true, 2, 4, 1)]
        [TestCase(false, 1, 6, 1)]
        public void MixedDraftOnlyRewardsKeptFacesOnce(bool tactical, int low, int high, int limit)
        {
            var b = new Battle(AuthoredBattle.Rules(), 42, tacticalPlay: tactical);
            b.StartStage();
            b.InjectPracticeDraft(3, low, high, low, 1, 6);
            Assert.That(b.ConfirmDice(new[] { 0, 1, 2 }), Is.True);
            Assert.That(b.AdjustmentsLeft, Is.EqualTo(limit));
            Assert.That(b.TurnAdjustmentLimit, Is.EqualTo(limit));
            Assert.That(b.EndTurn(), Is.True);
            Assert.That(b.AdjustmentsLeft, Is.EqualTo(1));
        }

        [TestCase(2, true)]
        [TestCase(3, false)]
        public void QuickGuardOnlyGrantsOnePaidFollowUpWhenBoosted(int die, bool extra)
        {
            var b = new Battle(AuthoredBattle.Rules(), 42);
            b.StartStage();
            b.Map.Clear();
            b.Enemies.Clear();
            b.Enemies.Add(b.Spawn("knight", b.Player.At.Offset(1, 0), 0));
            b.Loadout.Add("quickGuard");
            b.InjectDice(3, die, 3, 3);
            Assert.That(b.Use("attack", 0), Is.True);
            Assert.That(b.Use("quickGuard", 1), Is.True);
            Assert.That(b.FollowUpReady, Is.EqualTo(extra));
            Assert.That(b.Use("attack", 2), Is.EqualTo(extra));
            Assert.That(b.Dice[2], Is.EqualTo(extra ? 0 : 3));
            Assert.That(b.Use("attack", 3), Is.False);
        }

        [Test]
        public void CleanupAppliesToRemainingEnemiesButNeverBosses()
        {
            var b = new Battle(AuthoredBattle.Rules(), 42);
            b.StartStage(1);
            Assert.That(b.CleanupBonus, Is.Zero);
            foreach (var enemy in b.Enemies.Take(2)) enemy.Hp = 0;
            Assert.That(b.CleanupBonus, Is.EqualTo(2));
            b.StartStage(15);
            foreach (var enemy in b.Enemies.Where(e => !e.Boss)) enemy.Hp = 0;
            Assert.That(b.CleanupBonus, Is.Zero);
        }

        [Test]
        public void ExactFinishPreviewFindsAdjustmentWithoutSpendingDice()
        {
            var b = new Battle(AuthoredBattle.Rules(), 42);
            b.StartStage();
            b.Map.Clear();
            b.Enemies.Clear();
            var first = b.Spawn("slime", b.Player.At.Offset(1, 0), 0);
            first.Hp = 4;
            b.Enemies.Add(first);
            b.Enemies.Add(b.Spawn("slime", b.Player.At.Offset(-1, 0), 1));
            b.InjectDice(3, 3, 3);
            var action = b.Describe("attack", 0);
            var target = action.Options.Single(o => o.At == first.At);
            Assert.That(b.ExactAdjustment(action, target, 0), Is.EqualTo(2));
            Assert.That(b.AdjustmentsLeft, Is.EqualTo(1));
            Assert.That(b.Dice[0], Is.EqualTo(3));
            Assert.That(b.AdjustDie(0, -1), Is.True);
            Assert.That(b.Use("attack", 0, b.Describe("attack", 0).Match(first.At)), Is.True);
            Assert.That(b.FollowUpReady, Is.True);
            Assert.That(b.Use("attack", 1), Is.True);
            Assert.That(b.Dice, Is.EqualTo(new[] { 0, 0, 3 }));
            Assert.That(b.UsedUp("attack"), Is.True);
        }

        [TestCase(3, 0, true, true)]
        [TestCase(2, 1, true, true)]
        [TestCase(2, 0, true, false)]
        [TestCase(3, 0, false, false)]
        public void ExactFinishRespectsShieldsOverkillAndOldSaves(int hp, int shield, bool enabled, bool expected)
        {
            var b = new Battle(AuthoredBattle.Rules(), 42, exactFinish: enabled);
            b.StartStage();
            b.Map.Clear();
            b.Enemies.Clear();
            var victim = b.Spawn("slime", b.Player.At.Offset(1, 0), 0);
            victim.Hp = hp;
            victim.Shield = shield;
            b.Enemies.Add(victim);
            b.Enemies.Add(b.Spawn("slime", b.Player.At.Offset(-1, 0), 1));
            b.InjectDice(4, 2, 3);
            var action = b.Describe("attack", 0);
            int index = action.Match(victim.At);
            Assert.That(action.Options[index].ExactFinish, Is.EqualTo(expected));
            Assert.That(b.Use("attack", 0, index), Is.True);
            Assert.That(b.FollowUpReady, Is.EqualTo(expected));
        }

        [Test]
        public void AdjustmentChangesAttackPreviewAndResultUsingTheSameDie()
        {
            var battle = new Battle(AuthoredBattle.Rules(), 42, () => 3);
            battle.StartStage();
            battle.Map.Clear();
            battle.Enemies.Clear();
            var enemy = battle.Spawn("slime", battle.Player.At.Offset(1, 0), 0);
            battle.Enemies.Add(enemy);
            battle.ConfirmDice(new[] { 0, 1, 2 });
            Assert.That(battle.Describe("attack", 0).Options[0].Hits[0].Total, Is.EqualTo(3));
            Assert.That(battle.AdjustDie(0, -1), Is.True);
            var hit = battle.Describe("attack", 0).Options[0].Hits[0];
            Assert.That(hit.Total, Is.EqualTo(4));
            int hp = enemy.Hp;
            Assert.That(battle.Use("attack", 0), Is.True);
            Assert.That(hp - enemy.Hp, Is.EqualTo(hit.Lost));
        }
    }
}
