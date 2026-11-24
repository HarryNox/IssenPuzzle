using System;
using UnityEngine;

namespace LineBattle.Game
{
    /// <summary>
    /// BGM 用と SE 用の AudioSource を持ち、設定画面の音量（GameSettings）をそれぞれに掛ける。
    /// 音源が空なら何も鳴らさない（音量の値だけは反映しておく）。
    /// </summary>
    public sealed class SoundPlayer : MonoBehaviour
    {
        private SoundConfig _sounds;
        private GameSettings _settings;

        public AudioSource BgmSource { get; private set; }
        public AudioSource SeSource { get; private set; }
        public BgmCue CurrentBgm { get; private set; }

        /// <summary>SE の再生を求められた時（音源が空でも呼ぶ。2 つ目は鳴らした音源、空なら null）。</summary>
        public event Action<SoundCue, AudioClip> SeRequested;

        /// <summary>BGM の場面が変わった時（2 つ目は流している音源、空なら null）。</summary>
        public event Action<BgmCue, AudioClip> BgmRequested;

        public void Init(SoundConfig sounds, GameSettings settings)
        {
            _sounds = sounds;
            if (_settings != null) _settings.Changed -= ApplyVolume;
            _settings = settings;
            if (BgmSource == null)
            {
                BgmSource = gameObject.AddComponent<AudioSource>();
                BgmSource.playOnAwake = false;
                BgmSource.loop = true;
                SeSource = gameObject.AddComponent<AudioSource>();
                SeSource.playOnAwake = false;
            }
            _settings.Changed += ApplyVolume;
            ApplyVolume();
        }

        private void OnDestroy()
        {
            if (_settings != null) _settings.Changed -= ApplyVolume;
        }

        public void ApplyVolume()
        {
            if (BgmSource == null) return;
            BgmSource.volume = _settings.BgmVolume;
            SeSource.volume = _settings.SeVolume;
        }

        /// <summary>場面の BGM に切り替える。同じ曲が流れていれば続ける。</summary>
        public void PlayBgm(BgmCue cue)
        {
            CurrentBgm = cue;
            var clip = _sounds != null ? _sounds.Bgm(cue) : null;
            BgmRequested?.Invoke(cue, clip);
            if (BgmSource == null) return;
            if (clip == null)
            {
                BgmSource.Stop();
                BgmSource.clip = null;
                return;
            }
            if (BgmSource.clip == clip && BgmSource.isPlaying) return;
            BgmSource.clip = clip;
            BgmSource.Play();
        }

        public void PlaySe(SoundCue cue)
        {
            var clip = _sounds != null ? _sounds.Se(cue) : null;
            SeRequested?.Invoke(cue, clip);
            if (SeSource != null && clip != null) SeSource.PlayOneShot(clip);
        }
    }
}
