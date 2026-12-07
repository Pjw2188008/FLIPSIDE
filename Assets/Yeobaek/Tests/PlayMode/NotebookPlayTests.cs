using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Yeobaek.Tests
{
    public class NotebookPlayTests
    {
        private bool hadPracticePreference;
        private int practicePreference;

        [SetUp]
        public void UseCampaign()
        {
            hadPracticePreference = PlayerPrefs.HasKey(FirstBattleGuide.CompletedKey);
            practicePreference = PlayerPrefs.GetInt(FirstBattleGuide.CompletedKey);
            PlayerPrefs.SetInt(FirstBattleGuide.CompletedKey, 1);
        }

        [TearDown]
        public void RestorePracticePreference()
        {
            if (hadPracticePreference) PlayerPrefs.SetInt(FirstBattleGuide.CompletedKey, practicePreference);
            else PlayerPrefs.DeleteKey(FirstBattleGuide.CompletedKey);
            PlayerPrefs.Save();
        }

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

        [UnityTest]
        public IEnumerator AuthoredButtonsUseDiceCardAndTargetWithoutResettingLayout()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            typeof(NotebookGame).GetField("fixedSeed", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(game, true);
            var board = (RectTransform)GameObject.Find("MainBoard").transform;
            Vector2 editedPosition = board.anchoredPosition + new Vector2(13, 9);
            Vector2 editedSize = board.sizeDelta + new Vector2(14, 14);
            board.anchoredPosition = editedPosition;
            board.sizeDelta = editedSize;
            game.SetSpeed(4);
            Click(GameObject.Find("StartButton"));
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That((board.anchoredPosition, board.sizeDelta), Is.EqualTo((editedPosition, editedSize)));
            var front = GameObject.Find("FrontTab").GetComponent<Button>();
            var back = GameObject.Find("BackTab").GetComponent<Button>();
            var activeColor = front.targetGraphic.color;
            Assert.That(back.targetGraphic.color, Is.Not.EqualTo(activeColor));
            Click(GameObject.Find("Die 2"));
            Click(GameObject.Find("Card 2"));
            Assert.That(back.targetGraphic.color, Is.EqualTo(activeColor));
            Assert.That(front.targetGraphic.color, Is.Not.EqualTo(activeColor));
            Assert.That(game.ViewedSide, Is.EqualTo(1));
            Assert.That(game.Battle.Player.At.side, Is.Zero);
            Click(board.Find("Tiles/Cell 4,5").gameObject);
            Click(GameObject.Find("ApplyAction"));
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.FoeAt(new Cell(1, 3, 4)).Hp, Is.EqualTo(5));
            Assert.That(game.Battle.Dice[1], Is.Zero);
            Assert.That(game.Battle.Stats.Dice, Is.EqualTo(1));

            var drag = new PointerEventData(EventSystem.current) { pointerDrag = GameObject.Find("Die 1") };
            Assert.That(ExecuteEvents.Execute(GameObject.Find("Card 3"), drag, ExecuteEvents.dropHandler), Is.True);
            Assert.That(game.SelectedCard, Is.EqualTo("guard"));
            Click(GameObject.Find("ApplyAction"));
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.Player.Shield, Is.EqualTo(3));
            Assert.That(game.Battle.Stats.Dice, Is.EqualTo(2));
            Assert.That((board.anchoredPosition, board.sizeDelta), Is.EqualTo((editedPosition, editedSize)));
        }

        private static void Click(GameObject target)
        {
            Assert.That(target, Is.Not.Null);
            var button = target.GetComponent<Button>();
            Assert.That(button.IsInteractable(), Is.True, target.name);
            button.onClick.Invoke();
        }
    }
}
