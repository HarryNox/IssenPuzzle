using System.Collections;
using System.IO;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    /// <summary>ゲーム内カーソルの 2 層（塗り＋縁取り）と、設定画面の「カーソルの種類」「カーソルの色」。</summary>
    public class CursorColorTests : PlayModeTestBase
    {
        private const int White = 0;
        private const int Red = 1;
        private const int Cyan = 2;
        private const int Yellow = 3;
        private const int Katana = 0;
        private const int Arrow = 1;

        private GameCursor Gc => _root.GameCursor;

        /// <summary>16x16 の点の画像。白い塗り（内側）か黒い縁取り（外周 2px）。</summary>
        private Sprite PixelSprite(bool fill, int inset = 0)
        {
            const int n = 16;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool border = x < 2 || x > 13 || y < 2 || y > 13;
                    bool inside = x >= 2 + inset && x <= 13 - inset && y >= 2 + inset && y <= 13 - inset;
                    tex.SetPixel(x, y, fill ? (inside ? Color.white : Color.clear) : (border ? Color.black : Color.clear));
                }
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            _disposables.Add(tex);
            _disposables.Add(sprite);
            return sprite;
        }

        private SkinConfig CloneSkin()
        {
            var skin = Object.Instantiate(_root.Skin);
            _disposables.Add(skin);
            return skin;
        }

        /// <summary>種類を 1 つだけ持つ Skin に差し替える（設定の種類は先頭）。</summary>
        private CursorStyle UseStyle(Sprite fill, Sprite outline, SkinConfig skin = null)
        {
            var style = new CursorStyle { displayName = "テスト", fill = fill, outline = outline };
            skin = skin != null ? skin : CloneSkin();
            skin.cursorStyles = new[] { style };
            _root.Settings.SetCursorStyleIndex(0);
            _root.Skin = skin;
            return style;
        }

        /// <summary>設定画面のトグルをマウスでクリックしたのと同じ経路で押す。</summary>
        private static void ClickToggle(Toggle t)
        {
            Assert.That(t.gameObject.activeInHierarchy, Is.True, t.name + " が表示されている");
            var ev = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(t.gameObject, ev, ExecuteEvents.pointerClickHandler);
        }

        private static void AssertColor(Color actual, Color expected, string message, float tol = 0.03f)
        {
            Assert.That(Mathf.Abs(actual.r - expected.r) <= tol && Mathf.Abs(actual.g - expected.g) <= tol && Mathf.Abs(actual.b - expected.b) <= tol,
                Is.True, $"{message}: {actual} vs {expected}");
        }

        /// <summary>カーソルの Overlay キャンバスはカメラの描画に写らないので、撮る間だけ UI カメラで描く。</summary>
        private void DrawCursorWithCamera(Camera cam)
        {
            Gc.Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Gc.Canvas.worldCamera = cam;
            Gc.Canvas.planeDistance = 1f; // 画面の UI（10）より手前
        }

        private static Color ReadPixel(Camera cam, RenderTexture rt, int x, int y)
        {
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1, 1, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(x, y, 1, 1), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            var c = tex.GetPixel(0, 0);
            Object.Destroy(tex);
            return c;
        }

        // ------------------------------------------------------------ 同梱の素材（刀・矢印）

        [UnityTest]
        public IEnumerator Default_skin_has_katana_and_arrow_and_uses_katana_in_white()
        {
            var styles = _root.Skin.cursorStyles;
            Assert.That(styles.Length, Is.EqualTo(2));
            Assert.That(styles[Katana].displayName, Is.EqualTo("刀"));
            Assert.That(styles[Arrow].displayName, Is.EqualTo("矢印"));
            var expected = new[] { new Vector2(20, 20), new Vector2(16, 16) };
            for (int i = 0; i < 2; i++)
            {
                var s = styles[i];
                Assert.That(s.fill, Is.Not.Null, s.displayName + " の塗り");
                Assert.That(s.outline, Is.Not.Null, s.displayName + " の縁取り");
                Assert.That(s.fill.rect.size, Is.EqualTo(expected[i]));
                Assert.That(s.outline.rect.size, Is.EqualTo(expected[i]), "塗りと縁取りは同じ大きさ");
                Assert.That(s.size, Is.EqualTo(expected[i] * 2), "表示は 2 倍");
                Assert.That(s.hotspot, Is.EqualTo(Vector2.zero), "クリック位置は左上");
                Assert.That(s.fill.texture.filterMode, Is.EqualTo(FilterMode.Point), "ドット絵なので Point");
                Assert.That(s.outline.texture.filterMode, Is.EqualTo(FilterMode.Point));
            }

            Assert.That(_root.Settings.CursorStyleIndex, Is.EqualTo(Katana), "既定は刀");
            Assert.That(_root.Settings.CursorColorIndex, Is.EqualTo(White), "既定は白");
            Assert.That(_config.cursorColors.Length, Is.EqualTo(4));
            Assert.That((Color32)_config.cursorColors[White], Is.EqualTo(new Color32(245, 245, 245, 255)));
            Assert.That((Color32)_config.cursorColors[Red], Is.EqualTo(new Color32(233, 72, 63, 255)));
            Assert.That((Color32)_config.cursorColors[Cyan], Is.EqualTo(new Color32(79, 208, 232, 255)));
            Assert.That((Color32)_config.cursorColors[Yellow], Is.EqualTo(new Color32(247, 220, 110, 255)));

            Assert.That(Gc.IsApplied, Is.True, "起動直後から刀のカーソル");
            Assert.That(Cursor.visible, Is.False);
            yield return null;
            Assert.That(Gc.FillImage.sprite, Is.SameAs(styles[Katana].fill));
            Assert.That(Gc.Image.sprite, Is.SameAs(styles[Katana].outline));
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[White]));
            Assert.That(Gc.Image.color, Is.EqualTo(Color.white), "縁取りは画像そのままの色");
        }

        // ------------------------------------------------------------ 2 層

        [UnityTest]
        public IEnumerator Fill_gets_selected_color_and_outline_keeps_its_own_color_also_while_pressed()
        {
            var fill = PixelSprite(true);
            var fillPressed = PixelSprite(true, inset: 2);
            var outline = PixelSprite(false);
            var outlinePressed = PixelSprite(false);
            var skin = CloneSkin();
            skin.cursorScalesWithScreen = false;
            var style = UseStyle(fill, outline, skin);
            style.fillPressed = fillPressed;
            style.outlinePressed = outlinePressed;
            style.size = new Vector2(160, 160);
            var mouse = new Vector2(400, 600);
            bool down = false;
            Gc.PointerPosition = () => mouse;
            Gc.PointerPressed = () => down;
            _root.Settings.SetCursorColorIndex(Red);
            yield return null;

            Assert.That(Gc.IsApplied, Is.True);
            Assert.That(Gc.FillImage.gameObject.activeInHierarchy, Is.True);
            Assert.That(Gc.Image.gameObject.activeInHierarchy, Is.True);
            Assert.That(Gc.FillImage.sprite, Is.SameAs(fill));
            Assert.That(Gc.Image.sprite, Is.SameAs(outline));
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[Red]), "塗りに選んだ色");
            Assert.That(Gc.Image.color, Is.EqualTo(Color.white), "縁取りは画像そのままの色");
            Assert.That(Gc.FillImage.transform.GetSiblingIndex(), Is.LessThan(Gc.Image.transform.GetSiblingIndex()), "塗りが下・縁取りが上");
            Assert.That(Gc.FillImage.rectTransform.rect.size, Is.EqualTo(Gc.Image.rectTransform.rect.size), "同じ大きさで重ねる");
            Assert.That(Gc.FillImage.raycastTarget, Is.False);
            Assert.That(Vector2.Distance(Gc.HotspotScreenPosition, mouse), Is.LessThan(0.5f));

            // 実際の画面のピクセル：内側は赤、外周は黒
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            DrawCursorWithCamera(cam);
            yield return null;
            // カーソルは (400..560, 440..600)。1 マス = 10px
            AssertColor(ReadPixel(cam, rt, 480, 520), _config.cursorColors[Red], "塗りの中央は選んだ色（赤）");
            AssertColor(ReadPixel(cam, rt, 405, 520), Color.black, "縁取りは黒のまま");

            // 押している間：両方とも押下中の画像に替わり、色は同じ
            down = true;
            yield return null;
            Assert.That(Gc.ShowingPressed, Is.True);
            Assert.That(Gc.FillImage.sprite, Is.SameAs(fillPressed));
            Assert.That(Gc.Image.sprite, Is.SameAs(outlinePressed));
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[Red]), "押下中も同じ色");
            Assert.That(Gc.Image.color, Is.EqualTo(Color.white));
            AssertColor(ReadPixel(cam, rt, 480, 520), _config.cursorColors[Red], "押下中の塗りも赤");
            AssertColor(ReadPixel(cam, rt, 405, 520), Color.black, "押下中も縁取りは黒");

            // 押下中の塗りが空なら、ふだんの塗り（色は同じ）
            style.fillPressed = null;
            yield return null;
            Assert.That(Gc.FillImage.sprite, Is.SameAs(fill));
            Assert.That(Gc.Image.sprite, Is.SameAs(outlinePressed));
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[Red]));
            down = false;
            yield return null;
            Assert.That(Gc.ShowingPressed, Is.False);
            Assert.That(Gc.Image.sprite, Is.SameAs(outline));

            // 色を変えるとすぐ（フレームを待たない）
            _root.Settings.SetCursorColorIndex(Cyan);
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[Cyan]));
            AssertColor(ReadPixel(cam, rt, 480, 520), _config.cursorColors[Cyan], "塗りが水色に");
            AssertColor(ReadPixel(cam, rt, 405, 520), Color.black, "縁取りは黒のまま");

            cam.targetTexture = null;
            Object.Destroy(rt);
        }

        // ------------------------------------------------------------ 設定画面

        [UnityTest]
        public IEnumerator Choosing_style_and_color_in_settings_applies_immediately_and_is_restored_after_reload()
        {
            var styles = _root.Skin.cursorStyles;
            yield return Click("Button_Settings");
            var styleToggles = _root.CursorStyleToggles;
            var swatches = _root.CursorColorToggles;
            Assert.That(styleToggles.Length, Is.EqualTo(2), "種類（刀・矢印）");
            Assert.That(styleToggles[Katana].GetComponentInChildren<Text>().text, Is.EqualTo("刀"));
            Assert.That(styleToggles[Arrow].GetComponentInChildren<Text>().text, Is.EqualTo("矢印"));
            Assert.That(styleToggles[Katana].isOn, Is.True, "既定は刀");
            Assert.That(styleToggles[Arrow].isOn, Is.False);
            Assert.That(swatches.Length, Is.EqualTo(_config.cursorColors.Length), "GameConfig の候補の数だけ色見本");
            Assert.That(swatches[White].isOn, Is.True, "既定は白");
            for (int i = 1; i < swatches.Length; i++) Assert.That(swatches[i].isOn, Is.False);
            for (int i = 0; i < swatches.Length; i++)
                Assert.That(swatches[i].transform.Find("Background").GetComponent<Image>().color, Is.EqualTo(_config.cursorColors[i]), "色見本の色");

            // 種類を選ぶとすぐ
            ClickToggle(styleToggles[Arrow]);
            Assert.That(_root.Settings.CursorStyleIndex, Is.EqualTo(Arrow));
            Assert.That(Gc.Image.sprite, Is.SameAs(styles[Arrow].outline), "選ぶとすぐ矢印");
            Assert.That(Gc.FillImage.sprite, Is.SameAs(styles[Arrow].fill));
            Assert.That(Vector2.Distance(Gc.Image.rectTransform.rect.size / Gc.ScreenScale, new Vector2(32, 32)), Is.LessThan(0.01f), "矢印の表示の大きさ");
            Assert.That(styleToggles[Katana].isOn, Is.False, "1 つだけ選べる");
            Assert.That(_store.GetInt(GameSettings.CursorStyleKey, -1), Is.EqualTo(Arrow), "保存されている");

            // 色を選ぶとすぐ
            ClickToggle(swatches[Red]);
            Assert.That(_root.Settings.CursorColorIndex, Is.EqualTo(Red));
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[Red]), "選ぶとすぐカーソルに反映");
            Assert.That(Gc.Image.color, Is.EqualTo(Color.white), "縁取りには掛けない");
            Assert.That(swatches[Red].isOn, Is.True);
            Assert.That(swatches[White].isOn, Is.False, "1 つだけ選べる");
            Assert.That(_store.GetInt(GameSettings.CursorColorKey, -1), Is.EqualTo(Red), "保存されている");

            // 選んでいる物をもう一度押しても外れない
            ClickToggle(swatches[Red]);
            ClickToggle(styleToggles[Arrow]);
            Assert.That(swatches[Red].isOn, Is.True);
            Assert.That(styleToggles[Arrow].isOn, Is.True);
            Assert.That(_root.Settings.CursorColorIndex, Is.EqualTo(Red));
            Assert.That(_root.Settings.CursorStyleIndex, Is.EqualTo(Arrow));
            yield return null;

            // 再起動（同じ保存先でシーンを読み直す）しても残る
            yield return LoadMain();
            styles = _root.Skin.cursorStyles;
            Assert.That(_root.Settings.CursorStyleIndex, Is.EqualTo(Arrow));
            Assert.That(_root.Settings.CursorColorIndex, Is.EqualTo(Red));
            Assert.That(Gc.Image.sprite, Is.SameAs(styles[Arrow].outline), "起動時から保存した種類");
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[Red]), "起動時から保存した色");
            yield return Click("Button_Settings");
            yield return null;
            styleToggles = _root.CursorStyleToggles;
            swatches = _root.CursorColorToggles;
            Assert.That(styleToggles[Arrow].isOn, Is.True, "設定画面にも保存した種類");
            Assert.That(styleToggles[Katana].isOn, Is.False);
            Assert.That(swatches[Red].isOn, Is.True, "設定画面にも保存した色");
            for (int i = 0; i < swatches.Length; i++)
                if (i != Red) Assert.That(swatches[i].isOn, Is.False);
            Assert.That(_root.Settings.CursorColorIndex, Is.EqualTo(Red), "画面を開いただけでは変わらない");
            Assert.That(_root.Settings.CursorStyleIndex, Is.EqualTo(Arrow));

            // 一時停止から開いた設定でも選べる
            yield return Click("Button_SettingsBack");
            yield return StartScoreAttack(LineBattle.Game.Difficulty.Normal);
            yield return Click("Button_Pause");
            yield return Click("Button_PauseSettings");
            Assert.That(swatches[Red].isOn, Is.True);
            ClickToggle(swatches[Cyan]);
            ClickToggle(styleToggles[Katana]);
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[Cyan]));
            Assert.That(Gc.Image.sprite, Is.SameAs(styles[Katana].outline));
            Assert.That(_store.GetInt(GameSettings.CursorColorKey, -1), Is.EqualTo(Cyan));
            Assert.That(_store.GetInt(GameSettings.CursorStyleKey, -1), Is.EqualTo(Katana));
        }

        [UnityTest]
        public IEnumerator Saved_index_beyond_candidates_falls_back_to_first()
        {
            _store.SetInt(GameSettings.CursorColorKey, 99);
            _store.SetInt(GameSettings.CursorStyleKey, 99);
            yield return LoadMain();
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[0]), "候補を減らしても先頭の色で出る");
            Assert.That(Gc.Image.sprite, Is.SameAs(_root.Skin.cursorStyles[0].outline), "種類を減らしても先頭の種類で出る");
            yield return Click("Button_Settings");
            Assert.That(_root.CursorColorToggles[0].isOn, Is.True);
            Assert.That(_root.CursorStyleToggles[0].isOn, Is.True);
        }

        // ------------------------------------------------------------ 各ケース

        [UnityTest]
        public IEnumerator Outline_only_is_drawn_without_color()
        {
            var outline = PixelSprite(false);
            var style = UseStyle(null, outline);
            _root.Settings.SetCursorColorIndex(Red);
            yield return null;
            Assert.That(Gc.IsApplied, Is.True, "縁取り（全体）だけでも使う");
            Assert.That(Cursor.visible, Is.False);
            Assert.That(Gc.Image.gameObject.activeInHierarchy, Is.True);
            Assert.That(Gc.Image.sprite, Is.SameAs(outline));
            Assert.That(Gc.Image.color, Is.EqualTo(Color.white), "色を選んでいても色は掛けない");
            Assert.That(Gc.FillImage.gameObject.activeSelf, Is.False, "塗りの層は出さない");

            // 押下中の塗りだけ入っていても、ふだんの塗りが空なら塗りは出さない
            style.fillPressed = PixelSprite(true);
            Gc.PointerPressed = () => true;
            yield return null;
            Assert.That(Gc.FillImage.gameObject.activeSelf, Is.False);
            Assert.That(Gc.Image.color, Is.EqualTo(Color.white));
        }

        [UnityTest]
        public IEnumerator Fill_only_is_drawn_with_color()
        {
            var style = UseStyle(PixelSprite(true), null);
            style.hotspot = new Vector2(8, 8);
            var mouse = new Vector2(500, 300);
            Gc.PointerPosition = () => mouse;
            _root.Settings.SetCursorColorIndex(Cyan);
            yield return null;
            Assert.That(Gc.IsApplied, Is.True, "塗りだけでも使う");
            Assert.That(Gc.Image.gameObject.activeSelf, Is.False);
            Assert.That(Gc.FillImage.gameObject.activeInHierarchy, Is.True);
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[Cyan]));
            Assert.That(Vector2.Distance(Gc.HotspotScreenPosition, mouse), Is.LessThan(0.5f), "塗りの大きさでクリック位置を合わせる");
        }

        [UnityTest]
        public IEnumerator Both_empty_or_setting_off_uses_os_cursor()
        {
            // 選んだ種類の画像が両方空
            UseStyle(null, null);
            Assert.That(Gc.IsApplied, Is.False, "両方空なら OS のカーソル");
            Assert.That(Cursor.visible, Is.True);
            Assert.That(Gc.Image.gameObject.activeSelf, Is.False);
            Assert.That(Gc.FillImage.gameObject.activeSelf, Is.False);
            // 種類が 1 つも無い
            var none = CloneSkin();
            none.cursorStyles = new CursorStyle[0];
            _root.Skin = none;
            Assert.That(Gc.IsApplied, Is.False, "種類が無ければ OS のカーソル");
            yield return null;

            // 同梱の Skin（刀）を使っている状態から、設定を OFF
            yield return LoadMain();
            Assert.That(Gc.IsApplied, Is.True);
            Assert.That(Cursor.visible, Is.False);
            yield return Click("Button_Settings");
            _root.CursorToggle.isOn = false;
            Assert.That(Gc.IsApplied, Is.False, "設定 OFF なら OS のカーソル");
            Assert.That(Cursor.visible, Is.True);
            Assert.That(Gc.Image.gameObject.activeSelf, Is.False);
            Assert.That(Gc.FillImage.gameObject.activeSelf, Is.False);

            // OFF の間に種類・色を変えても出てこない。ON に戻すと選んだ物で出る
            ClickToggle(_root.CursorColorToggles[Yellow]);
            ClickToggle(_root.CursorStyleToggles[Arrow]);
            Assert.That(Gc.IsApplied, Is.False);
            Assert.That(Gc.FillImage.gameObject.activeSelf, Is.False);
            _root.CursorToggle.isOn = true;
            Assert.That(Gc.IsApplied, Is.True);
            Assert.That(Cursor.visible, Is.False);
            Assert.That(Gc.FillImage.gameObject.activeSelf, Is.True);
            Assert.That(Gc.FillImage.color, Is.EqualTo(_config.cursorColors[Yellow]));
            Assert.That(Gc.Image.sprite, Is.SameAs(_root.Skin.cursorStyles[Arrow].outline));
        }

        // ------------------------------------------------------------ キャプチャ

        /// <summary>
        /// 同梱の刀・矢印で、色違いの設定画面とプレイ中を撮る（LBP_SCREENSHOT_DIR があればそこへ、無ければ Temp/）。
        /// 大きさは 1920x1080 の画面での大きさ（刀 40x40・矢印 32x32）。
        /// </summary>
        [UnityTest]
        public IEnumerator Capture_cursor_styles_and_colors()
        {
            var mouse = Vector2.zero;
            Gc.PointerPosition = () => mouse;
            Gc.PointerPressed = () => false;
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            var skin = CloneSkin();
            skin.cursorScalesWithScreen = false; // 撮る画像は 1920x1080 なので、1920x1080 の時の大きさで描く
            _root.Skin = skin;
            DrawCursorWithCamera(cam);
            var dir = ScreenshotDir();

            yield return Click("Button_Settings");
            var shots = new[]
            {
                (style: Katana, color: Red, file: "settings_cursor_katana_red.png"),
                (style: Arrow, color: Cyan, file: "settings_cursor_arrow_cyan.png"),
            };
            foreach (var shot in shots)
            {
                ClickToggle(_root.CursorStyleToggles[shot.style]);
                ClickToggle(_root.CursorColorToggles[shot.color]);
                mouse = PointAtRightBottom(cam, _root.CursorColorToggles[shot.color]);
                yield return new WaitForSecondsRealtime(0.3f); // 標準のトグルのチェックのフェード（0.1 秒）が終わってから撮る
                yield return SaveCapture(cam, rt, Path.Combine(dir, shot.file));
            }

            yield return Click("Button_SettingsBack");
            yield return StartScoreAttack(LineBattle.Game.Difficulty.Normal);
            var plays = new[]
            {
                (style: Katana, color: White, file: "cursor_play_katana_white.png"),
                (style: Katana, color: Yellow, file: "cursor_play_katana_yellow.png"),
                (style: Arrow, color: Red, file: "cursor_play_arrow_red.png"),
                (style: Arrow, color: Cyan, file: "cursor_play_arrow_cyan.png"),
            };
            mouse = new Vector2(1150, 590); // カーソル全体が 1 マス（紫）の上に乗る位置
            foreach (var shot in plays)
            {
                _root.Settings.SetCursorStyleIndex(shot.style);
                _root.Settings.SetCursorColorIndex(shot.color);
                yield return SaveCapture(cam, rt, Path.Combine(dir, shot.file));
            }

            cam.targetTexture = null;
            Object.Destroy(rt);
        }

        /// <summary>トグルの少し右下を指す位置（画面のピクセル）。</summary>
        private static Vector2 PointAtRightBottom(Camera cam, Toggle t)
        {
            var corners = new Vector3[4];
            ((RectTransform)t.transform).GetWorldCorners(corners);
            return RectTransformUtility.WorldToScreenPoint(cam, corners[3]) + new Vector2(-12, 12);
        }
    }
}
