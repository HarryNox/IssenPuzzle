using System;
using UnityEngine;

namespace LineBattle.Game
{
    /// <summary>
    /// 自機のキャラ 1 人。ポーズの画像はすべて同じ大きさのキャンバスで描く（ポーズを替えても位置がずれないように）。
    /// idle 以外が空なら idle を使う。
    /// </summary>
    [Serializable]
    public sealed class CharacterSprites
    {
        [Tooltip("キャラ選択の画面に出す名前")] public string displayName = "";
        [Tooltip("待機")] public Sprite idle;
        [Tooltip("攻撃（空なら待機）")] public Sprite attack;
        [Tooltip("被ダメージ（空なら待機）")] public Sprite damaged;
        [Tooltip("クリア・スコアアタックの終了（リザルト。空なら待機）")] public Sprite clear;
        [Tooltip("ゲームオーバー（リザルト。空なら待機）")] public Sprite gameOver;
        [Tooltip("キャラの後ろに重ねるボール（任意。空なら描かない）")] public Sprite ball;
        [Tooltip("必殺技のカットインの絵（空なら攻撃のポーズ）")] public Sprite cutIn;

        public Sprite PoseSprite(CharacterPose pose)
        {
            var s = Slot(pose);
            return s != null ? s : idle;
        }

        private Sprite Slot(CharacterPose pose)
        {
            switch (pose)
            {
                case CharacterPose.Attack: return attack;
                case CharacterPose.Damaged: return damaged;
                case CharacterPose.Clear: return clear;
                case CharacterPose.GameOver: return gameOver;
                default: return idle;
            }
        }
    }

    [Serializable]
    public sealed class EnemySprites
    {
        public Sprite idle;
        public Sprite attack;
        public Sprite damaged;
        public Sprite defeated;
    }

    /// <summary>
    /// ゲーム内カーソルの 1 種類。下に塗り（fill：設定の「カーソルの色」を掛ける。白で描く）、上に縁取り（outline：色を掛けない）を
    /// 同じ大きさで重ねて描く。fill が空なら outline の 1 枚だけを色なしで描く。fill と outline は同じ大きさ・同じクリック位置にそろえる。
    /// </summary>
    [Serializable]
    public sealed class CursorStyle
    {
        [Tooltip("設定画面に出す名前")] public string displayName = "";
        [Tooltip("塗り（白で描く。選んだ色を掛ける）。Sprite (2D and UI)・ドット絵なら Filter Mode = Point / Compression = None")]
        public Sprite fill;
        [Tooltip("縁取り（色を変えない。塗りの上に描く）。塗りが空ならこの 1 枚がカーソル全体")]
        public Sprite outline;
        [Tooltip("マウスのボタンを押している間の塗り（空なら fill のまま）")] public Sprite fillPressed;
        [Tooltip("マウスのボタンを押している間の縁取り（空なら outline のまま）")] public Sprite outlinePressed;
        [Tooltip("クリック位置（画像の左上からのピクセル。画像の大きさに対する位置で合わせるので、表示の大きさを変えてもずれない）")]
        public Vector2 hotspot;
        [Tooltip("設定の「カーソルの大きさ」が標準（2 倍）の時の表示の大きさ（1920x1080 の画面でのピクセル。ドット絵なら画像の 2 倍にする）。0 なら標準の時に画像そのままの大きさ")]
        public Vector2 size;

        /// <summary>大きさ・クリック位置の基準の画像（縁取りがあれば縁取り、無ければ塗り）。両方空なら null。</summary>
        public Sprite Reference => outline != null ? outline : fill;
    }

    [Serializable]
    public sealed class ButtonSprites
    {
        [Tooltip("入れると、標準のボタン＋文字の代わりにこの画像だけを表示する")]
        public Sprite normal;
        public Sprite pressed;
    }

    /// <summary>
    /// 見た目の素材（Sprite）をすべてここに集める。Assets/Settings/Skin.asset のスロットに画像を入れれば切り替わる。
    /// 初期状態はすべて空。空のスロットは、背景・枠・飾りなら何も描かず、遊ぶのに必要な物だけ単色で表示する。
    /// </summary>
    [CreateAssetMenu(menuName = "LineBattle/Skin (Sprites)", fileName = "Skin")]
    public sealed class SkinConfig : ScriptableObject
    {
        [Header("ブロック（赤・青・黄・緑・紫・水色 の順）128x128")]
        public Sprite[] blocks = new Sprite[6];

        [Header("自機のキャラ（キャラ選択の画面に並ぶ順。先頭が既定。1 人だけなら選ぶ画面は出ない）ドット絵 112x96 など（340x300 に収まる最大の整数倍で表示）")]
        public CharacterSprites[] characters =
        {
            new CharacterSprites { displayName = "サクラ" },
            new CharacterSprites { displayName = "ワカバ" },
        };

        [Header("敵（GameConfig の enemies と同じ順：ちょうちん・しずく・ひとだま・かべくん・おに・うらおに）ドット絵 80x80 / 120x120 など。4 ポーズは同じ大きさのキャンバスで描く")]
        public EnemySprites[] enemies =
        {
            new EnemySprites(), new EnemySprites(), new EnemySprites(),
            new EnemySprites(), new EnemySprites(), new EnemySprites(),
        };
        [Tooltip("敵のドット絵を何倍で出すか（360x360 に収まらない時は収まる整数倍まで下げる）。3 なら自機と同じドットの大きさ")]
        [Range(1, 8)] public int enemyPixelScale = 3;

        [Header("背景")]
        [Tooltip("左のバトルゾーン 480x1080")] public Sprite battleBackground;
        [Tooltip("右のパズルゾーン 1440x1080")] public Sprite puzzleBackground;
        [Tooltip("7x7 盤面の枠 940x940")] public Sprite boardFrame;
        [Tooltip("タイトル画面 1920x1080（難易度選択・リザルトも同じ画像）")] public Sprite titleBackground;
        [Tooltip("スコアアタックの左のゾーン 480x1080")] public Sprite scoreZoneBackground;
        [Tooltip("キャラ選択の画面 1920x1080")] public Sprite characterSelectBackground;
        [Tooltip("「チュートリアルをプレイする？」の画面 1920x1080")] public Sprite tutorialConfirmBackground;
        [Tooltip("クレジット画面 1920x1080")] public Sprite creditsBackground;
        [Tooltip("設定画面 1920x1080")] public Sprite settingsBackground;

        [Header("パネル（空なら描かない）")]
        [Tooltip("「チュートリアルをプレイする？」の文字とボタンの後ろ 1200x600")] public Sprite tutorialConfirmPanel;
        [Tooltip("チュートリアルの吹き出しの枠（9 スライス。Sprite Editor で Border を付ける。1 ドット = 画面の 4px。空ならコードで描いたドット調の枠）")] public Sprite tutorialBubble;
        [Tooltip("吹き出しのしっぽ（左向き。右端の 1 ドットが枠に重なる。1 ドット = 画面の 4px。空ならコードで描いたしっぽ）6x9 など")] public Sprite tutorialBubbleTail;
        [Tooltip("クレジットの文章の後ろ 1400x700")] public Sprite creditsPanel;

        [Header("HP バー 400x40（中身は横に伸び縮みする。枠は 220x40 でも使うので、Sprite Editor で Border を付けると 9 スライスになる）")]
        public Sprite hpBarFrame;
        public Sprite hpBarFillPlayer;
        public Sprite hpBarFillEnemy;

        [Header("敵の「あと○」を載せる札 160x64")]
        public Sprite countPlate;

        [Header("消去予告（消えるマスに重ねる枠）128x128")]
        public Sprite previewFrame;

        [Header("引いている線 64x32（横に伸ばす）")]
        public Sprite line;

        [Header("エフェクト 256x256")]
        [Tooltip("ブロックが消える瞬間")] public Sprite clearEffect;
        [Tooltip("自機の攻撃の弾")] public Sprite attackProjectile;
        [Tooltip("ヒット")] public Sprite attackHit;

        [Header("ボタン（共通。文字はボタン名を重ねる。空なら Unity 標準のボタン）400x120")]
        public Sprite buttonNormal;
        public Sprite buttonPressed;

        [Header("ボタン（個別。normal を入れると文字なしでその画像を使う）")]
        public ButtonSprites startButton = new ButtonSprites();
        public ButtonSprites easyButton = new ButtonSprites();
        public ButtonSprites normalButton = new ButtonSprites();
        public ButtonSprites hardButton = new ButtonSprites();
        public ButtonSprites retryButton = new ButtonSprites();
        public ButtonSprites titleButton = new ButtonSprites();
        public ButtonSprites scoreAttackButton = new ButtonSprites();
        public ButtonSprites battleButton = new ButtonSprites();
        public ButtonSprites creditsButton = new ButtonSprites();
        public ButtonSprites settingsButton = new ButtonSprites();
        [Tooltip("キャラ選択の「決定」")] public ButtonSprites characterDecideButton = new ButtonSprites();
        [Tooltip("難易度選択・キャラ選択・クレジット・設定の「戻る」")] public ButtonSprites backButton = new ButtonSprites();
        [Tooltip("「チュートリアルをプレイする？」の「する」")] public ButtonSprites tutorialYesButton = new ButtonSprites();
        [Tooltip("「チュートリアルをプレイする？」の「しない」")] public ButtonSprites tutorialNoButton = new ButtonSprites();
        [Tooltip("チュートリアルの「次へ」（220x90）")] public ButtonSprites tutorialNextButton = new ButtonSprites();
        [Tooltip("チュートリアルの最後のステップの「はじめる」（220x90。空なら「次へ」の画像のまま）")] public ButtonSprites tutorialStartButton = new ButtonSprites();
        [Tooltip("チュートリアルの「スキップ」（220x90）")] public ButtonSprites tutorialSkipButton = new ButtonSprites();

        [Header("設定画面のスライダー・トグル／クレジットのスクロールバー（空なら Unity 標準 UI の見た目）")]
        [Tooltip("スライダーの溝 600x40")] public Sprite sliderBackground;
        [Tooltip("スライダーの中身（横に伸び縮みする）")] public Sprite sliderFill;
        [Tooltip("スライダーのつまみ 60x60")] public Sprite sliderHandle;
        [Tooltip("トグルの枠 48x48")] public Sprite toggleBackground;
        [Tooltip("トグルのチェック 48x48")] public Sprite toggleCheckmark;
        [Tooltip("スクロールバーの溝")] public Sprite scrollbarBackground;
        [Tooltip("スクロールバーのつまみ")] public Sprite scrollbarHandle;

        [Header("文字の画像（ロゴは空なら表示しない。CLEAR / GAME OVER / ハイスコア更新 は空なら標準の文字）")]
        [Tooltip("タイトルロゴ 1200x400")] public Sprite titleLogo;
        [Tooltip("CLEAR 1000x300")] public Sprite resultClear;
        [Tooltip("GAME OVER 1000x300")] public Sprite resultGameOver;
        [Tooltip("スコアアタックのリザルトの「ハイスコア更新」1000x150")] public Sprite resultNewRecord;

        [Header("ゲーム内カーソルの種類（設定画面で選ぶ。先頭が既定。設定の「ゲーム内カーソルの適用」が ON で、選んだ種類の fill か outline が入っている時だけ使う。両方空なら OS のカーソルのまま）")]
        public CursorStyle[] cursorStyles =
        {
            new CursorStyle { displayName = "刀", size = new Vector2(40, 40) },
            new CursorStyle { displayName = "矢印", size = new Vector2(32, 32) },
        };
        [Tooltip("ON：画面の解像度に合わせて拡大縮小（1920x1080 の時に種類ごとの size）。OFF：解像度に関係なく常に同じピクセル数")]
        public bool cursorScalesWithScreen = true;

        [Header("設定画面の「カーソルの色」の色見本（空なら Unity 標準 UI の Background / Checkmark。色見本には候補の色を掛けるので白で描く）")]
        [Tooltip("色見本の四角 56x56")] public Sprite cursorColorSwatch;
        [Tooltip("選んでいる色見本に重ねる印 56x56")] public Sprite cursorColorCheckmark;

        [Header("一時停止（空なら描かない／Unity 標準のボタン）")]
        [Tooltip("プレイ中の「ポーズ」ボタン（220x90）")] public ButtonSprites pauseButton = new ButtonSprites();
        [Tooltip("一時停止中の背景 1920x1080")] public Sprite pauseBackground;
        [Tooltip("一時停止のボタンの後ろ 700x760")] public Sprite pausePanel;
        [Tooltip("「再開」")] public ButtonSprites pauseResumeButton = new ButtonSprites();
        [Tooltip("「リトライ」")] public ButtonSprites pauseRetryButton = new ButtonSprites();
        [Tooltip("「タイトルへ」")] public ButtonSprites pauseTitleButton = new ButtonSprites();
        [Tooltip("「設定」")] public ButtonSprites pauseSettingsButton = new ButtonSprites();

        [Header("必殺技（空なら今ある画像・コードで描いた物で代わりに出す）")]
        [Tooltip("ゲージの枠（縦 560x48 に伸ばす。Border を付けると 9 スライス。空なら hpBarFrame を縦にして使う）")] public Sprite specialGaugeFrame;
        [Tooltip("ゲージの中身（下から伸びる。空なら hpBarFillPlayer を縦にして使う）")] public Sprite specialGaugeFill;
        [Tooltip("カットインの帯 1920x300（空ならコードで描いた藍の帯）")] public Sprite cutInBand;
        [Tooltip("ワカバの必殺技で減った色のブロックに重ねる印 96x96（空なら赤い「×」の文字）")] public Sprite colorBanMark;

        [Header("リザルト・難易度選択の追加（空なら描かない）")]
        [Tooltip("リザルトの文字（スコア・最大連鎖など）の後ろ 1200x560")] public Sprite resultPanel;
        [Tooltip("難易度選択のハイスコア表示の後ろ 360x80（1 行ごと）")] public Sprite highScorePlate;

        [Header("フォント（空なら OS の標準フォント）")]
        public Font font;
        [Tooltip("ドットフォントの 1 文字のドット数（DotGothic16 なら 16）。文字の大きさを、その倍数の近い方に丸める（ドットの幅がそろう）。0 なら丸めない")]
        [Min(0)] public int fontDotSize;
        [Tooltip("白い文字の縁取りの色（背景が明るくても読めるように。太さは文字の 1 ドット）。fontDotSize が 0 か、この色が透明なら付けない")]
        public Color fontOutlineColor = Color.clear;

        /// <summary>カーソルの種類の index 番目（範囲外なら先頭。一覧が空なら null）。</summary>
        public CursorStyle CursorStyle(int index)
        {
            if (cursorStyles == null || cursorStyles.Length == 0) return null;
            return cursorStyles[index >= 0 && index < cursorStyles.Length ? index : 0];
        }

        public int CharacterCount => characters != null ? characters.Length : 0;

        /// <summary>index 番目のキャラ（範囲外なら先頭。一覧が空なら画像なしのキャラ）。</summary>
        public CharacterSprites Character(int index)
        {
            if (CharacterCount == 0) return new CharacterSprites();
            return characters[index >= 0 && index < characters.Length ? index : 0] ?? new CharacterSprites();
        }

        public Sprite Block(int colorIndex) =>
            blocks != null && colorIndex >= 0 && colorIndex < blocks.Length ? blocks[colorIndex] : null;

        public EnemySprites Enemy(int index)
        {
            if (enemies == null || enemies.Length == 0) return new EnemySprites();
            return enemies[Mathf.Clamp(index, 0, enemies.Length - 1)] ?? new EnemySprites();
        }
    }
}
