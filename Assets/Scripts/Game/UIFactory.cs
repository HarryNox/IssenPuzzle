using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>Unity 標準 UI（GameObject → UI → ○○）が使う画像。シーンの GameRoot が持つ。</summary>
    public sealed class StandardUISprites
    {
        public Sprite UISprite;
        public Sprite Background;
        public Sprite Knob;
        public Sprite Checkmark;
        public Sprite Mask;
    }

    /// <summary>
    /// 1920x1080 の「ステージ」座標（左下原点、ピクセル）で uGUI 部品を置くための小さなヘルパー。
    /// </summary>
    public sealed class UIFactory
    {
        private static Font _osFont;
        /// <summary>Unity 標準のボタン（GameObject → UI → Button）の文字色。</summary>
        public static readonly Color StandardButtonTextColor = new Color(0.196f, 0.196f, 0.196f, 1f);

        /// <summary>スクロールする文章のパネルの縁から文字までの間（px）。</summary>
        private const float ScrollPanelPadding = 56f;

        /// <summary>背景の端の色を画面の外側へ伸ばす長さ（px）。</summary>
        private const float BackgroundExtension = 1920f;

        private readonly SkinConfig _skin;
        private readonly Sprite _defaultButtonSprite;
        private readonly StandardUISprites _standard;

        /// <summary>どのボタンが押された時も呼ぶ（効果音用）。</summary>
        public Action ButtonClicked;

        /// <param name="defaultButtonSprite">Unity 標準 UI の UISprite（シーンの GameRoot が持つ）。null なら白い四角。</param>
        /// <param name="standard">スライダー・トグル・スクロールバー用の Unity 標準 UI の画像。</param>
        public UIFactory(SkinConfig skin, Sprite defaultButtonSprite = null, StandardUISprites standard = null)
        {
            _skin = skin;
            _defaultButtonSprite = defaultButtonSprite;
            _standard = standard ?? new StandardUISprites { UISprite = defaultButtonSprite };
        }

        private DefaultControls.Resources StandardResources => new DefaultControls.Resources
        {
            standard = _standard.UISprite,
            background = _standard.Background,
            knob = _standard.Knob,
            checkmark = _standard.Checkmark,
            mask = _standard.Mask,
        };

        /// <summary>Skin のスロットに画像があればそれに替える（空なら Unity 標準のまま）。</summary>
        private static void OverrideSprite(Transform t, Sprite sprite)
        {
            if (sprite == null || t == null) return;
            var img = t.GetComponent<Image>();
            if (img == null) return;
            img.sprite = sprite;
            img.type = TypeFor(sprite);
            img.color = Color.white;
        }

        /// <summary>Sprite Editor で Border を付けた画像は 9 スライス（伸ばしても縁の太さが変わらない）、無ければそのまま伸ばす。</summary>
        private static Image.Type TypeFor(Sprite sprite) =>
            sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;

        /// <summary>Skin の fontDotSize（ドットフォントの 1 文字のドット数）の倍数に丸めた文字の大きさ。フォントが空か 0 なら size のまま。</summary>
        public int FontSize(int size)
        {
            int dot = _skin != null && _skin.font != null ? _skin.fontDotSize : 0;
            return dot > 0 ? Mathf.Max(1, Mathf.FloorToInt((float)size / dot + 0.5f)) * dot : size;
        }

        public Font Font
        {
            get
            {
                if (_skin != null && _skin.font != null) return _skin.font;
                if (_osFont == null)
                {
                    _osFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Yu Gothic UI", "Meiryo", "Noto Sans CJK JP", "Arial" }, 32);
                    if (_osFont == null) _osFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                return _osFont;
            }
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent != null ? parent.gameObject.layer : 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>親の左下を原点として、中心 (x, y)・大きさ (w, h) に置く。</summary>
        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static Image CreateImage(string name, Transform parent, Sprite sprite, Color fallbackColor,
            float x, float y, float w, float h, bool raycast = false)
        {
            var rt = CreateRect(name, parent);
            Place(rt, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            SetSprite(img, sprite, fallbackColor);
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>画像があれば白（そのままの色）で表示、無ければ代わりの色の四角にする。</summary>
        public static void SetSprite(Image img, Sprite sprite, Color fallbackColor)
        {
            img.sprite = sprite;
            img.color = sprite != null ? Color.white : fallbackColor;
            img.type = TypeFor(sprite);
            img.preserveAspect = false;
        }

        /// <summary>
        /// 背景・枠などの飾り用。Skin のスロットが空なら何も描かない（Image を無効にしておき、画像が入った時だけ表示する）。
        /// </summary>
        public static Image CreateSkinImage(string name, Transform parent, Sprite sprite, float x, float y, float w, float h)
        {
            var img = CreateImage(name, parent, sprite, Color.white, x, y, w, h);
            img.enabled = sprite != null;
            return img;
        }

        /// <summary>
        /// 背景用。16:9 でない画面で余る所に、画像の端の色をそのまま伸ばして敷く（画像の Wrap Mode が Clamp の時）。
        /// 横に並ぶ背景がある側には伸ばさない。
        /// </summary>
        public static Image CreateBackground(string name, Transform parent, Sprite sprite, float x, float y, float w, float h,
            bool extendLeft = true, bool extendRight = true)
        {
            if (sprite != null && sprite.texture.wrapMode == TextureWrapMode.Clamp
                && sprite.rect.size == new Vector2(sprite.texture.width, sprite.texture.height))
            {
                float left = extendLeft ? BackgroundExtension : 0f, right = extendRight ? BackgroundExtension : 0f;
                var rt = CreateRect(name + "Edge", parent);
                Place(rt, x + (right - left) / 2, y, w + left + right, h + BackgroundExtension * 2);
                var edge = rt.gameObject.AddComponent<RawImage>();
                edge.texture = sprite.texture;
                edge.uvRect = Rect.MinMaxRect(-left / w, -BackgroundExtension / h, 1f + right / w, 1f + BackgroundExtension / h);
                edge.raycastTarget = false;
            }
            return CreateSkinImage(name, parent, sprite, x, y, w, h);
        }

        /// <summary>Unity 標準の Text。色は付けない（Text の既定＝白のまま）。outline なら、Skin に縁取りの色がある時だけ 1 ドットの縁を付ける。</summary>
        public Text CreateText(string name, Transform parent, string text, int size,
            float x, float y, float w, float h, TextAnchor anchor = TextAnchor.MiddleCenter, bool outline = true)
        {
            var rt = CreateRect(name, parent);
            Place(rt, x, y, w, h);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = FontSize(size);
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (outline) AddOutline(t);
            return t;
        }

        private void AddOutline(Text t)
        {
            if (_skin == null || _skin.font == null || _skin.fontDotSize <= 0 || _skin.fontOutlineColor.a <= 0f) return;
            float dot = (float)t.fontSize / _skin.fontDotSize;
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = _skin.fontOutlineColor;
            o.effectDistance = new Vector2(dot, dot);
        }

        /// <summary>
        /// ボタン。個別画像（specific.normal）があれば文字なしでそれを使い、共通画像（Skin.buttonNormal）があればそれ＋文字、
        /// どちらも無ければ Unity 標準 UI のボタン（UISprite・色の変化も標準のまま）＋文字。
        /// </summary>
        public Button CreateButton(string name, Transform parent, ButtonSprites specific, string label,
            float x, float y, UnityAction onClick, float w = 400, float h = 120)
        {
            bool custom = specific != null && specific.normal != null;
            var normal = custom ? specific.normal : _skin != null ? _skin.buttonNormal : null;
            var pressed = custom ? specific.pressed : _skin != null ? _skin.buttonPressed : null;

            var img = CreateImage(name, parent, normal != null ? normal : _defaultButtonSprite, Color.white, x, y, w, h, raycast: true);
            if (normal == null && _defaultButtonSprite != null) img.type = Image.Type.Sliced;
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            if (normal != null && pressed != null) SetSpriteSwap(button, normal, pressed);
            button.onClick.AddListener(() => ButtonClicked?.Invoke());
            button.onClick.AddListener(onClick);

            if (!custom)
            {
                var t = CreateText("Label", img.transform, label, 40, w / 2, h / 2, w, h, outline: false);
                t.color = StandardButtonTextColor;
            }
            return button;
        }

        private static void SetSpriteSwap(Button button, Sprite normal, Sprite pressed)
        {
            button.transition = Selectable.Transition.SpriteSwap;
            var state = button.spriteState;
            state.pressedSprite = pressed;
            state.selectedSprite = normal;
            button.spriteState = state;
        }

        /// <summary>
        /// 作った後のボタンの画像を替える（「次へ」→「はじめる」）。文字の付いたボタン（個別画像が無い）と、替える画像が空の時は何もしない。
        /// </summary>
        public static void SetButtonSprites(Button button, ButtonSprites sprites)
        {
            if (sprites == null || sprites.normal == null || button.GetComponentInChildren<Text>(true) != null) return;
            SetSprite((Image)button.targetGraphic, sprites.normal, Color.white);
            if (sprites.pressed != null) SetSpriteSwap(button, sprites.normal, sprites.pressed);
        }

        /// <summary>Unity 標準 UI のスライダー（GameObject → UI → Slider）を、ステージ座標で中心 (x, y)・大きさ (w, h) に置く。押せる範囲は周りに (hitPadX, hitPadY) 広げる。</summary>
        public Slider CreateSlider(string name, Transform parent, float x, float y, float w = 600, float h = 40, float hitPadX = 20, float hitPadY = 20)
        {
            var go = DefaultControls.CreateSlider(StandardResources);
            go.name = name;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            SetLayerRecursive(go, parent.gameObject.layer);
            Place(rt, x, y, w, h);
            var hit = new GameObject("HitArea", typeof(RectTransform), typeof(Image));
            hit.layer = parent.gameObject.layer;
            var hrt = (RectTransform)hit.transform;
            hrt.SetParent(rt, false);
            hrt.SetAsFirstSibling();
            hrt.anchorMin = Vector2.zero;
            hrt.anchorMax = Vector2.one;
            hrt.offsetMin = new Vector2(-hitPadX, -hitPadY);
            hrt.offsetMax = new Vector2(hitPadX, hitPadY);
            hit.GetComponent<Image>().color = Color.clear;
            var handle = rt.Find("Handle Slide Area/Handle") as RectTransform;
            if (handle != null) handle.sizeDelta = new Vector2(h, 0);
            if (_skin != null)
            {
                OverrideSprite(rt.Find("Background"), _skin.sliderBackground);
                OverrideSprite(rt.Find("Fill Area/Fill"), _skin.sliderFill);
                OverrideSprite(handle, _skin.sliderHandle);
            }
            return go.GetComponent<Slider>();
        }

        /// <summary>Unity 標準 UI のトグル（GameObject → UI → Toggle）。文字は標準の Text。</summary>
        public Toggle CreateToggle(string name, Transform parent, string label, float x, float y, float w = 600, float h = 48)
        {
            var go = DefaultControls.CreateToggle(StandardResources);
            go.name = name;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            SetLayerRecursive(go, parent.gameObject.layer);
            Place(rt, x, y, w, h);
            var bg = (RectTransform)rt.Find("Background");
            bg.anchoredPosition = new Vector2(h / 2, -h / 2);
            bg.sizeDelta = new Vector2(h, h);
            var check = (RectTransform)bg.Find("Checkmark");
            check.sizeDelta = new Vector2(h, h);
            var text = rt.Find("Label").GetComponent<Text>();
            text.font = Font;
            text.text = label;
            text.fontSize = FontSize(40);
            text.color = Color.white; // 他の文字（Text の既定色）とそろえる
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow; // 行の高さが欄より少し高いフォントでも消えないように
            AddOutline(text);
            var lrt = text.rectTransform;
            lrt.offsetMin = new Vector2(h + 16, 0);
            lrt.offsetMax = Vector2.zero;
            if (_skin != null)
            {
                OverrideSprite(bg, _skin.toggleBackground);
                OverrideSprite(check, _skin.toggleCheckmark);
            }
            return go.GetComponent<Toggle>();
        }

        /// <summary>
        /// 色見本（Unity 標準 UI のトグルから文字を外したもの）。枠（Background）に color を掛けて色見本にし、
        /// 選んでいる時は標準のチェックを重ねる。group に入れると 1 つだけ選べる。
        /// 画像は Skin の cursorColorSwatch / cursorColorCheckmark（空なら Unity 標準の Background / Checkmark）。
        /// </summary>
        public Toggle CreateColorSwatch(string name, Transform parent, Color color, float x, float y, float size, ToggleGroup group)
        {
            var go = DefaultControls.CreateToggle(StandardResources);
            go.name = name;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            SetLayerRecursive(go, parent.gameObject.layer);
            Place(rt, x, y, size, size);
            var label = rt.Find("Label");
            if (label != null) UnityEngine.Object.DestroyImmediate(label.gameObject);
            var bg = (RectTransform)rt.Find("Background");
            UIFactory.Stretch(bg);
            var check = (RectTransform)bg.Find("Checkmark");
            UIFactory.Stretch(check);
            if (_skin != null)
            {
                OverrideSprite(bg, _skin.cursorColorSwatch);
                OverrideSprite(check, _skin.cursorColorCheckmark);
            }
            bg.GetComponent<Image>().color = color;
            var toggle = go.GetComponent<Toggle>();
            toggle.isOn = false;
            toggle.group = group;
            return toggle;
        }

        /// <summary>色見本の色を変える（GameConfig の候補を書き換えた時など）。</summary>
        public static void SetSwatchColor(Toggle swatch, Color color)
        {
            var bg = swatch.transform.Find("Background");
            if (bg != null) bg.GetComponent<Image>().color = color;
        }

        /// <summary>
        /// 縦にスクロールする複数行の文字（Unity 標準 UI の Scroll View ＋ 標準の Text）。
        /// 文字の後ろのパネルは panel が空なら描かない（ある時は、文字がパネルの縁にかからないよう内側に置く）。横スクロールは無し。
        /// </summary>
        public Text CreateScrollText(string name, Transform parent, Sprite panel, int fontSize,
            float x, float y, float w, float h, out ScrollRect scroll)
        {
            CreateSkinImage(name + "Panel", parent, panel, x, y, w, h);
            if (panel != null)
            {
                w -= ScrollPanelPadding * 2;
                h -= ScrollPanelPadding * 2;
            }
            var go = DefaultControls.CreateScrollView(StandardResources);
            go.name = name;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            SetLayerRecursive(go, parent.gameObject.layer);
            Place(rt, x, y, w, h);
            go.GetComponent<Image>().enabled = false; // Scroll View 標準の薄い白の下地は描かない

            scroll = go.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            if (scroll.horizontalScrollbar != null)
            {
                UnityEngine.Object.DestroyImmediate(scroll.horizontalScrollbar.gameObject);
                scroll.horizontalScrollbar = null;
            }
            scroll.scrollSensitivity = 40f;
            var vbar = scroll.verticalScrollbar;
            if (vbar != null)
            {
                ((RectTransform)vbar.transform).sizeDelta = new Vector2(30, 0);
                scroll.verticalScrollbarSpacing = 8f;
                if (_skin != null)
                {
                    OverrideSprite(vbar.transform, _skin.scrollbarBackground);
                    OverrideSprite(vbar.handleRect, _skin.scrollbarHandle);
                }
            }

            var content = scroll.content;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var text = CreateText("Text", content, "", fontSize, 0, 0, w, h, TextAnchor.UpperLeft, outline: false); // パネルの上なので縁は付けない
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }
    }
}
