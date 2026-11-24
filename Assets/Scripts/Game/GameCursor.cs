using System;
using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>
    /// ゲーム内カーソル（ソフトウェアカーソル）。設定の「ゲーム内カーソルの適用」が ON で、Skin の cursorNormal に
    /// 画像が入っている時だけ、OS のカーソルを隠して、その画像を画面の最前面（専用の Overlay キャンバス）に
    /// マウスの位置で描く。ボタンを押している間は cursorPressed（空なら cursorNormal のまま）。
    /// クリック位置は cursorHotspot（画像の左上からのピクセル）。設定 OFF・画像が空なら OS のカーソルのまま。
    /// 設定を切り替えるとすぐ反映する。全画面で有効（GameRoot に 1 つだけ置く）。
    /// </summary>
    public sealed class GameCursor : MonoBehaviour
    {
        /// <summary>カーソルのキャンバスの並び順（どの UI よりも前）。</summary>
        public const int SortingOrder = short.MaxValue;

        private GameSettings _settings;
        private SkinConfig _skin;
        private Canvas _canvas;
        private Image _image;

        /// <summary>マウスの位置（画面のピクセル）。テストで差し替える。</summary>
        public Func<Vector2> PointerPosition = () => Input.mousePosition;

        /// <summary>マウスのボタンを押しているか。テストで差し替える。</summary>
        public Func<bool> PointerPressed = () => Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2);

        /// <summary>今ゲーム内カーソルの画像を出しているか（OS のカーソルは隠している）。</summary>
        public bool IsApplied { get; private set; }

        /// <summary>押下中の画像を出しているか。</summary>
        public bool ShowingPressed { get; private set; }

        /// <summary>設定が ON か（画像の有無に関係なく、設定の値そのもの）。</summary>
        public bool Enabled => _settings != null && _settings.UseGameCursor;

        public Canvas Canvas => _canvas;
        public Image Image => _image;

        /// <summary>今ホットスポットがある画面上の位置（ピクセル）。</summary>
        public Vector2 HotspotScreenPosition
        {
            get
            {
                var rt = _image.rectTransform;
                var size = rt.rect.size;
                var native = _image.sprite != null ? _image.sprite.rect.size : size;
                var hot = _skin != null ? _skin.cursorHotspot : Vector2.zero;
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
                float s = Mathf.Min(Screen.width / GameRoot.StageWidth, Screen.height / GameRoot.StageHeight);
                return s > 0f ? s : 1f;
            }
        }

        public void Init(GameSettings settings, SkinConfig skin)
        {
            if (_settings != null) _settings.Changed -= Apply;
            _settings = settings;
            _skin = skin;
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

            var rt = UIFactory.CreateRect("GameCursorImage", go.transform);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            _image = rt.gameObject.AddComponent<Image>();
            _image.raycastTarget = false;
            _image.gameObject.SetActive(false);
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

        public void Apply()
        {
            var normal = _skin != null ? _skin.cursorNormal : null;
            if (Enabled && normal != null)
            {
                IsApplied = true;
                Cursor.visible = false;
                _image.gameObject.SetActive(true);
                Refresh();
            }
            else
            {
                if (IsApplied) Cursor.visible = true; // 自分で隠したカーソルだけ元に戻す
                IsApplied = false;
                ShowingPressed = false;
                if (_image != null) _image.gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (IsApplied) Refresh();
        }

        /// <summary>画像・大きさ・位置をマウスに合わせる（毎フレーム呼ばれる）。</summary>
        public void Refresh()
        {
            if (!IsApplied) return;
            if (_skin == null || _skin.cursorNormal == null)
            {
                // 画像が外された・破棄された
                Apply();
                return;
            }
            bool pressed = PointerPressed();
            bool usePressed = pressed && _skin.cursorPressed != null;
            var sprite = usePressed ? _skin.cursorPressed : _skin.cursorNormal;
            ShowingPressed = usePressed;
            if (_image.sprite != sprite) _image.sprite = sprite;

            var native = sprite.rect.size;
            var size = _skin.cursorSize.x > 0f && _skin.cursorSize.y > 0f ? _skin.cursorSize : native;
            var rt = _image.rectTransform;
            rt.sizeDelta = size * ScreenScale;
            // ホットスポット（左上からのピクセル）を基準点にして、基準点をマウスの位置に置く
            var hot = _skin.cursorHotspot;
            rt.pivot = new Vector2(
                native.x > 0f ? hot.x / native.x : 0f,
                native.y > 0f ? 1f - hot.y / native.y : 1f);
            rt.anchoredPosition = PointerPosition(); // キャンバスの左下 = 画面の左下、1 単位 = 1 ピクセル
        }
    }
}
