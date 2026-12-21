using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    // 화면, 음량과 행동 실행 방식에 대한 사용자의 선택을 저장하고 복원한다.
    public sealed class GameSettings : MonoBehaviour
    {
        private const string Prefix = "FLIPSIDE.Settings.";
        [SerializeField] private GameAudio audioPlayer;
        public float MasterVolume { get; private set; }
        public float MusicVolume { get; private set; }
        public float EffectsVolume { get; private set; }
        public Vector2Int DisplaySize { get; private set; }
        public bool Fullscreen { get; private set; }
        public bool InstantActions { get; private set; }
        public int PlaybackSpeed { get; private set; } = 1;

        public void Load()
        {
            int speed = PlayerPrefs.GetInt(Prefix + "PlaybackSpeed", 1);
            PlaybackSpeed = speed is 2 or 4 ? speed : 1;
            InstantActions = PlayerPrefs.GetInt(Prefix + "InstantActions", 0) != 0;
            MasterVolume = ReadVolume("Master", .8f);
            MusicVolume = ReadVolume("Music", .6f);
            EffectsVolume = ReadVolume("Effects", .8f);
            ApplyVolume();

            Fullscreen = Screen.fullScreen;
            DisplaySize = new Vector2Int(Screen.width, Screen.height);
            if (Application.isEditor || !PlayerPrefs.HasKey(Prefix + "Width")) return;
            Fullscreen = PlayerPrefs.GetInt(Prefix + "Fullscreen", Fullscreen ? 1 : 0) != 0;
            var saved = new Vector2Int(PlayerPrefs.GetInt(Prefix + "Width"), PlayerPrefs.GetInt(Prefix + "Height"));
            var sizes = AvailableSizes(Fullscreen);
            DisplaySize = sizes.Contains(saved) ? saved : Closest(sizes, saved);
            SetScreenResolution();
        }

        public Vector2Int[] AvailableSizes(bool fullscreen)
        {
            var display = Screen.currentResolution;
            int maxWidth = display.width >= 720 ? display.width : Mathf.Max(Screen.width, 1280);
            int maxHeight = display.height >= 540 ? display.height : Mathf.Max(Screen.height, 720);
            IEnumerable<Vector2Int> supported = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height));
            if (!fullscreen || Application.isEditor)
                supported = supported.Concat(new[] { new Vector2Int(960, 540), new Vector2Int(1280, 720),
                    new Vector2Int(1600, 900), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440),
                    new Vector2Int(3840, 2160), DisplaySize })
                    .Where(r => r.x <= maxWidth && r.y <= maxHeight);
            var options = supported.Where(r => r.x >= 960 && r.y >= 540).Distinct().OrderBy(r => r.x).ThenBy(r => r.y).ToArray();
            return options.Length > 0 ? options : new[] { new Vector2Int(maxWidth, maxHeight) };
        }

        public static Vector2Int Closest(IEnumerable<Vector2Int> sizes, Vector2Int to)
            => sizes.OrderBy(r => (r - to).sqrMagnitude).First();

        public bool ApplyDisplay(Vector2Int resolution, bool fullscreen)
        {
            if (!AvailableSizes(fullscreen).Contains(resolution)) return false;
            DisplaySize = resolution;
            Fullscreen = fullscreen;
            if (!Application.isEditor)
            {
                SetScreenResolution();
                PlayerPrefs.SetInt(Prefix + "Width", resolution.x);
                PlayerPrefs.SetInt(Prefix + "Height", resolution.y);
                PlayerPrefs.SetInt(Prefix + "Fullscreen", fullscreen ? 1 : 0);
                Save();
            }
            return true;
        }

        private void SetScreenResolution() => Screen.SetResolution(DisplaySize.x, DisplaySize.y,
            Fullscreen ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.Windowed);

        public void SetMaster(float value) { MasterVolume = SaveVolume("Master", value); ApplyVolume(); }
        public void SetPlaybackSpeed(int speed)
        {
            if (speed is not (1 or 2 or 4) || PlaybackSpeed == speed) return;
            PlaybackSpeed = speed;
            PlayerPrefs.SetInt(Prefix + "PlaybackSpeed", speed);
            Save();
        }

        public void SetInstantActions(bool enabled)
        {
            InstantActions = enabled;
            PlayerPrefs.SetInt(Prefix + "InstantActions", enabled ? 1 : 0);
        }
        public void SetMusic(float value) { MusicVolume = SaveVolume("Music", value); ApplyVolume(); }
        public void SetEffects(float value) { EffectsVolume = SaveVolume("Effects", value); ApplyVolume(); }

        private void ApplyVolume() => audioPlayer.SetVolume(MasterVolume, MusicVolume, EffectsVolume);

        private static float ReadVolume(string key, float fallback) => Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + key, fallback));

        private static float SaveVolume(string key, float value)
        {
            float volume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(Prefix + key, volume);
            return volume;
        }

        public void Save() => PlayerPrefs.Save();
        private void OnApplicationQuit() => Save();
    }
}
