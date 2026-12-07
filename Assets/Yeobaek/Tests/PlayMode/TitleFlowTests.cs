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
        public IEnumerator FirstStartWalkthroughCompletesAndCanBeReplayedFromTitle()
        {
            yield return SceneManager.LoadSceneAsync("YeobaekTactics");
            var game = Object.FindFirstObjectByType<NotebookGame>();
            typeof(NotebookGame).GetField("fixedSeed", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(game, true);
            var key = FirstBattleGuide.CompletedKey;
            bool existed = PlayerPrefs.HasKey(key);
            int saved = PlayerPrefs.GetInt(key);
            PlayerPrefs.DeleteKey(key);
            game.SetSpeed(4);
            try
            {
                Click("StartButton");
                yield return new WaitUntil(() => !game.InputLocked);
                AssertStep(FirstBattleGuide.Step.Die);
                Click("Die 2");
                AssertStep(FirstBattleGuide.Step.Card);
                Click("Card 2");
                AssertStep(FirstBattleGuide.Step.Target);
                var cell = GameObject.Find("MainBoard").transform.Find("Tiles/Cell 4,5").GetComponent<Button>();
                Assert.That(cell.IsInteractable(), Is.True);
                cell.onClick.Invoke();
                AssertStep(FirstBattleGuide.Step.Apply);
                Click("ApplyAction");
                yield return new WaitUntil(() => !game.InputLocked);
                AssertStep(FirstBattleGuide.Step.EndTurn);
                Click("EndTurnButton");
                yield return new WaitUntil(() => !game.InputLocked);
                AssertStep(FirstBattleGuide.Step.Threat);
                game.HoverEnemyRow(game.Battle.Alive.First());
                AssertStep(FirstBattleGuide.Step.None);
                Assert.That(PlayerPrefs.GetInt(key), Is.EqualTo(1));
                game.ReturnToTitle();
                Click("StartButton");
                yield return new WaitUntil(() => !game.InputLocked);
                AssertStep(FirstBattleGuide.Step.None);
                game.ReturnToTitle();
                Click("TitleTutorialButton");
                yield return new WaitUntil(() => !game.InputLocked);
                AssertStep(FirstBattleGuide.Step.Die);
                Click("SkipTutorial");
                AssertStep(FirstBattleGuide.Step.None);
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, saved); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
            LogAssert.NoUnexpectedReceived();

            void AssertStep(FirstBattleGuide.Step expected)
            {
                Assert.That(game.GuideStep, Is.EqualTo(expected));
                Assert.That(GameObject.Find("FirstBattleTutorial") != null, Is.EqualTo(expected != FirstBattleGuide.Step.None));
            }
        }

        private static void Click(string name)
        {
            var target = GameObject.Find(name);
            Assert.That(target, Is.Not.Null, name);
            var button = target.GetComponent<Button>();
            Assert.That(button.IsInteractable(), Is.True, name);
            button.onClick.Invoke();
        }
    }
}
