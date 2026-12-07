using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Yeobaek.Tests
{
    public class NotebookPlayTests
    {
        [UnityTest]
        public IEnumerator StartSceneSupportsBrowsingAndSequentialInputLock()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            Assert.That(game, Is.Not.Null);
            Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Title));
            game.SetSpeed(4);
            game.StartRun();
            Assert.That(game.InputLocked, Is.True);
            yield return new WaitUntil(() => !game.InputLocked);
            var position = game.Battle.Player.At;
            game.InspectSide(1);
            Assert.That(game.ViewedSide, Is.EqualTo(1));
            Assert.That(game.Battle.Player.At, Is.EqualTo(position));
            Assert.That(game.RequestEndTurn(), Is.True);
            Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Enemy));
            Assert.That(game.RequestEndTurn(), Is.False);
            game.InspectSide(0);
            Assert.That(game.ViewedSide, Is.EqualTo(1));
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.Turn, Is.EqualTo(2));
            Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Battle));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PlaybackSpeedsProduceTheSameEncounter()
        {
            string baseline = null;
            foreach (int speed in new[] { 1, 2, 4 })
            {
                yield return SceneManager.LoadSceneAsync("YeobaekTactics");
                var game = Object.FindFirstObjectByType<NotebookGame>();
                typeof(NotebookGame).GetField("fixedSeed", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(game, true);
                game.SetSpeed(speed);
                game.StartRun();
                yield return new WaitUntil(() => !game.InputLocked);
                var s = game.Battle;
                Assert.That(s.Use("attack", 1, pierce: true), Is.True);
                Assert.That(s.Use("guard", 0), Is.True);
                Assert.That(game.RequestEndTurn(), Is.True);
                yield return new WaitUntil(() => !game.InputLocked);
                string trace = string.Join("|", s.Logs) + string.Join(",", s.Dice) +
                    string.Join(",", s.Enemies.Select(e => $"{e.At.Key}:{e.Hp}:{e.Shield}")) +
                    $"{s.Player.Hp}:{s.Player.Shield}";
                baseline ??= trace;
                Assert.That(trace, Is.EqualTo(baseline), $"{speed}×");
            }
            LogAssert.NoUnexpectedReceived();
        }
    }
}
