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
    /// <summary>設定画面の「カーソルの大きさ」のスライダー（1 ドットの倍率 2〜7）と、実際に描かれる大きさ・クリック位置。</summary>
    public class CursorSizeTests : PlayModeTestBase
    {
        private const int Min = 2;
        private const int Max = 7;
        private const int Katana = 0;
        private const int Arrow = 1;
        private static readonly int[] Dots = { 20, 16 }; // 刀・矢印の画像の 1 辺
        private static readonly Vector2Int FullHd = new Vector2Int(1920, 1080);

        private static IEnumerable<int> Scales => Enumerable.Range(Min, Max - Min + 1);

        private void SetSlider(float value)
        {
            var slider = _root.CursorSizeSlider;
            Assert.That(slider.gameObject.activeInHierarchy, Is.True, "スライダーが表示されている");
            slider.value = value;
        }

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
                foreach (int scale in Scales)
                {
                    _root.Settings.SetCursorStyleIndex(style);
                    _root.Settings.SetCursorScale(scale);
                    float expected = Dots[style] * scale;
                    // 選んだ瞬間（フレームを待たない）
                    Assert.That(Gc.Image.rectTransform.rect.size, Is.EqualTo(new Vector2(expected, expected)), $"縁取り {style}/{scale}");
                    Assert.That(Gc.FillImage.rectTransform.rect.size, Is.EqualTo(new Vector2(expected, expected)), $"塗り {style}/{scale}");
                    // 画面の中・四隅。先端の画面座標 = マウスの位置
                    foreach (var p in new[]
                             {
                                 new Vector2(500, 400), new Vector2(0, 0), new Vector2(1919, 0),
                                 new Vector2(0, 1079), new Vector2(1919, 1079),
                             })
                    {
                        mouse = p;
                        Gc.Refresh();
                        Assert.That(Vector2.Distance(Gc.HotspotScreenPosition, p), Is.LessThan(0.01f), $"先端 {style}/{scale} {p}");
                        var corners = new Vector3[4];
                        Gc.Image.rectTransform.GetWorldCorners(corners); // Overlay なのでワールド座標 = 画面のピクセル
                        Assert.That(Vector2.Distance(corners[1], p), Is.LessThan(0.01f), $"左上の角（切っ先・矢印の先）{style}/{scale} {p}");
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
                foreach (int scale in Scales)
                {
                    _root.Settings.SetCursorStyleIndex(style);
                    _root.Settings.SetCursorScale(scale);
                    Gc.Style.hotspot = new Vector2(5, 7);
                    Gc.Refresh();
                    var corners = new Vector3[4];
                    Gc.Image.rectTransform.GetWorldCorners(corners);
                    var dot = scale * new Vector2(5, -7);
                    Assert.That(Vector2.Distance((Vector2)corners[1] + dot, mouse), Is.LessThan(0.01f), $"{style}/{scale}");
                    Gc.Style.hotspot = Vector2.zero;
                }
            yield return null;
        }

        /// <summary>どの大きさでも、先端で押すと先端の下のマスから線が始まる（大きいカーソルが下のマスやクリックを奪わない）。</summary>
        [UnityTest]
        public IEnumerator Line_starts_at_the_cell_under_the_tip_in_every_size()
        {
            yield return StartScoreAttack(Difficulty.Normal);
            var mouse = Vector2.zero;
            Gc.PointerPosition = () => mouse;
            Gc.PointerPressed = () => false;
            foreach (int style in new[] { Katana, Arrow })
                foreach (int scale in Scales)
                    foreach (var cell in new[] { new Vector2Int(3, 3), new Vector2Int(0, 6), new Vector2Int(6, 0) })
                    {
                        _root.Settings.SetCursorStyleIndex(style);
                        _root.Settings.SetCursorScale(scale);
                        mouse = S(cell.x + 0.08f, cell.y + 0.92f); // マスの左上の端（カーソルの絵はほとんど右下のマスに掛かる）
                        Gc.Refresh();
                        var tip = Gc.HotspotScreenPosition;
                        Assert.That(Vector2.Distance(tip, mouse), Is.LessThan(0.01f), $"先端 {style}/{scale}");
                        var target = PointerDown(tip);
                        Assert.That(target.GetComponent<BoardInput>(), Is.Not.Null, $"盤面が押される {style}/{scale}");
                        Assert.That(Play.PreviewedCells, Is.EqualTo(new[] { new LineBattle.Core.Cell(cell.x, cell.y) }), $"始点のマス {style}/{scale} {cell}");
                        Play.CancelLine();
                        yield return null;
                    }
        }

        /// <summary>実際に描いた画面のピクセルで、大きさと先端の位置を確かめる（刀は画像いっぱい・矢印は左の 11x16 ドット）。</summary>
        [UnityTest]
        public IEnumerator Rendered_pixels_match_size_and_tip_in_every_resolution([Values(true, false)] bool scales)
        {
            var cam = _root.UICamera;
            yield return Click("Button_Settings");
            foreach (var res in new[] { new Vector2Int(1280, 720), FullHd, new Vector2Int(2560, 1440), new Vector2Int(1600, 1200), new Vector2Int(2560, 1080) })
            {
                var rt = new RenderTexture(res.x, res.y, 24);
                cam.targetTexture = rt;
                UseScreen(res, scales);
                var mouse = new Vector2(res.x / 32, res.y / 3); // 設定画面の何も無い所
                Gc.PointerPosition = () => mouse;
                Gc.PointerPressed = () => false;
                DrawCursorWithCamera(cam);
                for (int i = 0; i < 3; i++) yield return null;
                _root.Settings.SetUseGameCursor(false);
                yield return null;
                var without = Render(cam, rt);
                _root.Settings.SetUseGameCursor(true);
                float screenScale = scales ? Mathf.Min(res.x / 1920f, res.y / 1080f) : 1f;
                Assert.That(Gc.ScreenScale, Is.EqualTo(screenScale).Within(1e-4), $"{res}");
                foreach (int style in new[] { Katana, Arrow })
                    foreach (int scale in Scales)
                    {
                        _root.Settings.SetCursorStyleIndex(style);
                        _root.Settings.SetCursorScale(scale);
                        yield return null;
                        float dot = scale * screenScale;
                        var rect = Gc.Image.rectTransform.rect.size;
                        Assert.That(Vector2.Distance(rect, Vector2.one * (Dots[style] * dot)), Is.LessThan(0.01f), $"{res} {style}/{scale}: {rect}");
                        var seen = Difference(without, Render(cam, rt), res.x);
                        var opaque = style == Katana ? new Vector2(20, 20) : new Vector2(11, 16);
                        float tol = dot % 1f == 0f ? 0f : 1f; // ドットが整数倍にならない時だけ端の 1px は丸め
                        var message = $"{res} scales={scales} style={style} scale={scale}: {seen}";
                        Assert.That(seen.width, Is.EqualTo(opaque.x * dot).Within(tol), message);
                        Assert.That(seen.height, Is.EqualTo(opaque.y * dot).Within(tol), message);
                        Assert.That(seen.xMin, Is.EqualTo(mouse.x).Within(tol), "先端の左端 " + message);
                        Assert.That(seen.yMax, Is.EqualTo(mouse.y).Within(tol), "先端の上端 " + message);
                    }
                cam.targetTexture = null;
                Object.Destroy(rt);
            }
        }

        /// <summary>画面の右下の端では、先端はマウスの位置のまま、はみ出した所だけが切れる（ずらしたり縮めたりしない）。</summary>
        [UnityTest]
        public IEnumerator At_the_screen_edge_the_cursor_is_only_clipped()
        {
            var mouse = new Vector2(1919, 0);
            Gc.PointerPosition = () => mouse;
            UseScreen(FullHd, true);
            _root.Settings.SetCursorStyleIndex(Arrow);
            _root.Settings.SetCursorScale(Max);
            Gc.Refresh();
            var corners = new Vector3[4];
            Gc.Image.rectTransform.GetWorldCorners(corners);
            Assert.That((Vector2)corners[1], Is.EqualTo(mouse), "先端は画面の右下の角");
            Assert.That(Gc.Image.rectTransform.rect.size, Is.EqualTo(new Vector2(16 * Max, 16 * Max)), "大きさは変わらない");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scale_follows_the_smaller_side_and_inspector_range()
        {
            Gc.PointerPosition = () => new Vector2(100, 400);
            _root.Settings.SetCursorStyleIndex(Katana);
            UseScreen(new Vector2Int(1600, 1200), true);
            _root.Settings.SetCursorScale(4);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(80f * 1600f / 1920f).Within(0.01f), "4:3 は枠が収まる倍率");
            UseScreen(new Vector2Int(2560, 1080), true);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(80f).Within(0.01f), "横長は高さに合わせる");
            UseScreen(FullHd, true);
            _config.cursorMinPixelScale = 3; // Inspector で範囲を変えたら、その範囲
            _config.cursorMaxPixelScale = 10;
            _root.Settings.SetCursorScale(0);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(200f).Within(0.01f), "既定は新しい最大");
            _root.Settings.SetCursorScale(2);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(60f).Within(0.01f), "最小より小さい保存値は最小");
            yield return Click("Button_Settings");
            Assert.That(_root.CursorSizeSlider.minValue, Is.EqualTo(3f));
            Assert.That(_root.CursorSizeSlider.maxValue, Is.EqualTo(10f));
            Assert.That(_root.CursorSizeSlider.value, Is.EqualTo(3f));
            Assert.That(_root.CursorSizeLabel, Is.EqualTo("3倍"));
            Assert.That(_store.GetInt(GameSettings.CursorScaleKey, -1), Is.EqualTo(2), "開いただけでは保存し直さない");
        }

        // ------------------------------------------------------------ 既定値・設定画面

        [UnityTest]
        public IEnumerator Without_saved_values_the_cursor_is_the_largest_arrow()
        {
            Assert.That(_store.HasKey(GameSettings.CursorScaleKey), Is.False);
            Assert.That(_store.HasKey(GameSettings.CursorStyleKey), Is.False);
            UseScreen(FullHd, true);
            Assert.That(Gc.IsApplied, Is.True);
            Assert.That(Gc.Image.sprite, Is.SameAs(_root.Skin.cursorStyles[Arrow].outline), "既定は矢印");
            Assert.That(Gc.Image.rectTransform.rect.size, Is.EqualTo(new Vector2(16 * Max, 16 * Max)), "既定は最大");
            yield return Click("Button_Settings");
            Assert.That(_root.CursorStyleToggles[Arrow].isOn, Is.True);
            Assert.That(_root.CursorStyleToggles[Katana].isOn, Is.False);
            Assert.That(_root.CursorSizeSlider.value, Is.EqualTo((float)Max));
            Assert.That(_root.CursorSizeLabel, Is.EqualTo(Max + "倍"));
            Assert.That(_store.HasKey(GameSettings.CursorScaleKey), Is.False, "開いただけでは保存しない");
            Assert.That(_store.HasKey(GameSettings.CursorStyleKey), Is.False);
        }

        [UnityTest]
        public IEnumerator Moving_the_slider_applies_immediately_and_is_restored_after_reload()
        {
            UseScreen(FullHd, true);
            yield return Click("Button_Settings");
            var slider = _root.CursorSizeSlider;
            Assert.That(slider.minValue, Is.EqualTo((float)Min));
            Assert.That(slider.maxValue, Is.EqualTo((float)Max));
            Assert.That(slider.wholeNumbers, Is.True, "ドットがそろうよう 1 倍刻み");
            Assert.That(slider.interactable, Is.True);

            foreach (float v in new[] { 2f, 5f, 3.4f, 6.6f, 0f, 99f })
            {
                SetSlider(v);
                int scale = Mathf.Clamp(Mathf.RoundToInt(v), Min, Max);
                Assert.That(slider.value, Is.EqualTo((float)scale), $"{v} は {scale} 倍の位置");
                Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(16f * scale), "動かした瞬間に反映");
                Assert.That(_root.CursorSizeLabel, Is.EqualTo(scale + "倍"));
                Assert.That(_store.GetInt(GameSettings.CursorScaleKey, -1), Is.EqualTo(scale), "保存されている");
            }
            SetSlider(4f);
            // 種類・色を替えても大きさは残る
            ClickToggle(_root.CursorStyleToggles[Katana]);
            ClickToggle(_root.CursorColorToggles[1]);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(80f), "種類を替えても 4 倍");
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[1]));
            Assert.That(_root.Settings.CursorScale, Is.EqualTo(4));

            // 再起動（同じ保存先でシーンを読み直す）しても残る
            yield return LoadMain();
            UseScreen(FullHd, true);
            Assert.That(_root.Settings.CursorScale, Is.EqualTo(4));
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(80f), "起動時から保存した大きさ");
            yield return Click("Button_Settings");
            slider = _root.CursorSizeSlider;
            Assert.That(slider.value, Is.EqualTo(4f), "設定画面にも保存した大きさ");
            Assert.That(_root.CursorSizeLabel, Is.EqualTo("4倍"));
            Assert.That(_store.GetInt(GameSettings.CursorScaleKey, -1), Is.EqualTo(4), "開いただけでは変わらない");

            // 一時停止から開いた設定でも変えられる
            yield return Click("Button_SettingsBack");
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Click("Button_Pause");
            yield return Click("Button_PauseSettings");
            Assert.That(slider.value, Is.EqualTo(4f));
            SetSlider(Min);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(20f * Min), "ポーズ中もすぐ反映");
            Assert.That(_store.GetInt(GameSettings.CursorScaleKey, -1), Is.EqualTo(Min));
            yield return Click("Button_SettingsBack");
            yield return Click("Button_PauseResume");
            yield return null;
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(20f * Min), "再開後もそのまま");
        }

        [UnityTest]
        public IEnumerator Size_can_be_changed_while_cursor_is_off_and_is_used_when_turned_on()
        {
            UseScreen(FullHd, true);
            yield return Click("Button_Settings");
            _root.CursorToggle.isOn = false;
            SetSlider(3f);
            Assert.That(Gc.IsApplied, Is.False, "OFF の間は出てこない（種類・色と同じ）");
            Assert.That(Cursor.visible, Is.True);
            Assert.That(_store.GetInt(GameSettings.CursorScaleKey, -1), Is.EqualTo(3), "OFF の間も動かせて保存される");
            Assert.That(_root.CursorSizeLabel, Is.EqualTo("3倍"));
            _root.CursorToggle.isOn = true;
            Assert.That(Gc.IsApplied, Is.True);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(48f));
        }

        [UnityTest]
        public IEnumerator Saved_scale_out_of_range_is_kept_in_the_range([Values(99, 1, 0, -1)] int saved)
        {
            _store.SetInt(GameSettings.CursorScaleKey, saved);
            yield return LoadMain();
            UseScreen(FullHd, true);
            int expected = saved <= 0 ? Max : Mathf.Clamp(saved, Min, Max);
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(16f * expected));
            yield return Click("Button_Settings");
            Assert.That(_root.CursorSizeSlider.value, Is.EqualTo((float)expected));
            Assert.That(_root.CursorSizeLabel, Is.EqualTo(expected + "倍"));
        }

        [UnityTest]
        public IEnumerator Legacy_size_choice_is_read_as_the_same_pixel_scale([Values(0, 1, 2, 3, 7)] int legacy)
        {
            _store.SetInt(GameSettings.LegacyCursorSizeKey, legacy);
            yield return LoadMain();
            UseScreen(FullHd, true);
            int expected = legacy <= 3 ? Mathf.Max(Min, legacy + 1) : Max; // 小は最小（以前の標準）、壊れた値は既定
            Assert.That(Gc.Image.rectTransform.rect.width, Is.EqualTo(16f * expected));
            yield return Click("Button_Settings");
            Assert.That(_root.CursorSizeSlider.value, Is.EqualTo((float)expected));
            SetSlider(5f);
            Assert.That(_store.HasKey(GameSettings.LegacyCursorSizeKey), Is.False, "動かしたら新しい保存値だけ");
            Assert.That(_store.GetInt(GameSettings.CursorScaleKey, -1), Is.EqualTo(5));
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
            Assert.That(boxes.Count(b => b.name == "Slider_CursorSize"), Is.EqualTo(1));
            Assert.That(boxes.Count(b => b.name == "CursorSizeLabel"), Is.EqualTo(1));
            Assert.That(boxes.Count(b => b.name == "CursorSizeValue"), Is.EqualTo(1));
            Assert.That(boxes.Count(b => b.name.StartsWith("Toggle_CursorSize_")), Is.EqualTo(0), "選択肢は無くなった");
            foreach (var b in boxes)
                Assert.That(b.rect.xMin >= screen.rect.xMin && b.rect.xMax <= screen.rect.xMax && b.rect.yMin >= screen.rect.yMin && b.rect.yMax <= screen.rect.yMax,
                    Is.True, $"{b.name} {b.rect} が画面 {screen.rect} に収まる");
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                    Assert.That(boxes[i].rect.Overlaps(boxes[j].rect), Is.False, $"{boxes[i].name} {boxes[i].rect} と {boxes[j].name} {boxes[j].rect} が重ならない");
        }

        // ------------------------------------------------------------ キャプチャ

        /// <summary>
        /// 最小〜最大のプレイ中（矢印・刀）と、設定画面のスライダー（最小・最大）を撮る（LBP_SCREENSHOT_DIR/cursor_size。無ければ Temp/）。
        /// </summary>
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
            var handle = (RectTransform)_root.CursorSizeSlider.handleRect;
            foreach (int scale in new[] { Max, Min })
            {
                SetSlider(scale);
                yield return null;
                var corners = new Vector3[4];
                handle.GetWorldCorners(corners);
                mouse = RectTransformUtility.WorldToScreenPoint(cam, (corners[0] + corners[2]) / 2f);
                yield return SaveCapture(cam, rt, Path.Combine(dir, $"settings_arrow_x{scale}.png"));
            }
            yield return Click("Button_SettingsBack");

            yield return StartScoreAttack(Difficulty.Normal);
            mouse = S(3.5f, 3.5f);
            foreach (int style in new[] { Arrow, Katana })
            {
                _root.Settings.SetCursorStyleIndex(style);
                foreach (int scale in Scales)
                {
                    _root.Settings.SetCursorScale(scale);
                    yield return SaveCapture(cam, rt, Path.Combine(dir, $"play_{(style == Arrow ? "arrow" : "katana")}_x{scale}.png"));
                }
            }
            _root.Settings.SetCursorStyleIndex(Arrow);
            _root.Settings.SetCursorScale(Max);
            mouse = S(6.5f, 0.5f); // 盤面の右下の隅のマス
            yield return SaveCapture(cam, rt, Path.Combine(dir, $"play_arrow_x{Max}_corner.png"));

            cam.targetTexture = null;
            Object.Destroy(rt);
        }
    }
}
