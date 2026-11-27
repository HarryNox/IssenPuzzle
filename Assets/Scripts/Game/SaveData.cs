using System;
using System.Collections.Generic;
using LineBattle.Core;
using UnityEngine;

namespace LineBattle.Game
{
    /// <summary>端末に保存する値の読み書き先。普段は PlayerPrefs、テストではメモリ上のものに差し替える。</summary>
    public interface IKeyValueStore
    {
        bool HasKey(string key);
        int GetInt(string key, int fallback);
        float GetFloat(string key, float fallback);
        void SetInt(string key, int value);
        void SetFloat(string key, float value);
        void DeleteKey(string key);
        /// <summary>ディスクへ書き出す。</summary>
        void Save();
    }

    /// <summary>PlayerPrefs に保存する。キーの頭に prefix を付ける。</summary>
    public sealed class PlayerPrefsStore : IKeyValueStore
    {
        public const string DefaultPrefix = "LineBattle.";
        private readonly string _prefix;

        public PlayerPrefsStore(string prefix = DefaultPrefix) => _prefix = prefix ?? "";

        public bool HasKey(string key) => PlayerPrefs.HasKey(_prefix + key);
        public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(_prefix + key, fallback);
        public float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(_prefix + key, fallback);
        public void SetInt(string key, int value) => PlayerPrefs.SetInt(_prefix + key, value);
        public void SetFloat(string key, float value) => PlayerPrefs.SetFloat(_prefix + key, value);
        public void DeleteKey(string key) => PlayerPrefs.DeleteKey(_prefix + key);
        public void Save() => PlayerPrefs.Save();
    }

    /// <summary>メモリ上だけに持つ（テスト用。同じインスタンスを渡せば「再読込」を再現できる）。</summary>
    public sealed class MemoryStore : IKeyValueStore
    {
        private readonly Dictionary<string, object> _values = new Dictionary<string, object>();
        public int SaveCount { get; private set; }

        public bool HasKey(string key) => _values.ContainsKey(key);
        public int GetInt(string key, int fallback) => _values.TryGetValue(key, out var v) && v is int i ? i : fallback;
        public float GetFloat(string key, float fallback) => _values.TryGetValue(key, out var v) && v is float f ? f : fallback;
        public void SetInt(string key, int value) => _values[key] = value;
        public void SetFloat(string key, float value) => _values[key] = value;
        public void DeleteKey(string key) => _values.Remove(key);
        public void Save() => SaveCount++;
    }

    /// <summary>
    /// 設定画面の値（BGM 音量・SE 音量・ゲーム内カーソルの適用・カーソルの種類と色と大きさ・フルスクリーン）。変えるとすぐ保存し、Changed で知らせる。
    /// まだ保存されていない値は既定値（音量は GameConfig の初期値、カーソルは ON、カーソルの種類は矢印、色は候補の先頭＝白、大きさはスライダーの最大）。
    /// </summary>
    public sealed class GameSettings
    {
        public const string BgmKey = "Settings.BgmVolume";
        public const string SeKey = "Settings.SeVolume";
        public const string CursorKey = "Settings.UseGameCursor";
        public const string FullscreenKey = "Settings.Fullscreen";
        public const string CursorStyleKey = "Settings.CursorStyle";
        public const string CursorColorKey = "Settings.CursorColor";
        public const string CursorScaleKey = "Settings.CursorScale";
        /// <summary>以前の「カーソルの大きさ」（小・標準・大・特大の番号 0〜3。1 ドットの倍率 1〜4 に読み替える）。</summary>
        public const string LegacyCursorSizeKey = "Settings.CursorSize";
        public const string CharacterKey = "Settings.Character";
        /// <summary>カーソルの種類の既定（SkinConfig.cursorStyles の 2 番目＝矢印）。</summary>
        public const int DefaultCursorStyleIndex = 1;
        /// <summary>カーソルの色の既定（GameConfig.cursorColors の先頭＝白）。</summary>
        public const int DefaultCursorColorIndex = 0;
        /// <summary>カーソルの大きさの既定（0 = GameConfig のスライダーの最大）。</summary>
        public const int DefaultCursorScale = 0;
        public const bool DefaultUseGameCursor = true;
        /// <summary>展示用ランチャーから起動する前提なので、既定はフルスクリーン。</summary>
        public const bool DefaultFullscreen = true;

        private readonly IKeyValueStore _store;

        public float BgmVolume { get; private set; }
        public float SeVolume { get; private set; }

        /// <summary>ゲーム内カーソルを使うか（既定 ON）。見た目・挙動は GameCursor が Skin の画像で行う。</summary>
        public bool UseGameCursor { get; private set; }

        /// <summary>
        /// カーソルの種類（SkinConfig.cursorStyles の何番目か。既定 0）。一覧の数より大きい値は SkinConfig.CursorStyle が先頭として扱う。
        /// </summary>
        public int CursorStyleIndex { get; private set; }

        /// <summary>
        /// カーソルの色（GameConfig.cursorColors の何番目か。既定 0）。候補の数より大きい値は GameConfig.CursorColor が先頭として扱う。
        /// </summary>
        public int CursorColorIndex { get; private set; }

        /// <summary>
        /// カーソルの大きさ（1920x1080 で 1 ドットを何ピクセルで描くか）。0 は既定（最大）。範囲外の値は GameConfig.CursorPixelScale が範囲に収める。
        /// </summary>
        public int CursorScale { get; private set; }

        /// <summary>
        /// 最後に選んだキャラ（SkinConfig.characters の何番目か。既定 0）。一覧の数より大きい値は先頭として扱う。
        /// </summary>
        public int CharacterIndex { get; private set; }

        /// <summary>フルスクリーンで表示するか（既定 ON。OFF はウィンドウ）。</summary>
        public bool Fullscreen { get; private set; }

        public event Action Changed;

        public GameSettings(IKeyValueStore store, float defaultBgm = 0.8f, float defaultSe = 0.8f)
        {
            _store = store;
            BgmVolume = Mathf.Clamp01(store.GetFloat(BgmKey, defaultBgm));
            SeVolume = Mathf.Clamp01(store.GetFloat(SeKey, defaultSe));
            UseGameCursor = store.GetInt(CursorKey, DefaultUseGameCursor ? 1 : 0) != 0;
            Fullscreen = store.GetInt(FullscreenKey, DefaultFullscreen ? 1 : 0) != 0;
            CursorStyleIndex = Mathf.Max(0, store.GetInt(CursorStyleKey, DefaultCursorStyleIndex));
            CursorColorIndex = Mathf.Max(0, store.GetInt(CursorColorKey, DefaultCursorColorIndex));
            CursorScale = LoadCursorScale(store);
            CharacterIndex = Mathf.Max(0, store.GetInt(CharacterKey, 0));
        }

        public void SetBgmVolume(float v)
        {
            BgmVolume = Mathf.Clamp01(v);
            _store.SetFloat(BgmKey, BgmVolume);
            Commit();
        }

        public void SetSeVolume(float v)
        {
            SeVolume = Mathf.Clamp01(v);
            _store.SetFloat(SeKey, SeVolume);
            Commit();
        }

        public void SetUseGameCursor(bool on)
        {
            UseGameCursor = on;
            _store.SetInt(CursorKey, on ? 1 : 0);
            Commit();
        }

        public void SetCursorStyleIndex(int index)
        {
            CursorStyleIndex = Mathf.Max(0, index);
            _store.SetInt(CursorStyleKey, CursorStyleIndex);
            Commit();
        }

        public void SetCursorColorIndex(int index)
        {
            CursorColorIndex = Mathf.Max(0, index);
            _store.SetInt(CursorColorKey, CursorColorIndex);
            Commit();
        }

        public void SetCursorScale(int scale)
        {
            CursorScale = Mathf.Max(DefaultCursorScale, scale);
            _store.SetInt(CursorScaleKey, CursorScale);
            _store.DeleteKey(LegacyCursorSizeKey);
            Commit();
        }

        private static int LoadCursorScale(IKeyValueStore store)
        {
            if (store.HasKey(CursorScaleKey)) return Mathf.Max(DefaultCursorScale, store.GetInt(CursorScaleKey, DefaultCursorScale));
            int legacy = store.GetInt(LegacyCursorSizeKey, -1);
            return legacy >= 0 && legacy <= 3 ? legacy + 1 : DefaultCursorScale;
        }

        public void SetCharacterIndex(int index)
        {
            CharacterIndex = Mathf.Max(0, index);
            _store.SetInt(CharacterKey, CharacterIndex);
            Commit();
        }

        public void SetFullscreen(bool on)
        {
            Fullscreen = on;
            _store.SetInt(FullscreenKey, on ? 1 : 0);
            Commit();
        }

        private void Commit()
        {
            _store.Save();
            Changed?.Invoke();
        }
    }

    /// <summary>難易度ごとのハイスコア（スコアアタック）。</summary>
    public sealed class HighScoreStore
    {
        private readonly IKeyValueStore _store;

        public HighScoreStore(IKeyValueStore store) => _store = store;

        public static string Key(Difficulty d) => "HighScore." + d;

        /// <summary>未記録なら null。</summary>
        public int? Get(Difficulty d) => _store.HasKey(Key(d)) ? _store.GetInt(Key(d), 0) : (int?)null;

        /// <summary>スコアを出し、更新したら保存する。</summary>
        public HighScoreResult Submit(Difficulty d, int score)
        {
            var previous = Get(d);
            bool isNew = HighScoreRule.IsNewRecord(previous, score);
            if (isNew)
            {
                _store.SetInt(Key(d), score);
                _store.Save();
            }
            return new HighScoreResult(score, previous, isNew);
        }
    }

    public readonly struct HighScoreResult
    {
        public readonly int Score;
        /// <summary>出す前のハイスコア（未記録なら null）。</summary>
        public readonly int? Previous;
        public readonly bool IsNewRecord;
        public int Best => IsNewRecord ? Score : Previous ?? Score;

        public HighScoreResult(int score, int? previous, bool isNewRecord)
        {
            Score = score;
            Previous = previous;
            IsNewRecord = isNewRecord;
        }
    }
}
