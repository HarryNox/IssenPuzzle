using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>
    /// 1920x1080 の「ステージ」座標（左下原点、ピクセル）で uGUI 部品を置くための小さなヘルパー。
    /// </summary>
    public sealed class UIFactory
    {
        private static Font _osFont;
        /// <summary>Unity 標準のボタン（GameObject → UI → Button）の文字色。</summary>
        public static readonly Color StandardButtonTextColor = new Color(0.196f, 0.196f, 0.196f, 1f);

        private readonly SkinConfig _skin;
        private readonly Sprite _defaultButtonSprite;

        /// <param name="defaultButtonSprite">Unity 標準 UI の UISprite（シーンの GameRoot が持つ）。null なら白い四角。</param>
        public UIFactory(SkinConfig skin, Sprite defaultButtonSprite = null)
        {
            _skin = skin;
            _defaultButtonSprite = defaultButtonSprite;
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

        /// <summary>Unity 標準の Text。色は付けない（Text の既定のまま）。</summary>
        public Text CreateText(string name, Transform parent, string text, int size,
            float x, float y, float w, float h, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var rt = CreateRect(name, parent);
            Place(rt, x, y, w, h);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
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
            if (normal != null && pressed != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                var state = button.spriteState;
                state.pressedSprite = pressed;
                state.selectedSprite = normal;
                button.spriteState = state;
            }
            button.onClick.AddListener(onClick);

            if (!custom)
            {
                var t = CreateText("Label", img.transform, label, 40, w / 2, h / 2, w, h);
                t.color = StandardButtonTextColor;
            }
            return button;
        }
    }
}
