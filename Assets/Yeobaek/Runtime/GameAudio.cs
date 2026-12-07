using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    public sealed class GameAudio : MonoBehaviour
    {
        [SerializeField] private AudioSource musicSource, effectsSource;
        [SerializeField] private AudioClip menuMusic, battleMusic;
        [SerializeField] private AudioClip click, roll, move, attack, flip, reward, defeat;
        private float master, effects;

        public void SetVolume(float masterLevel, float musicLevel, float effectsLevel)
        {
            master = masterLevel;
            effects = effectsLevel;
            musicSource.volume = master * musicLevel;
            effectsSource.volume = master * effects;
        }

        public void SetMenuMusic(bool title)
        {
            var clip = title ? menuMusic : battleMusic;
            if (musicSource.clip == clip && musicSource.isPlaying) return;
            musicSource.clip = clip;
            if (clip != null) musicSource.Play();
        }

        public void Click() => Play(click);

        public void PlayDefeat() => Play(defeat);

        public void PlayBattle(TurnFrame frame, BattleEvent[] events)
        {
            if (events.Any(e => e.Kind == "clear") && frame == null) { Play(reward); return; }
            string cue = frame?.Kind ?? events.FirstOrDefault(e => e.Kind is "roll" or "move" or "attack" or "flip")?.Kind;
            Play(cue switch { "roll" => roll, "move" => move, "attack" => attack, "flip" => flip, _ => null });
        }

        private void Play(AudioClip clip)
        {
            if (clip != null && master > 0 && effects > 0) effectsSource.PlayOneShot(clip);
        }
    }
}
