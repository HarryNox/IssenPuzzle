using System;
using UnityEngine;

namespace LineBattle.Game
{
    [Serializable]
    public sealed class PlayerSprites
    {
        public Sprite idle;
        public Sprite attack;
        public Sprite damaged;
    }

    [Serializable]
    public sealed class EnemySprites
    {
        public Sprite idle;
        public Sprite attack;
        public Sprite damaged;
        public Sprite defeated;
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

        [Header("自機 512x512")]
        public PlayerSprites player = new PlayerSprites();

        [Header("敵（雑魚A・雑魚B・ボス の順）512x512 / ボス 768x768")]
        public EnemySprites[] enemies = { new EnemySprites(), new EnemySprites(), new EnemySprites() };

        [Header("背景")]
        [Tooltip("左のバトルゾーン 480x1080")] public Sprite battleBackground;
        [Tooltip("右のパズルゾーン 1440x1080")] public Sprite puzzleBackground;
        [Tooltip("7x7 盤面の枠 940x940")] public Sprite boardFrame;
        [Tooltip("タイトル画面 1920x1080")] public Sprite titleBackground;

        [Header("HP バー 400x40（中身は横に伸び縮みする）")]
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

        [Header("文字の画像（ロゴは空なら表示しない。CLEAR / GAME OVER は空なら標準の文字）")]
        [Tooltip("タイトルロゴ 1200x400")] public Sprite titleLogo;
        [Tooltip("CLEAR 1000x300")] public Sprite resultClear;
        [Tooltip("GAME OVER 1000x300")] public Sprite resultGameOver;

        [Header("フォント（空なら OS の標準フォント）")]
        public Font font;

        public Sprite Block(int colorIndex) =>
            blocks != null && colorIndex >= 0 && colorIndex < blocks.Length ? blocks[colorIndex] : null;

        public EnemySprites Enemy(int index)
        {
            if (enemies == null || enemies.Length == 0) return new EnemySprites();
            return enemies[Mathf.Clamp(index, 0, enemies.Length - 1)] ?? new EnemySprites();
        }
    }
}
