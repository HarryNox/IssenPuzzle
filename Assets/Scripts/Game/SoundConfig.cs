using UnityEngine;

namespace LineBattle.Game
{
    /// <summary>BGM を流す場面。</summary>
    public enum BgmCue
    {
        None,
        Title,
        Battle,
        ScoreAttack,
        Result,
    }

    /// <summary>効果音を鳴らすきっかけ。</summary>
    public enum SoundCue
    {
        Button,
        LineClear,
        Chain,
    }

    /// <summary>
    /// 音源（AudioClip）をすべてここに集める。Assets/Settings/Sound.asset のスロットに入れれば鳴る。
    /// 初期状態はすべて空。空のスロットは何も鳴らさない。
    /// </summary>
    [CreateAssetMenu(menuName = "LineBattle/Sound (AudioClips)", fileName = "Sound")]
    public sealed class SoundConfig : ScriptableObject
    {
        [Header("BGM（ループ再生）")]
        [Tooltip("タイトル・難易度選択・クレジット・設定")] public AudioClip titleBgm;
        public AudioClip battleBgm;
        public AudioClip scoreAttackBgm;
        public AudioClip resultBgm;

        [Header("SE")]
        [Tooltip("ボタンを押した時")] public AudioClip buttonSe;
        [Tooltip("線でブロックが消えた時")] public AudioClip lineClearSe;
        [Tooltip("連鎖で消えた時")] public AudioClip chainSe;

        public AudioClip Bgm(BgmCue cue)
        {
            switch (cue)
            {
                case BgmCue.Title: return titleBgm;
                case BgmCue.Battle: return battleBgm;
                case BgmCue.ScoreAttack: return scoreAttackBgm;
                case BgmCue.Result: return resultBgm;
                default: return null;
            }
        }

        public AudioClip Se(SoundCue cue)
        {
            switch (cue)
            {
                case SoundCue.Button: return buttonSe;
                case SoundCue.LineClear: return lineClearSe;
                case SoundCue.Chain: return chainSe;
                default: return null;
            }
        }
    }
}
