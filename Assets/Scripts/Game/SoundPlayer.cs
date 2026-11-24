using System;
using System.Collections.Generic;
using UnityEngine;

namespace LineBattle.Game
{
    /// <summary>
    /// BGM 用と SE 用の AudioSource を持ち、設定画面の音量（GameSettings）をそれぞれに掛ける。
    /// BGM は曲ごとの AudioSource を、SoundConfig.bgmFadeTime 秒でクロスフェードして切り替える（一時停止中も進む）。
    /// 音源が空なら何も鳴らさない（音量の値だけは反映しておく）。
    /// </summary>
    public sealed class SoundPlayer : MonoBehaviour
    {
        /// <summary>BGM の 1 曲分。Level は音量設定に掛けるフェードの進み具合（0〜1）。</summary>
        private sealed class BgmVoice
        {
            public AudioSource Source;
            public float Level;
        }

        private SoundConfig _sounds;
        private GameSettings _settings;

        /// <summary>今の曲と、消えていく途中の曲。空いた物は使い回す。</summary>
        private readonly List<BgmVoice> _voices = new List<BgmVoice>();
        private BgmVoice _current;

        /// <summary>今の場面の曲の AudioSource（フェードの途中なら、入ってくる側）。</summary>
        public AudioSource BgmSource => _current?.Source;
        public AudioSource SeSource { get; private set; }
        public BgmCue CurrentBgm { get; private set; }

        /// <summary>BGM のフェードの途中（前の曲がまだ鳴っている、または今の曲がまだ元の音量でない）。</summary>
        public bool IsFading
        {
            get
            {
                foreach (var v in _voices)
                    if (v.Source.clip != null && (v != _current || v.Level < 1f)) return true;
                return false;
            }
        }

        /// <summary>SE の再生を求められた時（音源が空でも呼ぶ。2 つ目は鳴らした音源、空なら null）。</summary>
        public event Action<SoundCue, AudioClip> SeRequested;

        /// <summary>BGM の場面が変わった時（2 つ目は流している音源、空なら null）。</summary>
        public event Action<BgmCue, AudioClip> BgmRequested;

        public void Init(SoundConfig sounds, GameSettings settings)
        {
            _sounds = sounds;
            if (_settings != null) _settings.Changed -= ApplyVolume;
            _settings = settings;
            if (_current == null)
            {
                _current = AddVoice();
                SeSource = gameObject.AddComponent<AudioSource>();
                SeSource.playOnAwake = false;
            }
            _settings.Changed += ApplyVolume;
            ApplyVolume();
        }

        private BgmVoice AddVoice()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            var voice = new BgmVoice { Source = source, Level = 1f };
            _voices.Add(voice);
            return voice;
        }

        private void OnDestroy()
        {
            if (_settings != null) _settings.Changed -= ApplyVolume;
        }

        public void ApplyVolume()
        {
            if (_current == null) return;
            // 2 曲が重なる間も聞こえる大きさが変わらないよう、sin の形で出し入れする
            foreach (var v in _voices)
                v.Source.volume = _settings.BgmVolume * (v.Level >= 1f ? 1f : Mathf.Sin(v.Level * Mathf.PI * 0.5f));
            SeSource.volume = _settings.SeVolume;
        }

        private void Update()
        {
            if (!IsFading) return;
            float time = _sounds != null ? _sounds.bgmFadeTime : 0f;
            float step = time > 0f ? Time.unscaledDeltaTime / time : 1f;
            foreach (var v in _voices)
            {
                if (v.Source.clip == null) continue;
                v.Level = Mathf.MoveTowards(v.Level, v == _current ? 1f : 0f, step);
                if (v != _current && v.Level <= 0f) StopVoice(v);
            }
            ApplyVolume();
        }

        private static void StopVoice(BgmVoice v)
        {
            v.Source.Stop();
            v.Source.clip = null;
            v.Level = 1f;
        }

        /// <summary>場面の BGM に切り替える。同じ曲が流れていれば続ける。</summary>
        public void PlayBgm(BgmCue cue)
        {
            CurrentBgm = cue;
            var clip = _sounds != null ? _sounds.Bgm(cue) : null;
            BgmRequested?.Invoke(cue, clip);
            if (_current == null) return;
            if (clip == null)
            {
                foreach (var v in _voices) StopVoice(v);
                ApplyVolume();
                return;
            }
            if (BgmSource.clip == clip && BgmSource.isPlaying) return;

            bool fade = BgmSource.clip != null && BgmSource.clip != clip && BgmSource.isPlaying && _sounds.bgmFadeTime > 0f;
            if (!fade)
            {
                foreach (var v in _voices) StopVoice(v);
                StartVoice(clip, 1f);
                return;
            }
            // 消えていく途中の曲に戻る時は、頭からにせずその続きから戻す
            var fadingOut = _voices.Find(v => v.Source.clip == clip && v.Source.isPlaying);
            if (fadingOut != null) _current = fadingOut;
            else
            {
                _current = _voices.Find(v => v.Source.clip == null) ?? AddVoice();
                StartVoice(clip, 0f);
            }
        }

        private void StartVoice(AudioClip clip, float level)
        {
            _current.Level = level;
            _current.Source.clip = clip;
            ApplyVolume(); // 鳴り始める前に音量を決める
            _current.Source.Play();
        }

        public void PlaySe(SoundCue cue)
        {
            var clip = _sounds != null ? _sounds.Se(cue) : null;
            SeRequested?.Invoke(cue, clip);
            if (SeSource != null && clip != null) SeSource.PlayOneShot(clip);
        }
    }
}
