using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    /// <summary>設定画面の「カーソルの大きさ」（小・標準・大・特大）と、実際に描かれる大きさ・クリック位置。</summary>
    public class CursorSizeTests : PlayModeTestBase
    {
        private const int Standard = 1;
        private const int XLarge = 3;
        private const int Katana = 0;
        private const int Arrow = 1;
        private static readonly int[] Dots = { 20, 16 }; // 刀・矢印の画像の 1 辺
        private static readonly Vector2Int FullHd = new Vector2Int(1920, 1080);

        private static string SizeFile(int size) => new[] { "small", "standard", "large", "xlarge" }[size];

        /// <summary>実際に描いた画面を撮る（左下が原点）。</summary>
        private static Color32[] Render(Camera cam, RenderTexture rt)
        {
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            var pixels = tex.GetPixels32();
            Object.Destroy(tex);
            return pixels;
        }

        /// <summary>2 枚の画面でちがうピクセルを囲む四角（ちがいが無ければ幅 0）。</summary>
        private static RectInt Difference(Color32[] a, Color32[] b, int width)
        {
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
            for (int i = 0; i < a.Length; i++)
            {
                if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) < 12) continue;
                int x = i % width, y = i / width;
                x0 = Mathf.Min(x0, x);
                x1 = Mathf.Max(x1, x);
                y0 = Mathf.Min(y0, y);
                y1 = Mathf.Max(y1, y);
            }
            return x1 < 0 ? new RectInt(0, 0, 0, 0) : new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }

        private void UseScreen(Vector2Int screen, bool scales)
        {
            var skin = Object.Instantiate(_root.Skin);
            _disposables.Add(skin);
            skin.cursorScalesWithScreen = scales;
            Gc.ScreenSize = () => screen;
            _root.Skin = skin;
        }

        // ------------------------------------------------------------ 大きさ・クリック位置

        [UnityTest]
        public IEnumerator Every_size_of_every_style_is_exact_pixels_and_tip_stays_at_the_mouse()
        {
            var mouse = new Vector2(500, 400);
            Gc.PointerPosition = () => mouse;
            Gc.PointerPressed = () => false;
            UseScreen(FullHd, true);
            foreach (int style in new[] { Katana, Arrow })
                for (int size = 0; size < 4; size++)
                {
                    _root.Settings.SetCursorStyleIndex(style);
                    _root.Settings.SetCursorSizeIndex(size);
                    float expected = Dots[style] * (size + 1);
                    // 選んだ瞬間（フレームを待たない）
                    Assert.That(Gc.Image.rectTransform.rect.size, Is.EqualTo(new Vector2(expected, expected)), $"縁取り {style}/{size}");
                    Assert.That(Gc.FillImage.rectTransform.rect.size, Is.EqualTo(new Vector2(expected, expected)), $"塗り {style}/{size}");
                    // 画面の中・四隅。先端の画面座標 = マウスの位置
                    foreach (var p in new[]
                             {
                                 new Vector2(500, 400), new Vector2(0, 0), new Vector2(1919, 0),
                                 new Vector2(0, 1079), new Vector2(1919, 1079),
                             })
                    {
                        mouse = p;
                        Gc.Refresh();
                        Assert.That(Vector2.Distance(Gc.HotspotScreenPosition, p), Is.LessThan(0.01f), $"先端 {style}/{size} {p}");
                        var corners = new Vector3[4];
                        Gc.Image.rectTransform.GetWorldCorners(corners); // Overlay なのでワールド座標 = 画面のピクセル
                        Assert.That(Vector2.Distance(corners[1], p), Is.LessThan(0.01f), $"左上の角（切っ先・矢印の先）{style}/{size} {p}");
                    }
                    yield return null;
                }
        }

        [UnityTest]
        public IEnumerator Custom_hotspot_stays_at_the_mouse_in_every_size()
        {
            var mouse = new Vector2(613, 377);
            Gc.PointerPosition = () => mouse;
            UseScreen(FullHd, true);
            foreach (int style in new[] { Katana, Arrow })
                for (int size = 0; size < 4; size++)
                {
                    _root.Settings.SetCursorStyleIndex(style);
                    _root.Settings.SetCursorSizeIndex(size);
                    Gc.Style.hotspot = new Vector2(5, 7);
                    Gc.Refresh();
                    var corners = new Vector3[4];
                    Gc.Image.rectTransform.GetWorldCorners(corners);
                    var dot = (size + 1) * new Vector2(5, -7);
                    Assert.That(Vector2.Distance((Vector2)corners[1] + dot, mouse), Is.LessThan(0.01f), $"{style}/{size}");
                    Gc.Style.hotspot = Vector2.zero;
                }
            yield return null;
        }

        /// <summary>実際に描いた画面のピクセルで、大きさと先端の位置を確かめる（刀は画像いっぱい・矢印は左の 11x16 ドット）。</summary>
        [UnityTest]
        public IEnumerator Rendered_pixels_match_size_and_tip_in_every_resolution([Values(true, false)] bool scales)
        {
            var cam = _root.UICamera;
            yield return Click("Button_Settings");
            foreach (var res in new[] { new Vector2Int(1280, 720), FullHd, new Vector2Int(2560, 1440) })
            {
                var rt = new RenderTexture(res.x, res.y, 24);
                cam.targetTexture = rt;
                UseScreen(res, scales);
                var mouse = new Vector2(res.x / 16, res.y / 4); // 設定画面の何も無い所
                Gc.PointerPosition = () => mouse;
                Gc.PointerPressed = () => false;
                DrawCursorWithCamera(cam);
                for (int i = 0; i < 3; i++) yield return null;
                _root.Settings.SetUseGameCursor(false);
                yield return null;
                var without = Render(cam, rt);
                _root.Settings.SetUseGameCursor(true);
                float screenScale = scales ? res.y / 1080f : 1f;
                Assert.That(Gc.ScreenScale, Is.EqualTo(screenScale).Within(1e-4), $"{res}");
                foreach (int style in new[] { Katana, Arrow })
                    for (int size = 0; size < 4; size++)
                    {
                        _root.Settings.SetCursorStyleIndex(style);
                        _root.Settings.SetCursorSizeIndex(size);
                        yield return null;
                        float dot = (size + 1) * screenScale;
                        var rect = Gc.Image.rectTransform.rect.size;
                        Assert.That(Vector2.Distance(rect, Vector2.one * (Dots[style] * dot)), Is.LessThan(0.01f), $"{res} {style}/{size}: {rect}");
                        var seen = Difference(without, Render(cam, rt), res.x);
                        var opaque = style == Katana ? new Vector2(20, 20) : new Vector2(11, 16);
                        float tol = dot % 1f == 0f ? 0f : 1f; // ドットが整数倍にならない時だけ端の 1px は丸め
                        var message = $"{res} scales={scales} style={style} size={size}: {seen}";
                        Assert.That(seen.width, Is.EqualTo(opaque.x * dot).Within(tol), message);
                        Assert.That(seen.height, Is.EqualTo(opaque.y * dot).Within(tol), message);
                        Assert.That(seen.xMin, Is.EqualTo(mouse.x).Within(tol), "先端の左端 " + message);
                        Assert.That(seen.yMax, Is.EqualTo(mouse.y).Within(tol), "先端の上端 " + message);
                        Debug.Log($"[CursorSize] {message}");
                    }
                cam.targetTexture = null;
                Object.Destroy(rt);
            }
        }

        [UnityTest]
        public IEnumerator Scale_follows_the_smaller_side_and_inspector_steps()
        {
            Gc.PointerPosition = () => new Vector2(100, 400);
            UseScreen(new Vector2Int(1600, 1200), true);
            _root.Settings.SetCursorSizeIndex(XLarge);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(80f * 1600f / 1920f).Within(0.01f), "4:3 は枠が収まる倍率");
            UseScreen(FullHd, true);
            _config.cursorSizes[XLarge].pixelScale = 6f; // Inspector で倍率を変えたら、その倍率（名前も）
            _config.cursorSizes[XLarge].displayName = "超特大";
            _root.Settings.SetCursorSizeIndex(XLarge);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(120f).Within(0.01f));
            yield return Click("Button_Settings");
            Assert.That(_root.CursorSizeToggles[XLarge].GetComponentInChildren<Text>().text, Is.EqualTo("超特大"));
        }

        // ------------------------------------------------------------ 設定画面

        [UnityTest]
        public IEnumerator Choosing_size_in_settings_applies_immediately_and_is_restored_after_reload()
        {
            Assert.That(_store.HasKey(GameSettings.CursorSizeKey), Is.False);
            UseScreen(FullHd, true);
            yield return Click("Button_Settings");
            var toggles = _root.CursorSizeToggles;
            Assert.That(toggles.Select(t => t.GetComponentInChildren<Text>().text), Is.EqualTo(new[] { "小", "標準", "大", "特大" }));
            Assert.That(toggles.Select(t => t.isOn), Is.EqualTo(new[] { false, true, false, false }), "保存されていなければ標準");
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(40f), "標準は今までと同じ大きさ");

            foreach (int size in new[] { 0, 2, 3, 1, 3 })
            {
                ClickToggle(toggles[size]);
                Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(20f * (size + 1)), "選んだ瞬間に反映");
                Assert.That(_store.GetInt(GameSettings.CursorSizeKey, -1), Is.EqualTo(size), "保存されている");
                for (int i = 0; i < 4; i++) Assert.That(toggles[i].isOn, Is.EqualTo(i == size), "1 つだけ選べる");
            }
            ClickToggle(toggles[XLarge]);
            Assert.That(toggles[XLarge].isOn, Is.True, "もう一度押しても外れない");
            // 種類・色を替えても大きさは残る
            ClickToggle(_root.CursorStyleToggles[Arrow]);
            ClickToggle(_root.CursorColorToggles[1]);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(64f), "種類を替えても特大");
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[1]));
            Assert.That(_root.Settings.CursorSizeIndex, Is.EqualTo(XLarge));

            // 再起動（同じ保存先でシーンを読み直す）しても残る
            yield return LoadMain();
            UseScreen(FullHd, true);
            Assert.That(_root.Settings.CursorSizeIndex, Is.EqualTo(XLarge));
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(64f), "起動時から保存した大きさ");
            yield return Click("Button_Settings");
            toggles = _root.CursorSizeToggles;
            Assert.That(toggles.Select(t => t.isOn), Is.EqualTo(new[] { false, false, false, true }), "設定画面にも保存した大きさ");
            Assert.That(_store.GetInt(GameSettings.CursorSizeKey, -1), Is.EqualTo(XLarge), "開いただけでは変わらない");

            // 一時停止から開いた設定でも選べる
            yield return Click("Button_SettingsBack");
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Click("Button_Pause");
            yield return Click("Button_PauseSettings");
            ClickToggle(toggles[0]);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(16f), "ポーズ中もすぐ反映");
            Assert.That(_store.GetInt(GameSettings.CursorSizeKey, -1), Is.EqualTo(0));
            yield return Click("Button_SettingsBack");
            yield return Click("Button_PauseResume");
            yield return null;
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(16f), "再開後もそのまま");
        }

        [UnityTest]
        public IEnumerator Size_can_be_changed_while_cursor_is_off_and_is_used_when_turned_on()
        {
            UseScreen(FullHd, true);
            yield return Click("Button_Settings");
            _root.CursorToggle.isOn = false;
            ClickToggle(_root.CursorSizeToggles[XLarge]);
            Assert.That(Gc.IsApplied, Is.False, "OFF の間は出てこない（種類・色と同じ）");
            Assert.That(Cursor.visible, Is.True);
            Assert.That(_store.GetInt(GameSettings.CursorSizeKey, -1), Is.EqualTo(XLarge), "OFF の間も選べて保存される");
            _root.CursorToggle.isOn = true;
            Assert.That(Gc.IsApplied, Is.True);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(80f));
        }

        [UnityTest]
        public IEnumerator Saved_size_out_of_range_is_shown_as_standard([Values(99, 4, -1)] int saved)
        {
            _store.SetInt(GameSettings.CursorSizeKey, saved);
            yield return LoadMain();
            UseScreen(FullHd, true);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(40f));
            yield return Click("Button_Settings");
            Assert.That(_root.CursorSizeToggles.Select(t => t.isOn), Is.EqualTo(new[] { false, true, false, false }));
        }

        [UnityTest]
        public IEnumerator Settings_widgets_do_not_overlap_or_stick_out()
        {
            yield return Click("Button_Settings");
            yield return null;
            var screen = (RectTransform)_root.GetComponentsInChildren<Transform>(true).First(t => t.name == "SettingsScreen");
            var boxes = new List<(string name, Rect rect)>();
            void Add(RectTransform rt, Vector2 size, TextAnchor align)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                Vector2 min = screen.InverseTransformPoint(c[0]), max = screen.InverseTransformPoint(c[2]);
                if (align == TextAnchor.MiddleRight) min.x = max.x - size.x;
                if (align == TextAnchor.MiddleLeft) max.x = min.x + size.x;
                boxes.Add((rt.name, Rect.MinMaxRect(min.x, min.y, max.x, max.y)));
            }
            foreach (var s in screen.GetComponentsInChildren<Selectable>())
            {
                Add((RectTransform)s.transform, Vector2.zero, TextAnchor.MiddleCenter);
                var label = s.GetComponentInChildren<Text>();
                if (label != null)
                    Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width + 0.5f), s.name + " の文字がはみ出さない");
            }
            foreach (var t in screen.GetComponentsInChildren<Text>().Where(t => t.GetComponentInParent<Selectable>() == null))
            {
                Assert.That(t.preferredWidth, Is.LessThanOrEqualTo(t.rectTransform.rect.width + 0.5f), t.name);
                Add(t.rectTransform, new Vector2(t.preferredWidth, 0), t.alignment);
            }
            Assert.That(boxes.Count(b => b.name.StartsWith("Toggle_CursorSize_")), Is.EqualTo(4));
            Assert.That(boxes.Count(b => b.name == "CursorSizeLabel"), Is.EqualTo(1));
            foreach (var b in boxes)
                Assert.That(b.rect.xMin >= screen.rect.xMin && b.rect.xMax <= screen.rect.xMax && b.rect.yMin >= screen.rect.yMin && b.rect.yMax <= screen.rect.yMax,
                    Is.True, $"{b.name} {b.rect} が画面 {screen.rect} に収まる");
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                    Assert.That(boxes[i].rect.Overlaps(boxes[j].rect), Is.False, $"{boxes[i].name} {boxes[i].rect} と {boxes[j].name} {boxes[j].rect} が重ならない");
        }

        // ------------------------------------------------------------ キャプチャ

        /// <summary>各段階の設定画面（刀）とプレイ中（矢印）を撮る（LBP_SCREENSHOT_DIR/cursor_size。無ければ Temp/）。</summary>
        [UnityTest]
        public IEnumerator Capture_cursor_sizes()
        {
            var mouse = Vector2.zero;
            Gc.PointerPosition = () => mouse;
            Gc.PointerPressed = () => false;
            var cam = _root.UICamera;
            var rt = new RenderTexture(FullHd.x, FullHd.y, 24);
            cam.targetTexture = rt;
            UseScreen(FullHd, true);
            DrawCursorWithCamera(cam);
            var dir = Path.Combine(ScreenshotDir(), "cursor_size");
            Directory.CreateDirectory(dir);

            yield return Click("Button_Settings");
            for (int size = 0; size < 4; size++)
            {
                ClickToggle(_root.CursorSizeToggles[size]);
                mouse = PointAtRightBottom(cam, _root.CursorSizeToggles[size]);
                yield return new WaitForSecondsRealtime(0.3f); // 標準のトグルのチェックのフェード（0.1 秒）が終わってから撮る
                yield return SaveCapture(cam, rt, Path.Combine(dir, $"settings_katana_{SizeFile(size)}.png"));
            }
            yield return Click("Button_SettingsBack");

            yield return StartScoreAttack(Difficulty.Normal);
            mouse = new Vector2(1150, 590);
            _root.Settings.SetCursorStyleIndex(Arrow);
            for (int size = 0; size < 4; size++)
            {
                _root.Settings.SetCursorSizeIndex(size);
                yield return SaveCapture(cam, rt, Path.Combine(dir, $"play_arrow_{SizeFile(size)}.png"));
            }

            // 一時停止からの設定で変える（保存は上の 4 段階と別に 1 枚）
            yield return Click("Button_Pause");
            yield return Click("Button_PauseSettings");
            ClickToggle(_root.CursorSizeToggles[Standard]);
            mouse = PointAtRightBottom(cam, _root.CursorSizeToggles[Standard]);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return SaveCapture(cam, rt, Path.Combine(dir, "pause_settings_arrow_standard.png"));

            cam.targetTexture = null;
            Object.Destroy(rt);
        }
    }
}
