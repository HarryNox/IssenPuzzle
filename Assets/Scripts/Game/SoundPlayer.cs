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
            if (BgmSource == null) return;
            var clip = _sounds != null ? _sounds.Bgm(cue) : null;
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
            if (SeSource == null || _sounds == null) return;
            var clip = _sounds.Se(cue);
            if (clip != null) SeSource.PlayOneShot(clip);
        }
    }
}
