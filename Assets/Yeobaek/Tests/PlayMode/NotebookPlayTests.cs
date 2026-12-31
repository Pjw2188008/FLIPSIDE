using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Yeobaek.Tests
{
    // 게임 씬에서 주사위·카드·대상 입력과 턴 재생을 검증한다.
    public class NotebookPlayTests : ActionModeTestsBase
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
            Assert.That(game.RequestEndTurn(), Is.False);
            yield return KeepFirst(game);
            Assert.That(game.RequestEndTurn(), Is.True);
            Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Enemy));
            Assert.That(game.RequestEndTurn(), Is.False);
            game.InspectSide(0);
            Assert.That(game.ViewedSide, Is.EqualTo(1));
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.Turn, Is.EqualTo(2));
            Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Battle));
            var attack = GameObject.Find("Card 2").GetComponentsInChildren<TMP_Text>();
            Assert.That(attack.Any(label => label.text.Contains(GameLanguage.Text("짝수"))), Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PlaybackSpeedsProduceTheSameEncounter()
        {
            string baseline = null;
            foreach (int speed in new[] { 1, 2, 4 })
            {
                PlayerPrefs.DeleteKey(NotebookGame.CampaignSaveKey);
                yield return SceneManager.LoadSceneAsync("YeobaekTactics");
                var game = Object.FindFirstObjectByType<NotebookGame>();
                typeof(NotebookGame).GetField("fixedSeed", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(game, true);
                game.SetSpeed(speed);
                game.StartRun();
                yield return new WaitUntil(() => !game.InputLocked);
                yield return KeepFirst(game);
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
            yield return KeepFirst(game);
            Click(GameObject.Find("Die 2"));
            Click(GameObject.Find("Card 2"));
            Assert.That(back.targetGraphic.color, Is.EqualTo(activeColor));
            Assert.That(front.targetGraphic.color, Is.Not.EqualTo(activeColor));
            Assert.That(game.ViewedSide, Is.EqualTo(1));
            Assert.That(game.Battle.Player.At.side, Is.Zero);
            Click(board.Find("Tiles/Cell 4,5").gameObject);
            Click(GameObject.Find("ApplyAction"));
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.FoeAt(new Cell(1, 3, 4)).Hp, Is.EqualTo(3));
            Assert.That(game.Battle.Dice[1], Is.Zero);
            Assert.That(game.Battle.Stats.Dice, Is.EqualTo(1));

            var drag = new PointerEventData(EventSystem.current) { pointerDrag = GameObject.Find("Die 1") };
            Assert.That(ExecuteEvents.Execute(GameObject.Find("Card 3"), drag, ExecuteEvents.dropHandler), Is.True);
            Assert.That(game.SelectedCard, Is.EqualTo("guard"));
            Click(GameObject.Find("ApplyAction"));
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.Player.Shield, Is.EqualTo(6));
            Assert.That(game.Battle.Stats.Dice, Is.EqualTo(2));
            Assert.That((board.anchoredPosition, board.sizeDelta), Is.EqualTo((editedPosition, editedSize)));
        }

        [UnityTest]
        public IEnumerator ExactFinishShowsAlternateDieBeforeExecutionAndReopensAttack()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            game.SetSpeed(4);
            game.StartRun();
            yield return new WaitUntil(() => !game.InputLocked);
            yield return KeepFirst(game);
            var b = game.Battle;
            b.Map.Clear();
            b.Enemies.Clear();
            var at = b.Player.At.Offset(1, 0);
            var victim = b.Spawn("slime", at, 0);
            victim.Hp = 4;
            b.Enemies.Add(victim);
            b.Enemies.Add(b.Spawn("slime", b.Player.At.Offset(-1, 0), 1));
            b.InjectDice(3, 2, 4);
            game.RefreshLanguage();
            Click(GameObject.Find("Die 1"));
            Click(GameObject.Find("Card 2"));
            game.HoverCell(at);
            var prompt = GameObject.Find("ActionPrediction").GetComponent<TMP_Text>();
            Assert.That(prompt.text, Does.Contain("2"));
            Assert.That(b.Dice, Is.EqualTo(new[] { 3, 2, 4 }));
            Click(GameObject.Find("Die 2"));
            Assert.That(prompt.text, Does.Contain(GameLanguage.English ? "attack again" : "한 번 더 공격"));
            game.ClickCell(at);
            game.ApplySelection();
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(b.FollowUpReady, Is.True);
            Assert.That(GameObject.Find("Card 2").GetComponent<Button>().interactable, Is.True);
        }

        [UnityTest]
        public IEnumerator BookmarkHintsFitInBothLanguages()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            var saved = PlayerPrefs.GetString(GameLanguage.PreferenceKey, "");
            try
            {
                for (int chapter = 0; chapter < 4; chapter++)
                {
                    Assert.That(game.StartDeveloperPage(chapter, 2, chapter == 0 ? null : "stylus", 42), Is.True);
                    yield return new WaitUntil(() => !game.InputLocked);
                    foreach (var language in new[] { "ko", "en" })
                    {
                        PlayerPrefs.SetString(GameLanguage.PreferenceKey, language);
                        GameLanguage.Load();
                        game.RefreshLanguage();
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        var note = GameObject.Find("BookmarkNote").GetComponent<TMP_Text>();
                        note.ForceMeshUpdate();
                        Assert.That(note.text, Does.Contain("A").And.Contain("B"));
                        Assert.That(note.isTextOverflowing, Is.False, note.text);
                    }
                }
            }
            finally
            {
                if (saved.Length == 0) PlayerPrefs.DeleteKey(GameLanguage.PreferenceKey);
                else PlayerPrefs.SetString(GameLanguage.PreferenceKey, saved);
                GameLanguage.Load();
                game.RefreshLanguage();
            }
        }

        [UnityTest]
        public IEnumerator SuggestDraftHonorsPartialChoicesAndLeavesConfirmationToPlayer()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            game.StartRun();
            yield return new WaitUntil(() => !game.InputLocked);
            game.Battle.InjectPracticeDraft(3, 3, 6, 1, 5, 2);
            game.ToggleDraftDie(0);
            game.ToggleDraftExclusion(1);
            Click(GameObject.Find("SuggestDraft"));
            Assert.That(game.CanConfirmDice && game.Battle.DraftPending, Is.True);
            Assert.That(game.IsDraftSelected(0), Is.True);
            Assert.That(game.IsDraftSelected(1), Is.False);
            Assert.That(game.IsDraftSelected(3), Is.True);
            game.ToggleDraftDie(3);
            Assert.That(game.CanConfirmDice, Is.False);
            game.SuggestDraft();
            game.ConfirmDraftDice();
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.Dice, Does.Contain(5));
            Assert.That(game.Battle.AdjustmentsLeft, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator DraftAllowsInspectionAndChangingSelectionsBeforeConfirmation()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            game.SetSpeed(4);
            game.StartRun();
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.RolledDice.Count, Is.EqualTo(5));
            Assert.That(game.CanAct, Is.False);
            var confirm = GameObject.Find("ConfirmDraft").GetComponent<Button>();
            Assert.That(confirm.interactable, Is.False);
            game.Battle.InjectPracticeDraft(4, 2, 5, 2, 6, 5, 1);
            game.RefreshLanguage();
            Canvas.ForceUpdateCanvases();
            var viewport = (RectTransform)GameObject.Find("CandidatesScroll").GetComponent<ScrollRect>().viewport;
            var counter = GameObject.Find("DraftCount").GetComponent<TMP_Text>();
            StringAssert.EndsWith("0 / 4", counter.text);
            for (int i = 0; i < game.Battle.RolledDice.Count; i++)
            {
                var token = GameObject.Find($"Draft Die {i + 1}");
                var face = token.GetComponentInChildren<NotebookDie>();
                Assert.That(face.GetComponentsInChildren<Image>().Count(image => image.name.StartsWith("Pip ") && image.enabled),
                    Is.EqualTo(game.Battle.RolledDice[i]));
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, token.transform);
                Assert.That(bounds.min.x, Is.GreaterThanOrEqualTo(viewport.rect.xMin - 0.5f));
                Assert.That(bounds.max.x, Is.LessThanOrEqualTo(viewport.rect.xMax + 0.5f));
            }
            game.InspectSide(1);
            Assert.That(game.ViewedSide, Is.EqualTo(1));
            Assert.That(game.Battle.Player.At.side, Is.Zero);
            var enemy = game.Battle.Alive.First();
            game.SelectEnemy(enemy);
            Assert.That(game.FocusId, Is.EqualTo(enemy.Id));
            Click(GameObject.Find("ShowMove"));
            Assert.That(game.Threat, Is.EqualTo(NotebookGame.ThreatMode.Movement));
            Click(GameObject.Find("Draft Die 1"));
            StringAssert.EndsWith("1 / 4", counter.text);
            Assert.That(GameObject.Find("Draft Die 1").GetComponentsInChildren<Image>().Single(image => image.name == "Selected").enabled, Is.True);
            Click(GameObject.Find("Draft Die 3"));
            Click(GameObject.Find("Draft Die 4"));
            Click(GameObject.Find("Draft Die 5"));
            Assert.That(confirm.interactable, Is.True);
            StringAssert.EndsWith("4 / 4", counter.text);
            Click(GameObject.Find("Draft Die 6"));
            Assert.That(game.IsDraftSelected(5), Is.False);
            Click(GameObject.Find("Draft Die 4"));
            Assert.That(confirm.interactable, Is.False);
            Click(GameObject.Find("Draft Die 6"));
            Click(confirm.gameObject);
            Assert.That(game.InputLocked, Is.True);
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.Dice, Is.EqualTo(new[] { 2, 2, 5, 1 }));
            Assert.That(game.CanAct, Is.True);
            Assert.That(GameObject.Find("ConfirmDraft"), Is.Null);
        }

        [UnityTest]
        public IEnumerator DraftExclusionCanBeUndoneAndKeepsTheOriginalSlotOrder()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            game.SetSpeed(2);
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            game = Object.FindFirstObjectByType<NotebookGame>();
            Assert.That(game.SelectedSpeed, Is.EqualTo(2));
            game.StartRun();
            yield return new WaitUntil(() => !game.InputLocked);
            game.Battle.InjectPracticeDraft(3, 2, 5, 2, 6, 1);
            game.RefreshLanguage();
            void Exclude(int slot) => ExecuteEvents.Execute(GameObject.Find($"Draft Die {slot}"),
                new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right },
                ExecuteEvents.pointerClickHandler);
            Click(GameObject.Find("Draft Die 2"));
            Exclude(1);
            Assert.That(game.CanConfirmDice, Is.False);
            Exclude(5);
            Assert.That(game.CanConfirmDice, Is.True);
            Assert.That(game.Battle.DraftPending, Is.True);
            Exclude(5);
            Assert.That(game.DraftSelectedCount, Is.EqualTo(1));
            Assert.That(game.IsDraftSelected(1), Is.True);
            Exclude(5);
            game.ConfirmDraftDice();
            game.ToggleDraftExclusion(0);
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.Dice, Is.EqualTo(new[] { 5, 2, 6 }));
            Assert.That(game.ExcludedCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator CampaignContinueRestoresDiceAndEnemyTurnWithoutRerolling()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            game.SetSpeed(4);
            game.StartRun();
            yield return new WaitUntil(() => !game.InputLocked);
            yield return KeepFirst(game);
            Assert.That(game.Battle.Use("guard", 0), Is.True);
            Assert.That(game.RequestEndTurn(), Is.True);
            yield return new WaitUntil(() => !game.InputLocked);
            string[] logs = game.Battle.Logs.ToArray();
            int[] rolled = game.Battle.RolledDice.ToArray();
            var units = game.Battle.Enemies.Select(e => (e.At, e.Hp, e.Shield)).ToArray();
            int turn = game.Battle.Turn;
            Assert.That(game.HasSavedRun, Is.True);

            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            game = Object.FindFirstObjectByType<NotebookGame>();
            Assert.That(GameObject.Find("ContinueButton").GetComponent<Button>().interactable, Is.True);
            game.StartRun();
            Assert.That(game.Leave, Is.EqualTo(NotebookGame.LeaveChoice.NewRun));
            game.CancelLeave();
            Assert.That(game.HasSavedRun, Is.True);
            Click(GameObject.Find("ContinueButton"));
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Battle));
            Assert.That(game.Battle.Turn, Is.EqualTo(turn));
            Assert.That(game.Battle.Logs, Is.EqualTo(logs));
            Assert.That(game.Battle.RolledDice, Is.EqualTo(rolled));
            Assert.That(game.Battle.Enemies.Select(e => (e.At, e.Hp, e.Shield)), Is.EqualTo(units));

            // 적 턴의 중간 애니메이션에서 나가도 턴 종료 명령을 한 번만 재생한다.
            yield return KeepFirst(game);
            Assert.That(game.RequestEndTurn(), Is.True);
            game.OpenPause();
            game.AskToLeave(NotebookGame.LeaveChoice.Title);
            game.ConfirmLeave();
            Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Title));
            game.ContinueRun();
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.Phase, Is.Not.EqualTo(Phase.Title).And.Not.EqualTo(Phase.Enemy));
            if (game.Battle.Phase == Phase.Battle)
            {
                Assert.That(game.Battle.Turn, Is.EqualTo(turn + 1));
                Assert.That(game.Battle.DraftPending, Is.True);
            }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator BattleHeaderAndDraftFitBothLanguages()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            Assert.That(game.StartDeveloperPage(3, 3, "stylus", 42), Is.True);
            yield return new WaitUntil(() => !game.InputLocked);
            var saved = PlayerPrefs.GetString(GameLanguage.PreferenceKey, "");
            try
            {
                foreach (var language in new[] { "ko", "en" })
                {
                    PlayerPrefs.SetString(GameLanguage.PreferenceKey, language);
                    GameLanguage.Load();
                    game.RefreshLanguage();
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var scroll = GameObject.Find("CandidatesScroll").GetComponent<ScrollRect>();
                    var dice = scroll.content.GetComponentsInChildren<DiceDraftToken>();
                    Assert.That(dice.Length, Is.EqualTo(game.Battle.RolledDice.Count));
                    foreach (var die in dice) CheckInside(scroll.viewport, (RectTransform)die.transform);
                    Assert.That(GameObject.Find("DiceHeading"), Is.Null);
                    for (int i = 1; i <= 4; i++)
                    {
                        var tab = GameObject.Find($"Page {i}").GetComponent<RectTransform>();
                        CheckInside(tab, tab.GetComponentInChildren<TMP_Text>().rectTransform);
                    }
                    foreach (string id in new[] { "SuggestDraft", "ConfirmDraft", "DraftCount" })
                    {
                        var text = GameObject.Find(id).GetComponentInChildren<TMP_Text>();
                        text.ForceMeshUpdate();
                        Assert.That(text.isTextOverflowing, Is.False, id);
                    }
                    foreach (string hidden in new[] { "CancelButton", "EndTurnButton", "AugmentPanel", "Slot 5", "Slot 6" })
                        Assert.That(GameObject.Find(hidden), Is.Null, hidden);
                    var guide = GameObject.Find("NextAction").GetComponent<TMP_Text>();
                    Assert.That(guide.text, Is.EqualTo(GameLanguage.Format("주사위 {0}개 더 선택", game.Battle.DiceToKeep)));
                    Assert.That(guide.isTextOverflowing, Is.False);
                }
                yield return KeepFirst(game);
                Assert.That(GameObject.Find("DiceHeading"), Is.Not.Null);
                Assert.That(GameObject.Find("EndTurnButton"), Is.Not.Null);
                game.SelectDie(0);
                Assert.That(GameObject.Find("CancelButton"), Is.Not.Null);
                Assert.That(GameObject.Find("NextAction").GetComponent<TMP_Text>().text,
                    Does.Contain(GameLanguage.Text("카드 선택")));
            }
            finally
            {
                if (saved.Length == 0) PlayerPrefs.DeleteKey(GameLanguage.PreferenceKey);
                else PlayerPrefs.SetString(GameLanguage.PreferenceKey, saved);
                GameLanguage.Load();
                game.RefreshLanguage();
            }
        }

        private static void CheckInside(RectTransform parent, RectTransform child)
        {
            var corners = new Vector3[4];
            child.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var point = parent.InverseTransformPoint(corner);
                Assert.That(point.x, Is.InRange(parent.rect.xMin - .1f, parent.rect.xMax + .1f), child.name);
                Assert.That(point.y, Is.InRange(parent.rect.yMin - .1f, parent.rect.yMax + .1f), child.name);
            }
        }

#endif

        private static IEnumerator KeepFirst(NotebookGame game)
        {
            for (int i = 0; i < game.Battle.DiceToKeep; i++) game.ToggleDraftDie(i);
            game.ConfirmDraftDice();
            yield return new WaitUntil(() => !game.InputLocked);
            Assert.That(game.Battle.DraftPending, Is.False);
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
