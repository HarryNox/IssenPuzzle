using System.Collections.Generic;
using System.IO;
using System.Linq;
using LineBattle.EditorTools;
using LineBattle.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LineBattle.Tests
{
    /// <summary>背景のドット絵（Assets/Art/Backgrounds/）と、Skin.asset への割り当て。</summary>
    public class BackgroundArtTests
    {
        private const string Dir = "Assets/Art/Backgrounds/";

        /// <summary>Skin のスロット名 → ファイル名と大きさ。</summary>
        public static readonly Dictionary<string, (string file, int w, int h)> Files = new Dictionary<string, (string, int, int)>
        {
            ["titleBackground"] = ("title_background.png", 1920, 1080),
            ["puzzleBackground"] = ("puzzle_background.png", 1440, 1080),
            ["scoreZoneBackground"] = ("score_zone_background.png", 480, 1080),
            ["battleBackground"] = ("battle_background.png", 480, 1080),
            ["characterSelectBackground"] = ("character_select_background.png", 1920, 1080),
            ["tutorialConfirmBackground"] = ("tutorial_confirm_background.png", 1920, 1080),
            ["creditsBackground"] = ("credits_background.png", 1920, 1080),
            ["settingsBackground"] = ("settings_background.png", 1920, 1080),
            ["pauseBackground"] = ("pause_background.png", 1920, 1080),
        };

        private static IEnumerable<string> SlotNames() => Files.Keys;

        [TestCaseSource(nameof(SlotNames))]
        public void Background_slot_has_simple_pixel_art(string slot)
        {
            var (file, w, h) = Files[slot];
            var skin = AssetDatabase.LoadAssetAtPath<SkinConfig>("Assets/Settings/Skin.asset");
            var sprite = (Sprite)typeof(SkinConfig).GetField(slot).GetValue(skin);
            Assert.That(AssetDatabase.GetAssetPath(sprite), Is.EqualTo(Dir + file));
            Assert.That(sprite.rect.size, Is.EqualTo(new Vector2(w, h)));
            Assert.That(sprite.border, Is.EqualTo(Vector4.zero));
            Assert.That(sprite.texture.wrapMode, Is.EqualTo(TextureWrapMode.Clamp), "端の色が画面の外側へ伸びる");
            Assert.That(PixelArtImporter.IsPixelArt((TextureImporter)AssetImporter.GetAtPath(Dir + file)), Is.True, "Point・圧縮なし・mipmap なし");

            var tex = new Texture2D(2, 2);
            Assert.That(tex.LoadImage(File.ReadAllBytes(Dir + file)), Is.True);
            var px = tex.GetPixels32();
            Object.DestroyImmediate(tex);
            Assert.That(px.Length, Is.EqualTo(w * h));
            Assert.That(px.All(p => p.a == 255), Is.True, "不透明");
            Assert.That(px.Select(p => (p.r << 16) | (p.g << 8) | p.b).Distinct().Count(), Is.LessThanOrEqualTo(10), "色数");
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (!px[y * w + x].Equals(px[(y - y % 4) * w + x - x % 4]))
                        Assert.Fail($"1 ドット = 4px になっていない ({x}, {y})");
        }
    }
}
