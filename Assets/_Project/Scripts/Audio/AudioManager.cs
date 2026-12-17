using Mahjong.Core;
using UnityEngine;

namespace Mahjong.Audio
{
    /// <summary>Sound effects pool plus a looping music track.</summary>
    public sealed class AudioManager : MonoBehaviour
    {
        private AudioSource _music;
        private readonly AudioSource[] _pool = new AudioSource[8];
        private int _next;

        public static AudioManager Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true;
            _music.volume = 0.55f;
            _music.playOnAwake = false;
            for (int i = 0; i < _pool.Length; i++)
            {
                _pool[i] = gameObject.AddComponent<AudioSource>();
                _pool[i].playOnAwake = false;
            }
        }

        public void StartMusic()
        {
            if (_music.isPlaying) return;
            AudioClip clip = AssetBank.Clip("music");
            if (clip == null) return;
            _music.clip = clip;
            _music.mute = !SaveData.MusicOn;
            _music.Play();
        }

        public void RefreshMusicMute()
        {
            if (_music != null) _music.mute = !SaveData.MusicOn;
        }

        public void Play(string name, float volume = 1f, float pitch = 1f)
        {
            if (!SaveData.SoundOn) return;
            AudioClip clip = AssetBank.Clip(name);
            if (clip == null) return;
            AudioSource source = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.Play();
        }

        /// <summary>Match chime climbs a pentatonic ladder with the combo.</summary>
        public void PlayMatch(int combo)
        {
            float[] ladder = { 1f, 1.122f, 1.26f, 1.498f, 1.682f, 2f };
            int step = Mathf.Clamp(combo - 1, 0, ladder.Length - 1);
            Play("match", 0.95f, ladder[step]);
        }
    }
}
