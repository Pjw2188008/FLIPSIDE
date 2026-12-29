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
    // 타이틀에서 튜토리얼과 본편으로 이어지는 UI 흐름을 검증한다.

    /// <summary>실행 방식 설정을 테스트마다 격리하고 종료 후 원래 값으로 복구한다.</summary>
    public abstract class ActionModeTestsBase
    {
        private const string Key = "FLIPSIDE.Settings.InstantActions";
        private int? previous;
        private const string SpeedKey = "FLIPSIDE.Settings.PlaybackSpeed";
        private int? previousSpeed;
        private string previousSave;

        [SetUp]
        public void ResetActionMode()
        {
            previousSave = PlayerPrefs.HasKey(NotebookGame.CampaignSaveKey)
                ? PlayerPrefs.GetString(NotebookGame.CampaignSaveKey) : null;
            PlayerPrefs.DeleteKey(NotebookGame.CampaignSaveKey);
            previousSpeed = PlayerPrefs.HasKey(SpeedKey) ? PlayerPrefs.GetInt(SpeedKey) : (int?)null;
            PlayerPrefs.DeleteKey(SpeedKey);
            previous = PlayerPrefs.HasKey(Key) ? PlayerPrefs.GetInt(Key) : (int?)null;
            PlayerPrefs.DeleteKey(Key);
        }

        [TearDown]
        public void RestoreActionMode()
        {
            if (previousSave != null) PlayerPrefs.SetString(NotebookGame.CampaignSaveKey, previousSave);
            else PlayerPrefs.DeleteKey(NotebookGame.CampaignSaveKey);
            if (previousSpeed.HasValue) PlayerPrefs.SetInt(SpeedKey, previousSpeed.Value);
            else PlayerPrefs.DeleteKey(SpeedKey);
            if (previous.HasValue) PlayerPrefs.SetInt(Key, previous.Value);
            else PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }

    public sealed class TitleFlowTests : ActionModeTestsBase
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
        public IEnumerator FirstPageOnlyOpensAfterAllPracticeActions() => PlayTutorial(false);

        [UnityTest]
        public IEnumerator InstantActionsSkipOnlyConfirmationSteps() => PlayTutorial(true);

        private IEnumerator PlayTutorial(bool instant)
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
                if (instant)
                {
                    Click("TitleSettingsButton");
                    Assert.That(HasText("ActionModeButton", GameLanguage.Text("실행 버튼으로 확인")), Is.True);
                    Click("ActionModeButton");
                    Assert.That(HasText("ActionModeButton", GameLanguage.Text("선택 즉시 실행")), Is.True);
                    Click("CloseSettingsButton");
                    game.Settings.Load();
                }
                Assert.That(game.Settings.InstantActions, Is.EqualTo(instant));
                Click("StartButton");
                yield return Unlocked(game);
                var heading = GameObject.Find("DraftHeading").GetComponent<TMP_Text>();
                IEnumerator CompleteAction()
                {
                    if (instant)
                    {
                        Assert.That(game.SelectedCard, Is.Null);
                        Assert.That(GameObject.Find("ApplyAction"), Is.Null);
                    }
                    else
                    {
                        yield return Focused("ApplyAction");
                        Click("ApplyAction");
                    }
                    yield return Unlocked(game);
                }
                var confirm = GameObject.Find("ConfirmDraft").GetComponent<Button>();
                IEnumerator Focused(string name)
                {
                    yield return Unlocked(game);
                    yield return null;
                    var overlay = Object.FindFirstObjectByType<TutorialSpotlight>();
                    Assert.That(overlay, Is.Not.Null, name);
                    Assert.That(overlay.Target.name, Is.EqualTo(name));
                    Assert.That(overlay.raycastTarget, Is.False);
                    Assert.That(overlay.transform.GetSiblingIndex(), Is.EqualTo(overlay.transform.parent.childCount - 1));
                    Canvas.ForceUpdateCanvases();
                    CheckSpotlight(overlay);
                    if (overlay.Target.parent.name == "BattleCommands") CheckCommandLayout();
                    foreach (var text in GameObject.Find("FirstBattleTutorial").GetComponentsInChildren<TMP_Text>())
                    {
                        text.ForceMeshUpdate();
                        Assert.That(text.isTextOverflowing, Is.False, text.text);
                    }
                }
                Assert.That(heading.text, Is.EqualTo(GameLanguage.Format("다음 눈금 · {0}", 4)));
                game.ToggleDraftDie(1);
                for (int i = 0; i < game.Battle.RolledDice.Count; i++)
                {
                    var token = GameObject.Find($"Draft Die {i + 1}");
                    Assert.That(token.GetComponent<Button>().IsInteractable(), Is.EqualTo(i == 0));
                    var highlight = token.GetComponentsInChildren<Image>().Single(image => image.name == "DiceTarget");
                    Assert.That(highlight.enabled, Is.EqualTo(i == 0));
                }
                game.ToggleDraftDie(3);
                Assert.That(game.DraftSelectedCount, Is.Zero);
                Assert.That(confirm.IsInteractable(), Is.False);
                for (int i = 1; i <= 3; i++)
                {
                    yield return Focused($"Draft Die {i}");
                    Assert.That(HasText("StepHeading", GameLanguage.Format("눈금 {0} 주사위를\n누르세요.", game.Battle.RolledDice[i-1])), Is.True);
                    Click($"Draft Die {i}");
                }
                yield return Focused("ConfirmDraft");
                Click("ConfirmDraft");
                yield return Unlocked(game);
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Move));
                var practice = game.Battle;
                game.FinishPractice();
                game.NextPage();
                Assert.That(game.Battle, Is.SameAs(practice));
                Assert.That(game.RequestEndTurn(), Is.False);
                Assert.That(GameObject.Find("StartPageOne"), Is.Null);

                yield return Focused("Card 1");
                Click("Card 1");
                Assert.That(game.FreeMoveSelected, Is.True);
                ClickCell(3, 6);
                Assert.That(game.CanApply, Is.False);
                yield return Focused("Cell 3,4");
                ClickCell(3, 4);
                yield return CompleteAction();
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Adjust));
                Assert.That(game.Battle.Dice, Is.EqualTo(new[] { 4, 1, 6 }));
                Assert.That(game.RequestEndTurn(), Is.False);
                yield return Focused("Die 2");
                Click("Die 2");
                yield return Focused("DieAdjustment");
                Click("DieAdjustment");
                Assert.That(GameObject.Find("AdjustMinus").GetComponent<Button>().IsInteractable(), Is.False);
                yield return Focused("AdjustPlus");
                Click("AdjustPlus");
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Attack));
                Assert.That(game.Battle.Dice, Is.EqualTo(new[] { 4, 2, 6 }));
                yield return Focused("Card 2");
                Click("Card 2");
                yield return Focused("Cell 3,3");
                game.HoverCell(new Cell(0, 2, 2));
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Attack));
                ClickCell(3, 3);
                yield return CompleteAction();
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Guard));
                yield return Focused("Die 3");
                Click("Die 3");
                yield return Focused("Card 3");
                Click("Card 3");
                yield return CompleteAction();
                Assert.That(game.Battle.Player.Shield, Is.EqualTo(6));
                yield return Focused("EndTurnButton");
                Click("EndTurnButton");
                yield return Unlocked(game);
                Assert.That(heading.text, Is.EqualTo(GameLanguage.Format("다음 눈금 · {0}", game.Battle.RolledDice[0])));
                yield return ConfirmDraft(game);
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.InspectBack));

                yield return Focused("BackTab");
                Click("BackTab");
                Assert.That(game.Battle.Player.At.side, Is.Zero);
                yield return Focused("Die 3");
                Click("Die 3");
                yield return Focused("Card 2");
                Click("Card 2");
                yield return Focused("PiercingAttack");
                Click("PiercingAttack");
                yield return Focused("Cell 4,4");
                ClickCell(4, 4);
                yield return CompleteAction();
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Flip));
                yield return Focused("Die 2");
                Click("Die 2");
                yield return Focused("Card 4");
                Click("Card 4");
                yield return Focused("Cell 3,4");
                ClickCell(3, 4);
                yield return CompleteAction();
                Assert.That(game.Battle.Player.At.side, Is.EqualTo(1));
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Threat));

                game.HoverCell(new Cell(1, 3, 3));
                Assert.That(game.Threat, Is.EqualTo(NotebookGame.ThreatMode.Off));
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Threat));
                yield return Focused("Cell 4,4");
                ClickCell(4, 4);
                Assert.That(game.Threat, Is.EqualTo(NotebookGame.ThreatMode.Attack));
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.Ready));
                yield return Focused("StartPageOne");
                Click("StartPageOne");
                yield return Unlocked(game);
                Assert.That(Object.FindFirstObjectByType<TutorialSpotlight>(), Is.Null);
                Assert.That(game.Battle, Is.Not.SameAs(practice));
                Assert.That(game.Battle.Rules.stages.Length, Is.EqualTo(4));
                Assert.That(game.Battle.Stats.Dice, Is.Zero);
                Assert.That(PlayerPrefs.GetInt(key), Is.EqualTo(1));

                game.ReturnToTitle();
                Click("StartButton");
                Click("ConfirmLeaving");
                yield return Unlocked(game);
                yield return ConfirmDraft(game);
                Assert.That(game.GuideStep, Is.EqualTo(FirstBattleGuide.Step.None));
                Click("PauseMenuButton");
                Click("PauseSettings");
                Click("ActionModeButton");
                Click("CloseSettingsButton");
                Click("ResumeBattle");
                Assert.That(game.Settings.InstantActions, Is.EqualTo(!instant));
                Click("Card 1");
                var destination = game.Preview.Options.First().At.Value;
                game.ClickCell(destination);
                if (instant)
                {
                    Assert.That(game.Battle.Player.At, Is.Not.EqualTo(destination));
                    Click("ApplyAction");
                }
                yield return Unlocked(game);
                Assert.That(game.Battle.Player.At, Is.EqualTo(destination));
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
                Assert.That(HasText("FirstBattleTutorial", "Select\nBasic Move."), Is.True);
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
                Assert.That(HasText("FirstBattleTutorial", "기본 이동\n카드를 누르세요."), Is.True);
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
                // 보정 버튼 소진을 검증하므로 추가 보정이 없는 조합으로 시작한다.
                game.Battle.InjectPracticeDraft(3, 1, 2, 3, 5, 6);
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
                var guard = GameObject.Find("Card 3");
                var paper = guard.GetComponent<Button>().targetGraphic;
                var idle = paper.color;
                var graphics = guard.GetComponentsInChildren<Graphic>(true);
                var idleColors = graphics.Select(g => g.color).ToArray();
                var contents = guard.GetComponentInChildren<CanvasGroup>();
                Click(guard);
                Assert.That(game.Preview.Shield, Is.EqualTo(3));
                Assert.That(graphics.Select(g => g.color), Is.EqualTo(idleColors));
                Assert.That(HasText("Card 3", GameLanguage.Text("선택됨")), Is.True);
                Assert.That(GameObject.Find("ActionCardTooltip"), Is.Null);
                var guardItem = guard.GetComponent<NotebookItem>();
                guardItem.OnPointerEnter(null);
                Assert.That(HasText("BattleCardBrief", GameLanguage.Text("자신에게 보호막을 씌웁니다.")), Is.True);
                var tip = GameObject.Find("ActionCardTooltip");
                Assert.That(tip.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget), Is.True);
                CheckCommandLayout();
                var tooltip = (RectTransform)tip.transform;
                var bar = GameObject.Find("BattleCommands").GetComponent<RectTransform>();
                Assert.That(tooltip.TransformPoint(tooltip.rect.min).y, Is.GreaterThan(bar.TransformPoint(bar.rect.max).y),
                    "Card descriptions must clear the action buttons.");
                float guardX = tip.transform.position.x;
                guardItem.OnPointerExit(null);
                Assert.That(tip.activeSelf, Is.False);
                var attackItem = GameObject.Find("Card 2").GetComponent<NotebookItem>();
                attackItem.OnPointerEnter(null);
                Assert.That(tip.transform.position.x, Is.LessThan(guardX));
                Assert.That(HasText("BattleCardBrief", GameLanguage.Text("인접한 적 1명을 공격합니다. 양면 관통으로 전환할 수 있습니다.")), Is.True);
                attackItem.OnPointerExit(null);
                Assert.That(tip.activeSelf, Is.False);
                for (int index = 0; index < game.Battle.Loadout.Count; index++)
                {
                    var card = GameObject.Find($"Card {index + 1}");
                    var label = card.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "EnhancementCondition");
                    var rule = game.Battle.Rules.Card(game.Battle.Loadout[index]);
                    string condition = CombatText.Condition(game.Battle.BoostCondition(rule));
                    Assert.That(label.text, Is.EqualTo(condition), rule.id);
                    label.ForceMeshUpdate(forceTextReparsing: true);
                    string rendered = new string(label.textInfo.characterInfo.Take(label.textInfo.characterCount)
                        .Where(character => character.isVisible).Select(character => character.character).ToArray());
                    Assert.That(rendered, Is.EqualTo(string.Concat(condition.Where(c => !char.IsWhiteSpace(c)))), rule.id);
                }
                Assert.That(GameObject.Find("TrayEffectTiles"), Is.Null);
                Click("Die 3");
                Assert.That(game.Preview.Shield, Is.EqualTo(6));
                Assert.That(guard.GetComponentsInChildren<TMP_Text>().Any(label =>
                    label.text == (GameLanguage.English ? "Block 6" : "보호막 6")), Is.True);
                Assert.That(graphics.Select(g => g.color), Is.EqualTo(idleColors));
                Assert.That(contents.alpha, Is.EqualTo(1));
                Assert.That(game.SelectedCard, Is.EqualTo("guard"));
                Assert.That(GameObject.Find("CardTooltip"), Is.Null);
                Click("ApplyAction");
                yield return Unlocked(game);
                Assert.That(game.Battle.UsedUp("guard"), Is.True);
                Assert.That(paper.color, Is.Not.EqualTo(idle));
                Assert.That(paper.color.r, Is.EqualTo(paper.color.g).And.EqualTo(paper.color.b));
                Assert.That(HasText("Card 3", GameLanguage.Text("사용 완료")), Is.True);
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
                // 증강 보정과 기본 보정을 서로 독립적으로 검증한다.
                game.Battle.InjectPracticeDraft(3, 2, 1, 4, 5, 6);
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
            var frontBoss = game.Battle.Alive.First(e => e.Twin && e.At.side == 0);
            game.SelectEnemy(frontBoss);
            var summary = GameObject.Find("SelectedEnemySummary").GetComponent<TMP_Text>();
            var bossName = GameLanguage.Text(game.Battle.BossWarning(frontBoss));
            Assert.That(summary.text, Does.StartWith($"<b>{GameLanguage.Text("공격")}</b>\n"));
            Assert.That(summary.text, Does.Not.Contain(bossName));
            Assert.That(summary.text, Does.Contain(GameLanguage.Format("피해 {0}", game.Battle.ActiveBossPattern(frontBoss).damage)));
            summary.ForceMeshUpdate();
            Assert.That(summary.preferredHeight, Is.LessThanOrEqualTo(summary.rectTransform.rect.height));
            Canvas.ForceUpdateCanvases();
            var boards = Object.FindObjectsByType<BattleBoardView>(FindObjectsSortMode.None);
            int[] VisibleBossMarks() => boards.Select(view => view.GetComponentsInChildren<RangeView>()
                .Count(mark => mark.name is "AttackRange(Clone)" or "PierceRange(Clone)")).ToArray();
            var beforeToggle = VisibleBossMarks();
            Assert.That(beforeToggle.Length, Is.EqualTo(2));
            Assert.That(beforeToggle.All(count => count > 0), Is.True);
            var toggle = GameObject.Find("ToggleBossRanges");
            var rect = (RectTransform)toggle.transform;
            Assert.That(rect.GetSiblingIndex(), Is.EqualTo(rect.parent.childCount - 1));
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.GreaterThan(0));
            var hitButton = hits[0].gameObject.GetComponentInParent<Button>();
            Assert.That(hitButton, Is.SameAs(toggle.GetComponent<Button>()));
            var turnsBeforeToggle = game.Battle.Turn;
            Click(toggle);
            Assert.That(VisibleBossMarks(), Is.EqualTo(new[] { 0, 0 }));
            Assert.That(HasText("ToggleBossRanges", GameLanguage.Text("보스 범위 꺼짐")), Is.True);
            Click(toggle);
            Assert.That(VisibleBossMarks(), Is.EqualTo(beforeToggle));
            Assert.That(game.Battle.Turn, Is.EqualTo(turnsBeforeToggle));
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
            Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Loadout));
            game.NextPage();
            yield return Unlocked(game);
            Assert.That((game.Battle.ChapterNumber, game.Battle.PageNumber), Is.EqualTo((3, 1)));
            Assert.That(game.Battle.Alive.Count(), Is.EqualTo(8));
            Assert.That(GameObject.Find("MainBoard").GetComponentsInChildren<BoardCellView>().Length, Is.EqualTo(81));
            Assert.That(GameObject.Find("MapEffect"), Is.Not.Null);
            Assert.That(game.Battle.Rules.DeveloperRecruits(2).Select(a => a.id), Is.EquivalentTo(new[] { "stylus", "shooter" }));
            Assert.That(game.StartDeveloperPage(0, 0, "stylus", 42), Is.False);
            Assert.That(game.StartDeveloperPage(2, 0, "stylus", 42), Is.True);
            yield return Unlocked(game);
            Assert.That(game.Battle.Party[1].Type.id, Is.EqualTo("stylus"));
            Assert.That(GameObject.Find("AlliedUnits").transform.childCount, Is.EqualTo(2));
            Assert.That(game.StartDeveloperPage(2, 3, "shooter", 42), Is.True);
            yield return Unlocked(game);
            Assert.That(game.Battle.Party[1].Type.id, Is.EqualTo("shooter"));
            Assert.That(HasText("TwinHealth", GameLanguage.Text("기록의 파괴자")), Is.True);
            game.SelectEnemy(game.Battle.Alive.Single(e => e.Boss));
            Assert.That(summary.text, Does.StartWith($"<b>{GameLanguage.Text("양면 공격")}</b>\n"));
            Assert.That(game.ClearDeveloperEncounter(), Is.True);
            yield return Unlocked(game);
            Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Loadout));
            var roster = game.Battle.Party.ToArray();
            game.NextPage();
            yield return Unlocked(game);
            Assert.That(game.Battle.Party, Is.EqualTo(roster));
            Assert.That((game.Battle.ChapterNumber, game.Battle.PageNumber), Is.EqualTo((4, 1)));
            Assert.That(game.Battle.Layers.Count, Is.EqualTo(2));
            foreach (var view in boards)
                Assert.That(view.GetComponentsInChildren<BoardCellView>().Length, Is.EqualTo(121));
            Assert.That(game.StartDeveloperPage(3, 3, "stylus", 42), Is.True);
            yield return Unlocked(game);
            Assert.That(HasText("TwinHealth", GameLanguage.Text("공책의 지배자")), Is.True);
            Assert.That(game.Battle.Command.id, Is.EqualTo("order"));
            Assert.That(game.Battle.Command.targetCount, Is.EqualTo(3));
            Assert.That(game.Battle.Orders.Count, Is.EqualTo(game.Battle.Command.targetCount));
            Assert.That(game.ClearDeveloperEncounter(), Is.True);
            yield return Unlocked(game);
            Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Won));
            Assert.That(GameObject.Find("ResultPanel"), Is.Not.Null);

            Assert.That(game.StartDeveloperPage(0, 0, null, 42), Is.True);
            yield return Unlocked(game);
            Assert.That(game.ClearDeveloperEncounter(), Is.True);
            yield return Unlocked(game);
            Assert.That(game.Battle.RewardType, Is.EqualTo("card"));
            var reward = GameObject.Find("CardRewardPanel");
            var subtitle = reward.GetComponent<NotebookDialog>().Subtitle;
            var original = subtitle.text;
            int attackIndex = game.Battle.Choices.ToList().FindIndex(id => game.Battle.Rules.Card(id).action == CardAction.Attack);
            Assert.That(attackIndex, Is.GreaterThanOrEqualTo(0));
            game.Battle.SetAugment("nib", true);
            game.RefreshLanguage();
            var attackReward = reward.GetComponentsInChildren<CardFaceView>()[attackIndex].GetComponent<NotebookItem>();
            attackReward.OnPointerEnter(null);
            StringAssert.Contains(GameLanguage.Text(game.Battle.Rules.Augment("nib").name), subtitle.text);
            attackReward.OnPointerExit(null);
            Assert.That(subtitle.text, Is.EqualTo(original));
            game.Battle.SetAugment("nib", false);
            game.RefreshLanguage();
            var nextReward = game.Battle.Rules.Card(game.Battle.Choices[1]);
            reward.GetComponentsInChildren<CardFaceView>()[1].GetComponent<NotebookItem>().OnPointerEnter(null);
            Assert.That(HasText("RewardCardBrief", CardFaceView.Brief(game.Battle, nextReward, false)), Is.True);
            game.ChooseReward(nextReward.id);
            for (int i = 0; i < game.Battle.Stage.rewards.Length && game.Battle.Phase == Phase.Reward; i++)
                game.ChooseReward(game.Battle.Choices[0]);
            Assert.That(game.Battle.Phase, Is.EqualTo(Phase.Loadout));
            var inventory = GameObject.Find("InventoryPanel");
            var nextCard = game.Battle.Rules.Card(game.Battle.Collection[1]);
            inventory.GetComponentsInChildren<CardFaceView>()[1].GetComponent<NotebookItem>().OnSelect(null);
            Assert.That(HasText("InventoryCardBrief", CardFaceView.Brief(game.Battle, nextCard, false)), Is.True);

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

        private static void CheckCommandLayout()
        {
            var bar = GameObject.Find("BattleCommands").GetComponent<RectTransform>();
            var board = GameObject.Find("MainBoard").GetComponent<RectTransform>();
            var tray = GameObject.Find("ActionPanel").GetComponent<RectTransform>();
            var buttons = bar.GetComponentsInChildren<Button>()
                .Select(button => (RectTransform)button.transform).OrderBy(rect => rect.position.x);
            float previousRight = bar.rect.xMin;
            foreach (var rect in buttons)
            {
                var min = bar.InverseTransformPoint(rect.TransformPoint(rect.rect.min));
                var max = bar.InverseTransformPoint(rect.TransformPoint(rect.rect.max));
                Assert.That(min.x, Is.GreaterThanOrEqualTo(previousRight), rect.name);
                Assert.That(max.x, Is.LessThanOrEqualTo(bar.rect.xMax), rect.name);
                Assert.That(rect.TransformPoint(rect.rect.max).y, Is.LessThan(board.TransformPoint(board.rect.min).y), rect.name);
                Assert.That(rect.TransformPoint(rect.rect.min).y, Is.GreaterThan(tray.TransformPoint(tray.rect.max).y), rect.name);
                previousRight = max.x;
            }
        }

        private static void CheckSpotlight(TutorialSpotlight overlay)
        {
            var target = overlay.Target;
            var center = target.TransformPoint(target.rect.center);
            var events = UnityEngine.EventSystems.EventSystem.current;
            var pointer = new UnityEngine.EventSystems.PointerEventData(events)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, center)
            };
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            events.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.Positive, $"{target.name} at {pointer.position} on {Screen.width}x{Screen.height}, depth {target.GetComponent<Image>()?.depth}");
            Assert.That(hits[0].gameObject.transform.IsChildOf(target), Is.True, $"{target.name} blocked by {hits[0].gameObject.name}");

            var note = (RectTransform)GameObject.Find("FirstBattleTutorial").transform;
            var vertices = overlay.canvasRenderer.GetMesh().vertices;
            float shaded = 0;
            // The shade and border consist of quads followed by a single pointer triangle.
            for (int i = 0; i + 3 < vertices.Length; i += 4)
            {
                var area = Rect.MinMaxRect(vertices[i].x, vertices[i].y, vertices[i + 2].x, vertices[i + 2].y);
                Assert.That(area.Contains(overlay.transform.InverseTransformPoint(center)), Is.False, target.name);
                Assert.That(area.Contains(overlay.transform.InverseTransformPoint(note.TransformPoint(note.rect.center))), Is.False);
                shaded += area.width * area.height;
            }
            var canvas = overlay.rectTransform.rect;
            Assert.That(shaded, Is.GreaterThan(canvas.width * canvas.height * .7f));
        }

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
