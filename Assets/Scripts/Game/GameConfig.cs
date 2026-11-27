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

    [Serializable]
    public sealed class SpecialConfig
    {
        public SpecialKind kind = SpecialKind.MettaSlash;
        public string displayName = "必殺技";

        public SpecialConfig() { }

        public SpecialConfig(SpecialKind kind, string name)
        {
            this.kind = kind;
            displayName = name;
        }
    }

    [Serializable]
    public sealed class SpecialTuning
    {
        [Tooltip("サクラ（MettaSlash）が斬るマスの数（49 で盤面全部）")]
        [Range(1, 49)] public int sakuraSlashCells = 20;
        [Tooltip("ワカバ（ColorBan）の色が減っている手数")]
        [Min(1)] public int wakabaBanTurns = 2;
        [Tooltip("ON：ワカバが色を変えたブロックはランダムな色になり、そろえばすぐ連鎖する。OFF：なるべくそろわない色に変える")]
        public bool wakabaRecolorMakesChains = true;

        public SpecialTuning() { }

        public SpecialTuning(int slashCells, int banTurns, bool recolorMakesChains)
        {
            sakuraSlashCells = slashCells;
            wakabaBanTurns = banTurns;
            wakabaRecolorMakesChains = recolorMakesChains;
        }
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

        [Header("設定画面の「カーソルの大きさ」のスライダー（1920x1080 で 1 ドットを何ピクセルで描くか。1 刻み。既定は最大）")]
        [Tooltip("スライダーの左端。2 = Skin の cursorStyles の size のまま（刀 40x40・矢印 32x32）")]
        [Min(1)] public int cursorMinPixelScale = 2;
        [Tooltip("スライダーの右端（既定の大きさ）")]
        [Min(1)] public int cursorMaxPixelScale = 7;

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

        [Header("必殺技（Skin の characters と同じ順。ブロックを消した数でゲージが溜まり、満タンで自動発動）")]
        public SpecialConfig[] specials =
        {
            new SpecialConfig(SpecialKind.MettaSlash, "桜花乱れ斬り"),
            new SpecialConfig(SpecialKind.ColorBan, "若葉染め"),
        };
        [Tooltip("ゲージが満タンになるまでに消すブロックの数（線・連鎖で消した数。必殺技で消した数は数えない）")]
        [Min(1)] public int specialGaugeMax = 100;
        [Tooltip("むずかしいのバトルだけ、specialGaugeMax に掛ける倍率（四捨五入）")]
        [Min(0.1f)] public float hardBattleSpecialGaugeRate = 4f;
        public SpecialTuning easySpecial = new SpecialTuning(49, 1, false);
        public SpecialTuning normalSpecial = new SpecialTuning(21, 1, true);
        public SpecialTuning hardSpecial = new SpecialTuning(10, 2, true);
        [Tooltip("ゲージが満タンになってからカットインが出るまでの秒数")]
        [Min(0f)] public float specialReadyPause = 0.3f;
        [Tooltip("カットインの秒数")]
        [Min(0f)] public float cutInTime = 1.2f;
        [Tooltip("サクラの斬撃が 1 本ずつ走り出す間隔（秒。全部で 0.8 秒を超えないよう詰める）")]
        [Min(0f)] public float specialSlashInterval = 0.05f;
        [Tooltip("ワカバの色が変わる秒数")]
        [Min(0f)] public float recolorTime = 0.5f;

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

        /// <summary>Skin の cursorStyles の size が 1 ドットの何ピクセルか（同梱の刀 40x40・矢印 32x32 は 2 倍）。</summary>
        public const int CursorBasePixelScale = 2;

        public int CursorMaxPixelScale => Mathf.Max(1, cursorMinPixelScale, cursorMaxPixelScale);
        public int CursorMinPixelScale => Mathf.Clamp(cursorMinPixelScale, 1, CursorMaxPixelScale);

        /// <summary>保存されていた倍率をスライダーの範囲に収めた物（0 以下＝保存されていない・壊れた値は最大）。</summary>
        public int CursorPixelScale(int saved) => saved > 0 ? Mathf.Clamp(saved, CursorMinPixelScale, CursorMaxPixelScale) : CursorMaxPixelScale;

        /// <summary>Skin の cursorStyles の size に掛ける倍率（1 ドット 2 ピクセルの時に 1）。</summary>
        public float CursorSizeFactor(int saved) => CursorPixelScale(saved) / (float)CursorBasePixelScale;

        public int ColorCount(Difficulty d)
        {
            switch (d)
            {
                case Difficulty.Easy: return easyColorCount;
                case Difficulty.Hard: return hardColorCount;
                default: return normalColorCount;
            }
        }

        public SpecialConfig Special(int characterIndex)
        {
            if (specials == null || specials.Length == 0) return new SpecialConfig(SpecialKind.None, "");
            return specials[characterIndex >= 0 && characterIndex < specials.Length ? characterIndex : 0] ?? new SpecialConfig(SpecialKind.None, "");
        }

        public SpecialTuning SpecialTuning(Difficulty d) =>
            (d == Difficulty.Easy ? easySpecial : d == Difficulty.Hard ? hardSpecial : normalSpecial) ?? new SpecialTuning();

        public int SpecialGaugeMax(Difficulty d, GameMode mode) =>
            mode == GameMode.Battle && d == Difficulty.Hard
                ? Mathf.Max(1, Mathf.RoundToInt(specialGaugeMax * hardBattleSpecialGaugeRate))
                : Mathf.Max(1, specialGaugeMax);

        public SpecialParams ToSpecialParams(Difficulty d, GameMode mode, SpecialKind kind)
        {
            var t = SpecialTuning(d);
            return new SpecialParams
            {
                Kind = kind,
                GaugeMax = SpecialGaugeMax(d, mode),
                SlashCells = Mathf.Clamp(t.sakuraSlashCells, 1, Board.DefaultSize * Board.DefaultSize),
                BanTurns = Mathf.Max(1, t.wakabaBanTurns),
                RecolorMakesChains = t.wakabaRecolorMakesChains,
            };
        }

        public BattleParams ToBattleParams(Difficulty difficulty, SpecialKind special = SpecialKind.None)
        {
            var p = new BattleParams
            {
                PlayerMaxHp = playerMaxHp,
                ColorCount = Mathf.Clamp(ColorCount(difficulty), 1, Board.MaxColors),
                LineThickness = lineThickness,
                TapThreshold = tapThreshold,
                DamageRule = new DamageRule(chainBaseMultiplier, chainStepMultiplier),
                Special = ToSpecialParams(difficulty, GameMode.Battle, special),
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

        public ScoreAttackParams ToScoreAttackParams(Difficulty difficulty, SpecialKind special = SpecialKind.None) => new ScoreAttackParams
        {
            Special = ToSpecialParams(difficulty, GameMode.ScoreAttack, special),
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
            specialReadyPause = cutInTime = specialSlashInterval = recolorTime = seconds;
        }
    }
}
