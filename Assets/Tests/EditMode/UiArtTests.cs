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
    /// <summary>UI のドット絵（Assets/Art/UI/）と、Skin.asset への割り当て。</summary>
    public class UiArtTests
    {
        private const string UiDir = "Assets/Art/UI";

        private static SkinConfig Skin => AssetDatabase.LoadAssetAtPath<SkinConfig>("Assets/Settings/Skin.asset");

        /// <summary>Skin の UI のスロット（名前と画像）。ブロック・キャラ・敵は別のテストで確かめる。</summary>
        private static IEnumerable<(string name, Sprite sprite)> Slots()
        {
            var skin = Skin;
            foreach (var f in typeof(SkinConfig).GetFields())
            {
                if (f.FieldType == typeof(Sprite)) yield return (f.Name, (Sprite)f.GetValue(skin));
                if (f.FieldType != typeof(ButtonSprites)) continue;
                var b = (ButtonSprites)f.GetValue(skin);
                yield return (f.Name + ".normal", b.normal);
                yield return (f.Name + ".pressed", b.pressed);
            }
            for (int i = 0; i < skin.cursorStyles.Length; i++)
            {
                yield return ($"cursorStyles[{i}].fillPressed", skin.cursorStyles[i].fillPressed);
                yield return ($"cursorStyles[{i}].outlinePressed", skin.cursorStyles[i].outlinePressed);
            }
        }

        private static readonly string[] FallbackSlots = { "specialGaugeFrame", "specialGaugeFill", "cutInBand", "colorBanMark" };

        [Test]
        public void Every_ui_slot_is_filled()
        {
            var empty = Slots().Where(s => s.sprite == null && !FallbackSlots.Contains(s.name)).Select(s => s.name).ToList();
            Debug.Log($"[UiArt] 入っているスロット {Slots().Count(s => s.sprite != null)}：\n" +
                      string.Join("\n", Slots().Where(s => s.sprite != null).Select(s => $"{s.name} = {AssetDatabase.GetAssetPath(s.sprite)}")) +
                      $"\n空のスロット {empty.Count}：" + string.Join(", ", empty));
            Assert.That(empty, Is.Empty);
            foreach (var s in Slots().Where(s => s.sprite != null && !BackgroundArtTests.Files.ContainsKey(s.name)))
                Assert.That(AssetDatabase.GetAssetPath(s.sprite), Does.StartWith(UiDir + "/"), s.name);

            // 斬る演出はコードで描いたまま
            var slash = AssetDatabase.LoadAssetAtPath<SlashEffectConfig>("Assets/Resources/SlashEffect.asset");
            Assert.That(slash.slashFrames, Is.Empty);
            Assert.That(slash.cutFrames, Is.Empty);
            Assert.That(slash.sparkFrames, Is.Empty);
        }

        [Test]
        public void Pressed_images_match_the_size_of_normal_images()
        {
            var slots = Slots().ToDictionary(s => s.name, s => s.sprite);
            foreach (var n in slots.Keys.Where(k => k.EndsWith(".normal")))
                Assert.That(slots[n.Replace(".normal", ".pressed")].rect.size, Is.EqualTo(slots[n].rect.size), n);
            Assert.That(Skin.buttonPressed.rect.size, Is.EqualTo(Skin.buttonNormal.rect.size));
            Assert.That(Skin.buttonPressed.border, Is.EqualTo(Skin.buttonNormal.border));
            foreach (var c in Skin.cursorStyles)
            {
                Assert.That(c.fillPressed.rect.size, Is.EqualTo(c.fill.rect.size), c.displayName);
                Assert.That(c.outlinePressed.rect.size, Is.EqualTo(c.outline.rect.size), c.displayName);
            }
        }

        private static IEnumerable<string> UiPngs() => Directory.GetFiles(UiDir, "*.png", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/'));

        [TestCaseSource(nameof(UiPngs))]
        public void Ui_png_is_pixel_art(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(PixelArtImporter.IsPixelArt(importer), Is.True, "Point・圧縮なし・mipmap なし");

            var tex = new Texture2D(2, 2);
            Assert.That(tex.LoadImage(File.ReadAllBytes(path)), Is.True);
            var px = tex.GetPixels32();
            int w = tex.width, h = tex.height;
            Object.DestroyImmediate(tex);
            Assert.That(px.All(p => p.a == 0 || p.a == 255), Is.True, "アルファは 0 か 255（にじみなし）");
            Assert.That(px.Where(p => p.a == 255).Select(p => (p.r << 16) | (p.g << 8) | p.b).Distinct().Count(), Is.LessThanOrEqualTo(32), "色数");

            int min = MinRun(px, w, h);
            string folder = path.Split('/')[3];
            int dot = folder == "Cursor" || path.Contains("tutorial_bubble") ? 1   // ゲームが拡大する
                : path.Contains("board_frame") || path.Contains("hp_bar_frame") ? 2
                : folder == "Buttons" || path.Contains("scrollbar") ? 3            // ボタンの文字だけ 3px
                : path.Contains("clear_effect") ? 8                                // 半分の大きさで出る
                : path.Contains("app_icon") ? 16 : 4;
            Assert.That(min, Is.GreaterThanOrEqualTo(dot), $"1 ドット = {dot}px");
        }

        /// <summary>同じ色が続く長さの最小（縦・横。画像の端にかかる余白は数えない）。</summary>
        private static int MinRun(Color32[] px, int w, int h)
        {
            int min = int.MaxValue;
            bool Same(Color32 a, Color32 b) => a.a == b.a && (a.a == 0 || (a.r == b.r && a.g == b.g && a.b == b.b));
            for (int y = 0; y < h; y++)
                for (int x = 0, start = 0; x < w; x++)
                    if (x + 1 == w || !Same(px[y * w + x], px[y * w + x + 1]))
                    {
                        if ((start > 0 && x + 1 < w) || px[y * w + x].a != 0) min = Mathf.Min(min, x + 1 - start);
                        start = x + 1;
                    }
            for (int x = 0; x < w; x++)
                for (int y = 0, start = 0; y < h; y++)
                    if (y + 1 == h || !Same(px[y * w + x], px[(y + 1) * w + x]))
                    {
                        if ((start > 0 && y + 1 < h) || px[y * w + x].a != 0) min = Mathf.Min(min, y + 1 - start);
                        start = y + 1;
                    }
            return min;
        }

        private static Color32[] LoadPixels(string path, out int w, out int h)
        {
            var tex = new Texture2D(2, 2);
            Assert.That(tex.LoadImage(File.ReadAllBytes(path)), Is.True, path);
            var px = tex.GetPixels32();
            w = tex.width;
            h = tex.height;
            Object.DestroyImmediate(tex);
            return px;
        }

        [Test]
        public void Title_logo_is_transparent_pixel_art_clear_of_the_moon()
        {
            const string path = UiDir + "/Logo/title_logo.png";
            Assert.That(AssetDatabase.GetAssetPath(Skin.titleLogo), Is.EqualTo(path));
            Assert.That(Skin.titleLogo.rect.size, Is.EqualTo(new Vector2(1200, 400)));
            var logo = LoadPixels(path, out int w, out int h);
            Assert.That(logo.Count(p => p.a == 0), Is.GreaterThan(w * h / 2), "透過");
            Assert.That(logo.Where(p => p.a == 255).Select(p => (p.r << 16) | (p.g << 8) | p.b).Distinct().Count(), Is.LessThanOrEqualTo(10), "色数");
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (!logo[y * w + x].Equals(logo[(y - y % 4) * w + x - x % 4]))
                        Assert.Fail($"1 ドット = 4px になっていない ({x}, {y})");

            var bg = LoadPixels("Assets/Art/Backgrounds/title_background.png", out int bw, out _);
            var moon = new Color32(0xc8, 0xba, 0x8c, 255);
            int ox = 960 - w / 2, oy = 760 - h / 2;
            var moonPx = Enumerable.Range(0, bg.Length).Where(i => bg[i].Equals(moon)).Select(i => new Vector2(i % bw, i / bw)).ToList();
            Assert.That(moonPx, Is.Not.Empty);
            var center = new Vector2(moonPx.Average(m => m.x), moonPx.Average(m => m.y));
            float radius = moonPx.Max(m => Vector2.Distance(m, center));
            float nearest = float.MaxValue;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (logo[y * w + x].a == 255)
                        nearest = Mathf.Min(nearest, Vector2.Distance(center, new Vector2(ox + x, oy + y)) - radius);
            Debug.Log($"[UiArt] ロゴと月の間 {nearest:0}px");
            Assert.That(nearest, Is.GreaterThanOrEqualTo(64f), "月と重ならない");
        }

        [Test]
        public void Font_is_dot_gothic_with_its_license()
        {
            Assert.That(AssetDatabase.GetAssetPath(Skin.font), Is.EqualTo(UiDir + "/Font/DotGothic16-Regular.ttf"));
            Assert.That(File.Exists(UiDir + "/Font/OFL.txt"), Is.True, "ライセンスを同梱する");
            Assert.That(Skin.fontDotSize, Is.EqualTo(16));
        }

        [Test]
        public void App_icon_is_set()
        {
            var icons = PlayerSettings.GetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, IconKind.Any);
            Assert.That(icons.Length, Is.GreaterThan(0));
            Assert.That(AssetDatabase.GetAssetPath(icons[0]), Is.EqualTo(UiDir + "/Icon/app_icon.png"));
            Assert.That(new Vector2(icons[0].width, icons[0].height), Is.EqualTo(new Vector2(1024, 1024)));
        }
    }
}
