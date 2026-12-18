using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    // 타이틀과 전투에서 공유하는 환경 설정 창을 제어한다.
    public sealed class NotebookSettingsView : MonoBehaviour
    {
        [SerializeField] private Button resolutionPrevious, resolutionNext, mode, apply, close, language;
        [SerializeField] private TMP_Text resolutionLabel, modeLabel, displayStatus, languageValue;
        [SerializeField] private Button actionMode;
        [SerializeField] private TMP_Text actionModeValue;
        [SerializeField] private Slider master, music, effects;
        [SerializeField] private TMP_Text masterValue, musicValue, effectsValue;
        private GameSettings settings;
        private Vector2Int[] choices;
        private int selected;
        private bool fullscreen;
        private string displayMessage = "";

        public void Connect(GameSettings options, Action closeMenu, Action refreshLanguage)
        {
            settings = options;
            resolutionPrevious.onClick.AddListener(() => StepResolution(-1));
            resolutionNext.onClick.AddListener(() => StepResolution(1));
            mode.onClick.AddListener(() =>
            {
                fullscreen = !fullscreen;
                ChangeChoices(choices[selected]);
                RenderDisplay("");
            });
            language.onClick.AddListener(() =>
            {
                GameLanguage.Toggle();
                RenderDisplay(displayMessage);
                refreshLanguage();
            });
            actionMode.onClick.AddListener(() =>
            {
                settings.SetInstantActions(!settings.InstantActions);
                RenderDisplay(displayMessage);
            });
            apply.onClick.AddListener(ApplyDisplay);
            close.onClick.AddListener(() => closeMenu());
            master.onValueChanged.AddListener(value => { settings.SetMaster(value); RenderVolumes(); });
            music.onValueChanged.AddListener(value => { settings.SetMusic(value); RenderVolumes(); });
            effects.onValueChanged.AddListener(value => { settings.SetEffects(value); RenderVolumes(); });
        }

        public void Show()
        {
            fullscreen = settings.Fullscreen;
            ChangeChoices(settings.DisplaySize);
            master.SetValueWithoutNotify(settings.MasterVolume);
            music.SetValueWithoutNotify(settings.MusicVolume);
            effects.SetValueWithoutNotify(settings.EffectsVolume);
            RenderVolumes();
            RenderDisplay("");
        }

        private void ChangeChoices(Vector2Int current)
        {
            choices = settings.AvailableSizes(fullscreen);
            selected = Array.IndexOf(choices, GameSettings.Closest(choices, current));
        }

        private void StepResolution(int direction)
        {
            selected = (selected + direction + choices.Length) % choices.Length;
            RenderDisplay("");
        }

        private void ApplyDisplay()
        {
            if (!settings.ApplyDisplay(choices[selected], fullscreen)) return;
            RenderDisplay(Application.isEditor ? "화면 모드는 Windows 빌드에서 적용됩니다." : "화면 설정을 적용했습니다.");
        }

        private void RenderDisplay(string status)
        {
            resolutionLabel.text = $"{choices[selected].x} × {choices[selected].y}";
            displayMessage = status;
            languageValue.text = GameLanguage.English ? "English" : "한국어";
            actionModeValue.text = GameLanguage.Text(settings.InstantActions ? "선택 즉시 실행" : "실행 버튼으로 확인");
            modeLabel.text = GameLanguage.Text(fullscreen ? "전체 화면" : "창 모드");
            bool changed = choices[selected] != settings.DisplaySize || fullscreen != settings.Fullscreen;
            displayStatus.text = GameLanguage.Text(status.Length > 0 ? status : changed ? "화면 적용을 눌러 변경하세요." : "");
            apply.interactable = changed;
            resolutionPrevious.interactable = resolutionNext.interactable = choices.Length > 1;
        }

        private void RenderVolumes()
        {
            masterValue.text = $"{settings.MasterVolume:P0}";
            musicValue.text = $"{settings.MusicVolume:P0}";
            effectsValue.text = $"{settings.EffectsVolume:P0}";
        }
    }
}
