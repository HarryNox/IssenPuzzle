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
        /// <summary>チュートリアル（空ならそのモードの BGM）。</summary>
        Tutorial,
        /// <summary>クレジット（空ならタイトルの BGM）。</summary>
        Credits,
        /// <summary>バトルのクリアのリザルト（空ならリザルトの BGM）。</summary>
        ResultClear,
        /// <summary>バトルのゲームオーバーのリザルト（空ならリザルトの BGM）。</summary>
        ResultGameOver,
        /// <summary>スコアアタックのリザルト（空ならリザルトの BGM）。</summary>
        ScoreResult,
        /// <summary>バトルの最後の敵＝ラスボス（空ならバトルの BGM）。</summary>
        BattleBoss,
        /// <summary>スコアアタックの残りわずか（空ならスコアアタックの BGM）。</summary>
        ScoreAttackFinale,
    }

    /// <summary>効果音を鳴らすきっかけ。</summary>
    public enum SoundCue
    {
        /// <summary>ボタンを押した時。</summary>
        Button,
        /// <summary>線でブロックが消えた時。</summary>
        LineClear,
        /// <summary>連鎖で消えた時（1連鎖ごと）。</summary>
        Chain,
        /// <summary>線を引き始めた時（盤面を押した時）。</summary>
        LineStart,
        /// <summary>自機が攻撃した時（弾が出る）。</summary>
        PlayerAttack,
        /// <summary>自機の攻撃が敵に当たった時。</summary>
        EnemyHit,
        /// <summary>敵が攻撃した時。</summary>
        EnemyAttack,
        /// <summary>自機がダメージを受けた時。</summary>
        PlayerDamaged,
        /// <summary>敵を倒した時。</summary>
        EnemyDefeated,
        /// <summary>バトルのクリアが決まった時。</summary>
        Clear,
        /// <summary>バトルのゲームオーバーが決まった時。</summary>
        GameOver,
        /// <summary>スコアアタックでスコアが入った時。</summary>
        ScoreGain,
        /// <summary>スコアアタックで残りの本数がわずかになった時（GameConfig.fewTurnsWarning 本以下）。</summary>
        TurnsLow,
        /// <summary>自機の HP がわずかになった時（GameConfig.lowHpRatio 以下に下がった時）。</summary>
        HpLow,
        /// <summary>スコアアタックで最後の線を引き終えた時。</summary>
        ScoreFinish,
        /// <summary>リザルトでハイスコアを更新した時。</summary>
        NewRecord,
        /// <summary>一時停止した時。</summary>
        Pause,
        /// <summary>一時停止から再開した時。</summary>
        Resume,
        Special,
    }

    /// <summary>
    /// 音源（AudioClip）をすべてここに集める。Assets/Settings/Sound.asset のスロットに入れれば鳴る。
    /// 初期状態はすべて空。空のスロットは何も鳴らさない（BGM の一部は、空なら近い場面の BGM を使う）。
    /// </summary>
    [CreateAssetMenu(menuName = "LineBattle/Sound (AudioClips)", fileName = "Sound")]
    public sealed class SoundConfig : ScriptableObject
    {
        [Header("BGM（ループ再生）")]
        [Tooltip("タイトル・難易度選択・確認・設定（クレジットが空の時はクレジットも）")] public AudioClip titleBgm;
        public AudioClip battleBgm;
        [Tooltip("バトルの最後の敵＝ラスボスが出てから（空ならバトルの BGM のまま）")] public AudioClip battleBossBgm;
        public AudioClip scoreAttackBgm;
        [Tooltip("スコアアタックの残りが GameConfig.finaleBgmTurns 本以下になってから（空ならスコアアタックの BGM のまま）")] public AudioClip scoreAttackFinaleBgm;
        [Tooltip("リザルト（下の 3 つが空の時に使う）")] public AudioClip resultBgm;
        [Tooltip("チュートリアル（空ならそのモードの BGM）")] public AudioClip tutorialBgm;
        [Tooltip("クレジット（空ならタイトルの BGM）")] public AudioClip creditsBgm;
        [Tooltip("バトルのクリア（空ならリザルトの BGM）")] public AudioClip resultClearBgm;
        [Tooltip("バトルのゲームオーバー（空ならリザルトの BGM）")] public AudioClip resultGameOverBgm;
        [Tooltip("スコアアタックのリザルト（空ならリザルトの BGM）")] public AudioClip scoreResultBgm;
        [Tooltip("BGM から BGM へ切り替わる時のクロスフェードの秒数（0 ならすぐ切り替える。音が無い所から始まる・無音になる時はフェードしない）")]
        [Min(0f)] public float bgmFadeTime = 0.5f;

        [Header("SE（操作）")]
        [Tooltip("ボタンを押した時")] public AudioClip buttonSe;
        [Tooltip("線を引き始めた時（盤面を押した時）")] public AudioClip lineStartSe;
        [Tooltip("一時停止した時")] public AudioClip pauseSe;
        [Tooltip("一時停止から再開した時")] public AudioClip resumeSe;

        [Header("SE（盤面）")]
        [Tooltip("線でブロックが消えた時")] public AudioClip lineClearSe;
        [Tooltip("連鎖で消えた時（1連鎖ごと）")] public AudioClip chainSe;

        [Header("SE（バトル）")]
        [Tooltip("自機が攻撃した時（弾が出る）")] public AudioClip playerAttackSe;
        [Tooltip("自機の攻撃が敵に当たった時")] public AudioClip enemyHitSe;
        [Tooltip("敵が攻撃した時")] public AudioClip enemyAttackSe;
        [Tooltip("自機がダメージを受けた時")] public AudioClip playerDamagedSe;
        [Tooltip("敵を倒した時")] public AudioClip enemyDefeatedSe;
        [Tooltip("自機の HP がわずかになった時")] public AudioClip hpLowSe;
        [Tooltip("クリアが決まった時")] public AudioClip clearSe;
        [Tooltip("ゲームオーバーが決まった時")] public AudioClip gameOverSe;

        [Header("SE（スコアアタック）")]
        [Tooltip("スコアが入った時")] public AudioClip scoreGainSe;
        [Tooltip("残りの本数がわずかになった時")] public AudioClip turnsLowSe;
        [Tooltip("最後の線を引き終えた時")] public AudioClip scoreFinishSe;
        [Tooltip("リザルトでハイスコアを更新した時")] public AudioClip newRecordSe;

        [Header("SE（必殺技）")]
        [Tooltip("必殺技のカットインが出た時（今は仮に newRecordSe と同じ音）")] public AudioClip specialSe;

        public AudioClip Bgm(BgmCue cue)
        {
            switch (cue)
            {
                case BgmCue.Title: return titleBgm;
                case BgmCue.Battle: return battleBgm;
                case BgmCue.BattleBoss: return battleBossBgm != null ? battleBossBgm : battleBgm;
                case BgmCue.ScoreAttack: return scoreAttackBgm;
                case BgmCue.ScoreAttackFinale: return scoreAttackFinaleBgm != null ? scoreAttackFinaleBgm : scoreAttackBgm;
                case BgmCue.Result: return resultBgm;
                case BgmCue.Tutorial: return tutorialBgm;
                case BgmCue.Credits: return creditsBgm != null ? creditsBgm : titleBgm;
                case BgmCue.ResultClear: return resultClearBgm != null ? resultClearBgm : resultBgm;
                case BgmCue.ResultGameOver: return resultGameOverBgm != null ? resultGameOverBgm : resultBgm;
                case BgmCue.ScoreResult: return scoreResultBgm != null ? scoreResultBgm : resultBgm;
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
                case SoundCue.LineStart: return lineStartSe;
                case SoundCue.PlayerAttack: return playerAttackSe;
                case SoundCue.EnemyHit: return enemyHitSe;
                case SoundCue.EnemyAttack: return enemyAttackSe;
                case SoundCue.PlayerDamaged: return playerDamagedSe;
                case SoundCue.EnemyDefeated: return enemyDefeatedSe;
                case SoundCue.Clear: return clearSe;
                case SoundCue.GameOver: return gameOverSe;
                case SoundCue.ScoreGain: return scoreGainSe;
                case SoundCue.TurnsLow: return turnsLowSe;
                case SoundCue.HpLow: return hpLowSe;
                case SoundCue.ScoreFinish: return scoreFinishSe;
                case SoundCue.NewRecord: return newRecordSe;
                case SoundCue.Pause: return pauseSe;
                case SoundCue.Resume: return resumeSe;
                case SoundCue.Special: return specialSe;
                default: return null;
            }
        }
    }
}
