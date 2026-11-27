using System;
using LineBattle.Core;
using UnityEngine;

namespace LineBattle.Game
{
    public enum Difficulty
    {
        Easy,
        Normal,
        Hard,
    }

    public enum GameMode
    {
        /// <summary>ハイスコアを狙うモード（敵なし・決められた本数の線でスコアを稼ぐ）。</summary>
        ScoreAttack,
        /// <summary>敵（enemies に並べた順。初期値は6体）と戦うモード。</summary>
        Battle,
    }

    [Serializable]
    public sealed class EnemyConfig
    {
        public string displayName = "敵";
        [Min(1)] public int maxHp = 50;
        [Min(0)] public int attack = 10;
        [Tooltip("何ターンごとに攻撃するか（「あと○」の初期値）")]
        [Min(1)] public int attackInterval = 3;

        public EnemyConfig() { }

        public EnemyConfig(string name, int hp, int atk, int interval)
        {
            displayName = name;
            maxHp = hp;
            attack = atk;
            attackInterval = interval;
        }
    }

    /// <summary>ゲーム内カーソルの大きさの 1 段階（設定画面の「カーソルの大きさ」）。</summary>
    [Serializable]
    public sealed class CursorSizeStep
    {
        /// <summary>Skin の cursorStyles の size（同梱の刀 40x40・矢印 32x32）がドットの何倍か＝標準の倍率。</summary>
        public const float BasePixelScale = 2f;

        [Tooltip("設定画面に出す名前")] public string displayName = "";
        [Tooltip("1920x1080 で 1 ドットを何ピクセルで描くか（2 = cursorStyles の size のまま）")]
        [Min(0.1f)] public float pixelScale = BasePixelScale;
    }

    /// <summary>遊びながら調整する数値をまとめた設定。Assets/Settings/GameConfig.asset を編集する。</summary>
    [CreateAssetMenu(menuName = "LineBattle/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("自機")]
        [Min(1)] public int playerMaxHp = 100;

        [Header("敵（並べた順に出る。最後の敵＝ボスを倒すとクリア。画像は Skin の enemies の同じ番号）")]
        public EnemyConfig[] enemies =
        {
            new EnemyConfig("ちょうちん", 20, 3, 3),
            new EnemyConfig("しずく", 25, 4, 3),
            new EnemyConfig("ひとだま", 32, 5, 3),
            new EnemyConfig("かべくん", 42, 6, 3),
            new EnemyConfig("おに", 55, 7, 3),
            new EnemyConfig("うらおに", 80, 9, 3),
        };

        [Header("スコアアタック（ハイスコアを狙うモード）")]
        [Tooltip("引ける線の本数（ターン数）。スコアはダメージと同じ式（（線で消した数＋連鎖で消した数）× 連鎖倍率）")]
        [Min(1)] public int scoreAttackTurns = 20;
        [Tooltip("残りの本数がこの本数以下になったら「残りわずか」の SE を鳴らす（0 で鳴らさない）")]
        [Min(0)] public int fewTurnsWarning = 3;
        [Tooltip("残りの本数がこの本数以下になったら、BGM を Sound の scoreAttackFinaleBgm に切り替える（0 で切り替えない）")]
        [Min(0)] public int finaleBgmTurns = 5;

        [Header("自機の HP がわずか（この割合以下に下がったら SE を鳴らす。0 で鳴らさない）")]
        [Range(0f, 1f)] public float lowHpRatio = 0.3f;

        [Header("設定画面の初期値（まだ一度も設定を変えていない時の値。0〜1）")]
        [Range(0f, 1f)] public float defaultBgmVolume = 0.8f;
        [Range(0f, 1f)] public float defaultSeVolume = 0.8f;

        [Header("設定画面の「カーソルの色」の候補（先頭が既定。ゲーム内カーソルの塗りの画像にこの色を掛ける。縁取りには掛けない）")]
        [Tooltip("並べた順に設定画面へ色見本を出す。初期値は 白・赤・水色・黄")]
        public Color[] cursorColors =
        {
            new Color32(245, 245, 245, 255), // 白
            new Color32(233, 72, 63, 255), // 赤
            new Color32(79, 208, 232, 255), // 水色
            new Color32(247, 220, 110, 255), // 黄
        };

        [Header("設定画面の「カーソルの大きさ」の段階（2 番目が既定＝標準）")]
        [Tooltip("並べた順に設定画面へ出す。pixelScale は 1920x1080 で 1 ドットを何ピクセルで描くか（整数にするとドットがそろう）。Skin の cursorStyles の size が 2 倍の時の大きさ")]
        public CursorSizeStep[] cursorSizes =
        {
            new CursorSizeStep { displayName = "小", pixelScale = 1f },
            new CursorSizeStep { displayName = "標準", pixelScale = 2f },
            new CursorSizeStep { displayName = "大", pixelScale = 3f },
            new CursorSizeStep { displayName = "特大", pixelScale = 4f },
        };

        [Header("線")]
        [Tooltip("線の太さ（マス単位）。仕様は 1/3")]
        [Range(0.05f, 1f)] public float lineThickness = 1f / 3f;
        [Tooltip("始点と終点がこの距離（マス単位）以下なら「押してすぐ離した」とみなし、始点の1マスだけ消す")]
        [Min(0f)] public float tapThreshold = 0.1f;

        [Header("連鎖倍率（1連鎖 × base、以降 1 連鎖ごとに + step）")]
        [Min(0f)] public float chainBaseMultiplier = 1.0f;
        [Min(0f)] public float chainStepMultiplier = 0.5f;

        [Header("難易度ごとの色数（赤・青・黄・緑・紫・水色 の先頭から使う）")]
        [Range(3, 6)] public int easyColorCount = 4;
        [Range(3, 6)] public int normalColorCount = 5;
        [Range(3, 6)] public int hardColorCount = 6;

        [Header("むずかしいの敵の強さ（enemies の HP・攻撃力に掛ける倍率。かんたん・ふつうは enemies のまま）")]
        [Min(0.1f)] public float hardEnemyHpRate = 1.6f;
        [Min(0f)] public float hardEnemyAttackRate = 2f;

        [Header("演出の時間（秒）")]
        [Min(0f)] public float clearTime = 0.25f;
        [Min(0f)] public float fallTime = 0.3f;
        [Min(0f)] public float chainPause = 0.15f;
        [Min(0f)] public float playerAttackTime = 0.45f;
        [Min(0f)] public float enemyAttackTime = 0.45f;
        [Min(0f)] public float enemyChangeTime = 0.7f;

        [Header("乱数（0 なら毎回ちがう盤面）")]
        public int randomSeed;

        /// <summary>カーソルの色の候補の index 番目（範囲外・候補が空なら先頭、それも無ければ白）。</summary>
        public Color CursorColor(int index)
        {
            if (cursorColors == null || cursorColors.Length == 0) return Color.white;
            return cursorColors[index >= 0 && index < cursorColors.Length ? index : 0];
        }

        /// <summary>カーソルの大きさの段階として使う番号（範囲外なら既定＝標準。段階が少なくて標準も無ければ先頭）。</summary>
        public int CursorSizeIndex(int index)
        {
            int count = cursorSizes != null ? cursorSizes.Length : 0;
            if (index >= 0 && index < count) return index;
            return GameSettings.DefaultCursorSizeIndex < count ? GameSettings.DefaultCursorSizeIndex : 0;
        }

        /// <summary>
        /// Skin の cursorStyles の size に掛ける倍率（標準＝ 1）。範囲外の番号は標準、段階が空・倍率が 0 以下なら 1。
        /// </summary>
        public float CursorSizeFactor(int index)
        {
            if (cursorSizes == null || cursorSizes.Length == 0) return 1f;
            var step = cursorSizes[CursorSizeIndex(index)];
            return step != null && step.pixelScale > 0f ? step.pixelScale / CursorSizeStep.BasePixelScale : 1f;
        }

        public int ColorCount(Difficulty d)
        {
            switch (d)
            {
                case Difficulty.Easy: return easyColorCount;
                case Difficulty.Hard: return hardColorCount;
                default: return normalColorCount;
            }
        }

        public BattleParams ToBattleParams(Difficulty difficulty)
        {
            var p = new BattleParams
            {
                PlayerMaxHp = playerMaxHp,
                ColorCount = Mathf.Clamp(ColorCount(difficulty), 1, Board.MaxColors),
                LineThickness = lineThickness,
                TapThreshold = tapThreshold,
                DamageRule = new DamageRule(chainBaseMultiplier, chainStepMultiplier),
            };
            bool hard = difficulty == Difficulty.Hard;
            foreach (var e in enemies)
            {
                int hp = hard ? Mathf.Max(1, Mathf.RoundToInt(e.maxHp * hardEnemyHpRate)) : e.maxHp;
                int attack = hard ? Mathf.Max(0, Mathf.RoundToInt(e.attack * hardEnemyAttackRate)) : e.attack;
                p.Enemies.Add(new EnemyParams(e.displayName, hp, attack, e.attackInterval));
            }
            return p;
        }

        public ScoreAttackParams ToScoreAttackParams(Difficulty difficulty) => new ScoreAttackParams
        {
            TurnLimit = Mathf.Max(1, scoreAttackTurns),
            ColorCount = Mathf.Clamp(ColorCount(difficulty), 1, Board.MaxColors),
            LineThickness = lineThickness,
            TapThreshold = tapThreshold,
            ScoreRule = new DamageRule(chainBaseMultiplier, chainStepMultiplier),
        };

        /// <summary>演出時間をすべて 0 にする（テスト用）。</summary>
        public void SetAllAnimationTimes(float seconds)
        {
            clearTime = fallTime = chainPause = playerAttackTime = enemyAttackTime = enemyChangeTime = seconds;
        }
    }
}
