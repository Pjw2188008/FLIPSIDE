using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Yeobaek.Tests
{
    public sealed class TitleFlowTests
    {
        [UnityTest]
        public IEnumerator TitleSettingsControlVolumeAndDisplaySelections()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            const string prefix = "FLIPSIDE.Settings.";
            string[] keys = { prefix + "Master", prefix + "Music", prefix + "Effects" };
            var prior = keys.Select(key => (exists: PlayerPrefs.HasKey(key), value: PlayerPrefs.GetFloat(key))).ToArray();
            try
            {
                Assert.That(GameObject.Find("TitlePanel").GetComponentsInChildren<TMP_Text>().Any(t => t.text == "FLIPSIDE"), Is.True);
                Assert.That(GameObject.Find("ModalBackdrop"), Is.Null);
                Click("TitleSettingsButton");
                Assert.That(game.SettingsOpen, Is.True);
                Assert.That(GameObject.Find("ModalBackdrop"), Is.Not.Null);
                Assert.That(GameObject.Find("StartButton").GetComponent<Button>().IsInteractable(), Is.False);
                var resolutionLabel = GameObject.Find("ResolutionValue").GetComponent<TMP_Text>();
                if (GameObject.Find("NextResolution").GetComponent<Button>().IsInteractable())
                {
                    string previous = resolutionLabel.text;
                    Click("NextResolution");
                    Assert.That(resolutionLabel.text, Is.Not.EqualTo(previous));
                    Click("ApplyDisplayButton");
                    Assert.That(resolutionLabel.text, Is.EqualTo($"{game.Settings.DisplaySize.x} × {game.Settings.DisplaySize.y}"));
                }
                Click("DisplayModeButton");
                bool before = game.Settings.Fullscreen;
                Click("ApplyDisplayButton");
                Assert.That(game.Settings.Fullscreen, Is.EqualTo(!before));
                GameObject.Find("MasterVolume").GetComponent<Slider>().value = .5f;
                GameObject.Find("MusicVolume").GetComponent<Slider>().value = .4f;
                GameObject.Find("EffectsVolume").GetComponent<Slider>().value = 0;
                Assert.That(GameObject.Find("BackgroundMusic").GetComponent<AudioSource>().volume, Is.EqualTo(.2f).Within(.001f));
                Assert.That(GameObject.Find("Effects").GetComponent<AudioSource>().volume, Is.Zero);
                Assert.That(PlayerPrefs.GetFloat(prefix + "Music"), Is.EqualTo(.4f).Within(.001f));
                Click("CloseSettingsButton");
                Assert.That(game.SettingsOpen, Is.False);
                Assert.That(GameObject.Find("ModalBackdrop"), Is.Null);
                Assert.That(GameObject.Find("StartButton").GetComponent<Button>().IsInteractable(), Is.True);
            }
            finally
            {
                for (int i = 0; i < keys.Length; i++)
                    if (prior[i].exists) PlayerPrefs.SetFloat(keys[i], prior[i].value);
                    else PlayerPrefs.DeleteKey(keys[i]);
                game.Settings.Save();
                game.Settings.Load();
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator FirstPageOnlyOpensAfterAllPracticeActions()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            var key = FirstBattleGuide.CompletedKey;
            bool existed = PlayerPrefs.HasKey(key);
            int saved = PlayerPrefs.GetInt(key);
            PlayerPrefs.DeleteKey(key);
            game.SetSpeed(4);
            try
            {
                Click("StartButton");
                yield return Unlocked(game);
                var heading = GameObject.Find("DraftHeading").GetComponent<TMP_Text>();
                var confirm = GameObject.Find("ConfirmDraft").GetComponent<Button>();
                Assert.That(heading.text, Is.EqualTo(GameLanguage.Format("고를 눈금 · {0}", "4 · 1 · 6")));
                Assert.That(HasText("ActionPrediction", GameLanguage.Format("왼쪽에서 강조된 주사위 {0}개를 모두 누르세요.", 3)), Is.True);
                for (int i = 0; i < game.Battle.RolledDice.Count; i++)
                {
                    var token = GameObject.Find($"Draft Die {i + 1}");
                    Assert.That(token.GetComponent<Button>().IsInteractable(), Is.EqualTo(i < 3));
                    var highlight = token.GetComponentsInChildren<Image>().Single(image => image.name == "DiceTarget");
                    Assert.That(highlight.enabled, Is.EqualTo(i < 3));
                }
                game.ToggleDraftDie(3);
                Assert.That(game.DraftSelectedCount, Is.Zero);
                Assert.That(confirm.IsInteractable(), Is.False);
                for (int i = 1; i <= 3; i++) Click($"Draft Die {i}");
                Assert.That(HasText("ActionPrediction", GameLanguage.Text("이제 [선택 확정]을 누르세요.")), Is.True);
                Click("ConfirmDraft");
                yield return Unlocked(game);
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Move));
                var practice = game.Battle;
                game.FinishPractice();
                game.NextPage();
                Assert.That(game.Battle, Is.SameAs(practice));
                Assert.That(game.RequestEndTurn(), Is.False);
                Assert.That(GameObject.Find("StartPageOne"), Is.Null);

                Click("Card 1");
                Assert.That(game.FreeMoveSelected, Is.True);
                ClickCell(3, 6);
                Assert.That(game.CanApply, Is.False);
                ClickCell(3, 4);
                Click("ApplyAction");
                yield return Unlocked(game);
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Adjust));
                Assert.That(game.Battle.Dice, Is.EqualTo(new[] { 4, 1, 6 }));
                Assert.That(game.RequestEndTurn(), Is.False);
                Click("Die 2");
                Click("DieAdjustment");
                Assert.That(GameObject.Find("AdjustMinus").GetComponent<Button>().IsInteractable(), Is.False);
                Click("AdjustPlus");
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Attack));
                Assert.That(game.Battle.Dice, Is.EqualTo(new[] { 4, 2, 6 }));
                Click("Card 2");
                ClickCell(3, 3);
                Click("ApplyAction");
                yield return Unlocked(game);
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Guard));
                Click("Die 3");
                Click("Card 3");
                Click("ApplyAction");
                yield return Unlocked(game);
                Assert.That(game.Battle.Player.Shield, Is.EqualTo(6));
                Click("EndTurnButton");
                yield return Unlocked(game);
                Assert.That(heading.text, Is.EqualTo(GameLanguage.Format("고를 눈금 · {0}", game.PracticeDraftFaces)));
                yield return ConfirmDraft(game);
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.InspectBack));

                game.InspectSide(1);
                Assert.That(game.Battle.Player.At.side, Is.Zero);
                Click("Die 3");
                Click("Card 2");
                Click("PiercingAttack");
                ClickCell(4, 4);
                Click("ApplyAction");
                yield return Unlocked(game);
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Flip));
                Click("Die 2");
                Click("Card 4");
                ClickCell(3, 4);
                Click("ApplyAction");
                yield return Unlocked(game);
                Assert.That(game.Battle.Player.At.side, Is.EqualTo(1));
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Threat));

                game.HoverCell(new Cell(1, 3, 3));
                Assert.That(game.Threat, Is.EqualTo(NotebookGame.ThreatMode.Off));
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Threat));
                ClickCell(4, 4);
                Assert.That(game.Threat, Is.EqualTo(NotebookGame.ThreatMode.Attack));
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Ready));
                Click("StartPageOne");
                yield return Unlocked(game);
                Assert.That(game.Battle, Is.Not.SameAs(practice));
                Assert.That(game.Battle.Rules.stages.Length, Is.EqualTo(4));
                Assert.That(game.Battle.Stats.Dice, Is.Zero);
                Assert.That(PlayerPrefs.GetInt(key), Is.EqualTo(1));

                game.ReturnToTitle();
                Click("StartButton");
                yield return Unlocked(game);
                yield return ConfirmDraft(game);
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.None));
                game.ReturnToTitle();
                Click("TitleTutorialButton");
                yield return Unlocked(game);
                yield return ConfirmDraft(game);
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Move));
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, saved); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PauseFreezesEnemyTurnAndCanReturnToTitle()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            string key = FirstBattleGuide.CompletedKey;
            bool existed = PlayerPrefs.HasKey(key);
            int saved = PlayerPrefs.GetInt(key);
            PlayerPrefs.SetInt(key, 1);
            try
            {
                Click("StartButton");
                yield return Unlocked(game);
                yield return ConfirmDraft(game);
                Assert.That(GameObject.Find("BattleLogPanel"), Is.Null);
                Assert.That(GameObject.Find("BattleHistoryPanel"), Is.Null);
                var enemy = game.Battle.Alive.First();
                game.HoverCell(enemy.At);
                Assert.That(game.Threat, Is.EqualTo(NotebookGame.ThreatMode.Off));
                game.SelectEnemy(enemy);
                Assert.That(game.Threat, Is.EqualTo(NotebookGame.ThreatMode.Attack));
                Click("ShowMove");
                Assert.That(game.Threat, Is.EqualTo(NotebookGame.ThreatMode.Movement));
                Click("ClearEnemyFocus");
                Assert.That(game.Threat, Is.EqualTo(NotebookGame.ThreatMode.Off));
                Assert.That(game.RequestEndTurn(), Is.True);
                Click("PauseMenuButton");
                var phase = game.Battle.Phase;
                var frame = game.Frame;
                yield return new WaitForSecondsRealtime(.4f);
                Assert.That(game.Battle.Phase, Is.EqualTo(phase));
                Assert.That(game.Frame, Is.SameAs(frame));
                Click("PauseSettings");
                Assert.That(game.SettingsOpen, Is.True);
                Click("CloseSettingsButton");
                Assert.That(game.PauseOpen, Is.True);
                Click("PauseReturnToTitle");
                Click("CancelLeaving");
                Assert.That(game.PauseOpen, Is.True);
                Click("PauseReturnToTitle");
                Click("ConfirmLeaving");
                Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Title));
                Assert.That(game.InputLocked, Is.False);
                Assert.That(game.PauseOpen, Is.False);
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, saved); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator LanguageSwitchUpdatesMenusAndActivePracticeAndPersistsOnReload()
        {
            const string key = GameLanguage.PreferenceKey;
            bool existed = PlayerPrefs.HasKey(key);
            string previous = PlayerPrefs.GetString(key);
            PlayerPrefs.DeleteKey(key);
            try
            {
                yield return SceneManager.LoadSceneAsync("YeobaekTactics");
                var game = Object.FindFirstObjectByType<NotebookGame>();
                Assert.That(HasText("StartButton", "게임 시작"), Is.True);
                Click("TitleSettingsButton");
                var resolution = GameObject.Find("ResolutionValue").GetComponent<TMP_Text>();
                if (GameObject.Find("NextResolution").GetComponent<Button>().IsInteractable()) Click("NextResolution");
                string selectedSize = resolution.text;
                Click("LanguageButton");
                Assert.That(HasText("LanguageButton", "English"), Is.True);
                Assert.That(HasText("StartButton", "Start Game"), Is.True);
                Assert.That(resolution.text, Is.EqualTo(selectedSize));
                Assert.That(PlayerPrefs.GetString(key), Is.EqualTo("en"));

                yield return SceneManager.LoadSceneAsync("YeobaekTactics");
                game = Object.FindFirstObjectByType<NotebookGame>();
                Assert.That(HasText("StartButton", "Start Game"), Is.True);
                Click("TitleTutorialButton");
                yield return Unlocked(game);
                yield return ConfirmDraft(game);
                Assert.That(HasText("Card 1", "Basic Move"), Is.True);
                Assert.That(HasText("Card 2", "Basic Attack"), Is.True);
                Assert.That(HasText("FirstBattleTutorial", "Select Basic Move"), Is.True);
                var battle = game.Battle;
                Click("PauseMenuButton");
                Click("PauseSettings");
                Click("LanguageButton");
                Assert.That(HasText("LanguageButton", "한국어"), Is.True);
                Click("CloseSettingsButton");
                Click("ResumeBattle");
                Assert.That(game.Battle, Is.SameAs(battle));
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Move));
                Assert.That(HasText("Card 1", "기본 이동"), Is.True);
                Assert.That(HasText("FirstBattleTutorial", "기본 이동 카드를 누르고"), Is.True);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (existed) PlayerPrefs.SetString(key, previous); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                GameLanguage.Load();
            }
        }

        [UnityTest]
        public IEnumerator BattleControlsRefreshMovementGuardAndAdjustmentUsage()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            string key = FirstBattleGuide.CompletedKey;
            bool existed = PlayerPrefs.HasKey(key);
            int saved = PlayerPrefs.GetInt(key);
            PlayerPrefs.SetInt(key, 1);
            try
            {
                Click("StartButton");
                yield return Unlocked(game);
                yield return ConfirmDraft(game);
                game.Battle.InjectDice(1, 2, 6);
                Click("Card 1");
                Assert.That(game.Preview.FreeMove, Is.True);
                Assert.That(game.Preview.MaxDistance, Is.EqualTo(2));
                Click("DiceMove");
                Assert.That(game.Preview.Reason, Is.Not.Empty);
                Click("Die 2");
                Assert.That(game.Preview.MaxDistance, Is.EqualTo(3));
                Click("DieAdjustment");
                Click("AdjustPlus");
                Assert.That(game.Preview.MaxDistance, Is.EqualTo(3));
                Assert.That(game.Battle.Dice[1], Is.EqualTo(3));
                Assert.That(GameObject.Find("AdjustPlus").GetComponent<Button>().IsInteractable(), Is.False);
                Assert.That(GameObject.Find("AdjustMinus").GetComponent<Button>().IsInteractable(), Is.False);
                Click("Card 3");
                Assert.That(game.Preview.Shield, Is.EqualTo(3));
                var effects = GameObject.Find("TrayEffectTiles").GetComponentsInChildren<TMP_Text>();
                Assert.That(effects.Any(label => label.text == $"{GameLanguage.Text("보호막")} 3"), Is.True);
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, saved); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator OptionalDieShiftAndTwoTargetInvertUseTheAuthoredControls()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            string key = FirstBattleGuide.CompletedKey;
            bool existed = PlayerPrefs.HasKey(key);
            int saved = PlayerPrefs.GetInt(key);
            PlayerPrefs.SetInt(key, 1);
            try
            {
                Click("StartButton");
                yield return Unlocked(game);
                yield return ConfirmDraft(game);
                game.Battle.Loadout.Add("invert");
                game.Battle.SetAugment("luck", true);
                game.Battle.InjectDice(2, 1, 4);
                game.RefreshLanguage();
                Click("Die 2");
                Click("DieAdjustment");
                Click("LuckShift");
                Assert.That(game.Battle.Dice, Is.EqualTo(new[] { 2, 2, 4 }));
                Assert.That(game.Battle.AdjustmentsLeft, Is.EqualTo(1));
                Assert.That(GameObject.Find("LuckShift").GetComponent<Button>().IsInteractable(), Is.False);
                Click("Die 1");
                Click("Card 5");
                Assert.That(game.Preview.Card.id, Is.EqualTo("invert"));
                Assert.That(game.Preview.Boosted, Is.True);
                Click("Die 2");
                Click("Die 3");
                Assert.That(game.IsDieTarget(1), Is.True);
                Assert.That(game.IsDieTarget(2), Is.True);
                Click("ApplyAction");
                yield return Unlocked(game);
                Assert.That(game.Battle.Dice, Is.EqualTo(new[] { 0, 5, 3 }));
                Assert.That(game.Battle.Stats.Dice, Is.EqualTo(1));
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, saved); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator RecruitScreenStartsTheSecondNotebookAndSwitchesActiveHand()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            game.SetSpeed(4);
            var battle = game.Battle;
            battle.StartStage(3);
            var boss = battle.Alive.Single();
            battle.Hero.At = boss.At.Offset(0, 1);
            boss.Hp = 1;
            battle.InjectDice(2, 3, 4);
            Assert.That(battle.Use("attack", 0), Is.True);
            game.RefreshLanguage();
            var recruit = GameObject.Find("RecruitPanel").GetComponent<NotebookDialog>();
            var options = recruit.Items.GetComponentsInChildren<NotebookItem>();
            Assert.That(options, Has.Length.EqualTo(2));
            Click(options[1].gameObject);
            yield return Unlocked(game);
            Assert.That(battle.ChapterNumber, Is.EqualTo(2));
            foreach (string board in new[] { "MainBoard", "MiniMap" })
                Assert.That(GameObject.Find(board).GetComponentsInChildren<BoardCellView>(), Has.Length.EqualTo(49));
            Assert.That(GameObject.Find("Column 7").GetComponent<TMP_Text>().text, Is.EqualTo("7"));
            Assert.That(GameObject.Find("Row 7").GetComponent<TMP_Text>().text, Is.EqualTo("7"));
            yield return ConfirmDraft(game);
            Assert.That(battle.Dice, Has.Length.EqualTo(5));
            Click("Die 1");
            Click("Party Unit 2");
            Assert.That(battle.Player.Type.id, Is.EqualTo("shooter"));
            Assert.That(game.DieIndex, Is.Zero);
            Assert.That(HasText("Card 2", GameLanguage.Text(battle.Rules.Card("throw").name)), Is.True);
            Click("Party Unit 1");
            Assert.That(battle.Player, Is.SameAs(battle.Hero));
            Assert.That(game.DieIndex, Is.Zero);
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator DeveloperPageToolsUseSeededBattleAndNormalClearFlow()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            game.SetSpeed(4);
            int tutorialBefore = PlayerPrefs.GetInt(FirstBattleGuide.CompletedKey);

            Assert.That(game.StartDeveloperPage(1, 4, "shooter", 42), Is.False);
            Assert.That(game.StartDeveloperPage(1, 3, "shooter", 42), Is.True);
            yield return Unlocked(game);
            var rolled = game.Battle.RolledDice.ToArray();
            Assert.That(game.Battle.PageNumber, Is.EqualTo(4));
            Assert.That(game.Battle.Party[1].Type.id, Is.EqualTo("shooter"));
            Assert.That(game.Battle.Alive.Count(e => e.Twin), Is.EqualTo(2));
            Canvas.ForceUpdateCanvases();
            var stageHeader = GameObject.Find("StageHeader").GetComponent<RectTransform>();
            var board = GameObject.Find("MainBoard").GetComponent<RectTransform>();
            var allies = GameObject.Find("AlliedUnits").GetComponent<RectTransform>();
            var bosses = GameObject.Find("TwinHealth").GetComponent<RectTransform>();
            Assert.That(WorldRect(allies).xMax, Is.LessThan(WorldRect(board).xMin));
            Assert.That(WorldRect(bosses).xMin, Is.GreaterThan(WorldRect(board).xMax));
            foreach (var panel in new[] { allies, bosses })
            {
                Assert.That(WorldRect(panel).yMax, Is.LessThan(WorldRect(stageHeader).yMin));
                Assert.That(panel.childCount, Is.EqualTo(2));
                Assert.That(WorldRect((RectTransform)panel.GetChild(0)).yMin,
                    Is.GreaterThan(WorldRect((RectTransform)panel.GetChild(1)).yMax));
            }

            Assert.That(game.StartDeveloperPage(1, 3, "shooter", 42), Is.True);
            yield return Unlocked(game);
            Assert.That(game.Battle.RolledDice, Is.EqualTo(rolled));
            Assert.That(game.SetDeveloperDice(new[] { 1, 2 }), Is.False);
            Assert.That(game.SetDeveloperDice(new[] { 1, 2, 3, 4, 5 }), Is.True);
            Assert.That(game.Battle.Dice, Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
            game.Battle.Hero.Hp -= 2;
            Assert.That(game.RestoreDeveloperHealth(), Is.True);
            Assert.That(game.Battle.Hero.Hp, Is.EqualTo(game.Battle.Hero.Max));
            Assert.That(game.ClearDeveloperEncounter(), Is.True);
            yield return Unlocked(game);
            Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Won));
            Assert.That(GameObject.Find("ResultPanel"), Is.Not.Null);

            Assert.That(game.StartDeveloperPage(0, 3, null, 42), Is.True);
            yield return Unlocked(game);
            Assert.That(game.ClearDeveloperEncounter(), Is.True);
            yield return Unlocked(game);
            Assert.That(GameObject.Find("RecruitPanel"), Is.Not.Null);
            Assert.That(PlayerPrefs.GetInt(FirstBattleGuide.CompletedKey), Is.EqualTo(tutorialBefore));
        }

        private static Rect WorldRect(RectTransform transform)
        {
            var corners = new Vector3[4];
            transform.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
#endif

        private static bool HasText(string root, string text)
            => GameObject.Find(root).GetComponentsInChildren<TMP_Text>(true).Any(label => label.text.Contains(text));

        private static IEnumerator ConfirmDraft(NotebookGame game)
        {
            Assert.That(game.Battle.DraftPending, Is.True);
            for (int i = 0; i < game.Battle.DiceToKeep; i++) Click($"Draft Die {i + 1}");
            Click("ConfirmDraft");
            yield return Unlocked(game);
            Assert.That(game.Battle.DraftPending, Is.False);
        }

        private static WaitUntil Unlocked(NotebookGame game) => new WaitUntil(() => !game.InputLocked);
        private static void ClickCell(int x, int y)
            => Click(GameObject.Find("MainBoard").transform.Find($"Tiles/Cell {x},{y}").gameObject);
        private static void Click(string name) => Click(GameObject.Find(name));

        private static void Click(GameObject target)
        {
            Assert.That(target, Is.Not.Null);
            var button = target.GetComponent<Button>();
            Assert.That(button.IsInteractable(), Is.True, target.name);
            button.onClick.Invoke();
        }
    }
}
