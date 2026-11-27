using System;
using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>
    /// ゲーム内カーソル（ソフトウェアカーソル）。設定の「ゲーム内カーソルの適用」が ON で、設定で選んだ種類
    /// （Skin の cursorStyles）の outline（縁取り）か fill（塗り）に画像が入っている時だけ、OS のカーソルを隠して、
    /// 画面の最前面（専用の Overlay キャンバス）にマウスの位置で描く。
    /// 2 層：下に塗り（設定の「カーソルの色」＝ GameConfig.cursorColors の色を掛ける）、上に縁取り（色を掛けない）。
    /// 塗りが空なら、outline の 1 枚だけを色なしで描く。
    /// ボタンを押している間は outlinePressed / fillPressed（空ならふだんの画像のまま。色は同じ）。
    /// 大きさは種類ごとの size に、設定の「カーソルの大きさ」（スライダーの倍率。範囲は GameConfig）と画面の倍率を掛けた物。
    /// クリック位置は種類ごとの hotspot（画像の左上からのピクセル）。設定 OFF・画像が両方空なら OS のカーソルのまま。
    /// 設定を切り替えるとすぐ反映する。全画面で有効（GameRoot に 1 つだけ置く）。
    /// </summary>
    public sealed class GameCursor : MonoBehaviour
    {
        /// <summary>カーソルのキャンバスの並び順（どの UI よりも前）。</summary>
        public const int SortingOrder = short.MaxValue;

        private GameSettings _settings;
        private SkinConfig _skin;
        private GameConfig _config;
        private Canvas _canvas;
        private RectTransform _root;
        private Image _fill;
        private Image _image;

        /// <summary>マウスの位置（画面のピクセル）。テストで差し替える。</summary>
        public Func<Vector2> PointerPosition = () => Input.mousePosition;

        /// <summary>マウスのボタンを押しているか。テストで差し替える。</summary>
        public Func<bool> PointerPressed = () => Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2);

        /// <summary>画面の大きさ（ピクセル）。テストで差し替える。</summary>
        public Func<Vector2> ScreenSize = () => new Vector2(Screen.width, Screen.height);

        /// <summary>今ゲーム内カーソルの画像を出しているか（OS のカーソルは隠している）。</summary>
        public bool IsApplied { get; private set; }

        /// <summary>押下中の画像を出しているか（塗り・縁取りのどちらかが押下中の画像に切り替わっている）。</summary>
        public bool ShowingPressed { get; private set; }

        /// <summary>設定が ON か（画像の有無に関係なく、設定の値そのもの）。</summary>
        public bool Enabled => _settings != null && _settings.UseGameCursor;

        public Canvas Canvas => _canvas;

        /// <summary>縁取りの層（塗りが無い時はカーソル全体）。色は掛けない（常に白＝画像そのままの色）。</summary>
        public Image Image => _image;

        /// <summary>塗りの層（縁取りの下）。設定で選んだ色を掛ける。</summary>
        public Image FillImage => _fill;

        /// <summary>設定で選んでいる種類（Skin に種類が無ければ null）。</summary>
        public CursorStyle Style => _skin != null ? _skin.CursorStyle(_settings != null ? _settings.CursorStyleIndex : 0) : null;

        /// <summary>塗りに掛ける色（設定の「カーソルの色」）。</summary>
        public Color FillColor => _config != null && _settings != null ? _config.CursorColor(_settings.CursorColorIndex) : Color.white;

        /// <summary>設定の「カーソルの大きさ」の倍率（1 ドット 2 ピクセル＝ 1）。</summary>
        public float SizeFactor => _config != null && _settings != null ? _config.CursorSizeFactor(_settings.CursorScale) : 1f;

        /// <summary>今ホットスポットがある画面上の位置（ピクセル）。</summary>
        public Vector2 HotspotScreenPosition
        {
            get
            {
                var rt = _root;
                var size = rt.rect.size;
                var sprite = ReferenceSprite();
                var native = sprite != null ? sprite.rect.size : size;
                var hot = Style != null ? Style.hotspot : Vector2.zero;
                // 画像の左上（キャンバス上）からホットスポットまでずらす
                var topLeft = rt.anchoredPosition - new Vector2(rt.pivot.x * size.x, (rt.pivot.y - 1f) * size.y);
                var local = topLeft + new Vector2(hot.x * size.x / native.x, -hot.y * size.y / native.y);
                return local;
            }
        }

        /// <summary>
        /// 大きさの倍率。cursorScalesWithScreen が ON なら、1920x1080 の枠が画面に収まる倍率（画面のレイアウトと同じ）。
        /// </summary>
        public float ScreenScale
        {
            get
            {
                if (_skin == null || !_skin.cursorScalesWithScreen) return 1f;
                var screen = ScreenSize();
                float s = Mathf.Min(screen.x / GameRoot.StageWidth, screen.y / GameRoot.StageHeight);
                return s > 0f ? s : 1f;
            }
        }

        public void Init(GameSettings settings, SkinConfig skin, GameConfig config = null)
        {
            if (_settings != null) _settings.Changed -= Apply;
            _settings = settings;
            _skin = skin;
            _config = config;
            _settings.Changed += Apply;
            Build();
            Apply();
        }

        /// <summary>素材を差し替える（すぐ反映）。</summary>
        public void SetSkin(SkinConfig skin)
        {
            _skin = skin;
            Apply();
        }

        /// <summary>色の候補・大きさの範囲（GameConfig）を差し替える（すぐ反映）。</summary>
        public void SetConfig(GameConfig config)
        {
            _config = config;
            Apply();
        }

        private void Build()
        {
            if (_canvas != null) return;
            // CanvasScaler は付けない：このキャンバスの 1 単位 = 画面の 1 ピクセル（左下が原点）。大きさの倍率は自分で計算する
            var go = new GameObject("GameCursorCanvas", typeof(RectTransform), typeof(Canvas));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.overrideSorting = true;
            _canvas.sortingOrder = SortingOrder;
            // GraphicRaycaster は付けない（カーソルがクリックを奪わない）

            // 位置・大きさを決める入れ物。中に塗り（下）と縁取り（上）を同じ大きさで重ねる
            _root = UIFactory.CreateRect("GameCursor", go.transform);
            _root.anchorMin = _root.anchorMax = Vector2.zero;
            _fill = CreateLayer("GameCursorFill");
            _image = CreateLayer("GameCursorImage");
        }

        private Image CreateLayer(string name)
        {
            var rt = UIFactory.CreateRect(name, _root);
            UIFactory.Stretch(rt);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            img.gameObject.SetActive(false);
            return img;
        }

        private void OnDestroy()
        {
            if (_settings != null) _settings.Changed -= Apply;
            if (IsApplied) Cursor.visible = true;
        }

        private void OnApplicationFocus(bool focused)
        {
            // ウィンドウに戻った時に OS のカーソルが出たままにならないよう、掛け直す
            if (focused && IsApplied) Cursor.visible = false;
        }

        /// <summary>大きさ・クリック位置の基準にする画像（選んだ種類の縁取りがあれば縁取り、無ければ塗り）。</summary>
        private Sprite ReferenceSprite() => Style?.Reference;

        public void Apply()
        {
            if (Enabled && ReferenceSprite() != null)
            {
                IsApplied = true;
                Cursor.visible = false;
                Refresh();
            }
            else
            {
                if (IsApplied) Cursor.visible = true; // 自分で隠したカーソルだけ元に戻す
                IsApplied = false;
                ShowingPressed = false;
                if (_image != null) _image.gameObject.SetActive(false);
                if (_fill != null) _fill.gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (IsApplied) Refresh();
        }

        /// <summary>画像・色・大きさ・位置をマウスに合わせる（毎フレーム呼ばれる）。</summary>
        public void Refresh()
        {
            if (!IsApplied) return;
            var reference = ReferenceSprite();
            if (reference == null)
            {
                // 画像が外された・破棄された
                Apply();
                return;
            }
            var style = Style;
            bool pressed = PointerPressed();
            bool outlinePressed = pressed && style.outline != null && style.outlinePressed != null;
            bool fillPressed = pressed && style.fill != null && style.fillPressed != null;
            ShowingPressed = outlinePressed || fillPressed;
            SetLayer(_image, outlinePressed ? style.outlinePressed : style.outline, Color.white);
            SetLayer(_fill, fillPressed ? style.fillPressed : style.fill, FillColor);

            var native = reference.rect.size;
            var size = style.size.x > 0f && style.size.y > 0f ? style.size : native;
            var rt = _root;
            rt.sizeDelta = size * (SizeFactor * ScreenScale);
            // ホットスポット（左上からのピクセル）を基準点にして、基準点をマウスの位置に置く
            var hot = style.hotspot;
            rt.pivot = new Vector2(
                native.x > 0f ? hot.x / native.x : 0f,
                native.y > 0f ? 1f - hot.y / native.y : 1f);
            rt.anchoredPosition = PointerPosition(); // キャンバスの左下 = 画面の左下、1 単位 = 1 ピクセル
        }

        private static void SetLayer(Image img, Sprite sprite, Color color)
        {
            bool on = sprite != null;
            if (img.gameObject.activeSelf != on) img.gameObject.SetActive(on);
            if (!on) return;
            if (img.sprite != sprite) img.sprite = sprite;
            if (img.color != color) img.color = color;
        }
    }
}
