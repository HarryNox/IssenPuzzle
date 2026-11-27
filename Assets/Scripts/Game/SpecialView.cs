using System.Collections;
using LineBattle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    public sealed class SpecialGaugeView
    {
        public static readonly Vector2 Center = new Vector2(1795f, 520f);
        public const float Length = 560f;
        public const float Thickness = 48f;
        private const float Inset = 4f;

        private static readonly Color FallbackFill = new Color32(0xF7, 0xC9, 0x4A, 0xFF);
        private static readonly Color FullFlash = new Color(1f, 1f, 0.75f, 1f);

        private readonly SkinConfig _skin;
        private readonly RectTransform _fill;
        private readonly Image _fillImage;
        private readonly Color _fillColor;
        private readonly Text _label;
        private readonly Image _banBlock;
        private readonly Image _banMark;
        private readonly Text _banMarkText;
        private readonly Text _banText;
        private float _ratio;
        private float _pulse;

        public RectTransform Root { get; }
        public float Ratio => _ratio;
        public string Label => _label.text;
        public bool BanVisible => _banBlock.gameObject.activeSelf;
        public string BanLabel => _banText.gameObject.activeSelf ? _banText.text : "";
        public int BanColor { get; private set; } = Board.Empty;

        public SpecialGaugeView(UIFactory ui, Transform parent, SkinConfig skin)
        {
            _skin = skin;
            Root = UIFactory.CreateRect("SpecialGauge", parent);
            UIFactory.Place(Root, Center.x, Center.y, Thickness, Length);

            var bar = UIFactory.CreateRect("Bar", Root);
            UIFactory.Place(bar, Thickness / 2, Length / 2, Length, Thickness);
            bar.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var frameSprite = skin.specialGaugeFrame != null ? skin.specialGaugeFrame : skin.hpBarFrame;
            var frame = UIFactory.CreateSkinImage("Frame", bar, frameSprite, Length / 2, Thickness / 2, Length, Thickness);
            frame.name = "SpecialGaugeFrame";
            var fillSprite = skin.specialGaugeFill != null ? skin.specialGaugeFill : skin.hpBarFillPlayer;
            _fillImage = UIFactory.CreateImage("SpecialGaugeFill", bar, fillSprite, FallbackFill, 0, 0, 0, Thickness - Inset * 2);
            _fillColor = _fillImage.color;
            _fill = _fillImage.rectTransform;
            _fill.pivot = new Vector2(0f, 0.5f);
            _fill.anchoredPosition = new Vector2(Inset, Thickness / 2);

            _label = ui.CreateText("SpecialGaugeLabel", parent, "必殺技", 32, Center.x, Center.y + Length / 2 + 40, 240, 50);

            float banY = Center.y - Length / 2 - 90;
            _banBlock = UIFactory.CreateImage("SpecialBanBlock", parent, null, Color.white, Center.x, banY, 96, 96);
            _banMark = UIFactory.CreateSkinImage("SpecialBanMark", parent, skin.colorBanMark, Center.x, banY, 96, 96);
            _banMarkText = ui.CreateText("SpecialBanMarkText", parent, "×", 96, Center.x, banY, 96, 96);
            _banMarkText.color = new Color32(0xE9, 0x48, 0x3F, 0xFF);
            _banText = ui.CreateText("SpecialBanText", parent, "", 32, Center.x, banY - 80, 240, 50);
            SetBan(Board.Empty, 0);
            Set(0f);
        }

        public void Set(float ratio)
        {
            _ratio = Mathf.Clamp01(ratio);
            _fill.sizeDelta = new Vector2((Length - Inset * 2) * _ratio, _fill.sizeDelta.y);
            _fillImage.enabled = _ratio > 0f;
            _label.text = _ratio >= 1f ? "MAX!" : "必殺技";
            if (_ratio < 1f) _fillImage.color = _fillColor;
        }

        public void SetBan(int color, int turnsLeft)
        {
            bool on = color != Board.Empty && turnsLeft > 0;
            BanColor = on ? color : Board.Empty;
            _banBlock.gameObject.SetActive(on);
            _banMark.gameObject.SetActive(on && _skin.colorBanMark != null);
            _banMarkText.gameObject.SetActive(on && _skin.colorBanMark == null);
            _banText.gameObject.SetActive(on);
            if (!on) return;
            UIFactory.SetSprite(_banBlock, _skin.Block(color), PuzzleScreen.FallbackBlockColor(color));
            _banText.text = $"あと{turnsLeft}手";
        }

        public void Tick(float dt)
        {
            if (_ratio < 1f) return;
            _pulse += dt * 8f;
            _fillImage.color = Color.Lerp(_fillColor, _fillColor * FullFlash, 0.5f + 0.5f * Mathf.Sin(_pulse));
        }
    }

    public sealed class CutInView
    {
        public static readonly Vector2 BandSize = new Vector2(1920f * 3f, 300f);
        public static readonly Vector2 CharacterBox = new Vector2(420f, 340f);
        private const float CharacterX = 560f;
        private const float NameX = 1220f;
        private const float Y = 540f;

        private static readonly Color BandColor = new Color32(0x1B, 0x24, 0x48, 0xF0);
        private static readonly Color EdgeColor = new Color32(0xF7, 0xDC, 0x6E, 0xFF);

        private readonly RectTransform _root;
        private readonly RectTransform _band;
        private readonly Image _character;
        private readonly Text _name;
        private readonly Text _owner;

        public bool IsShowing => _root.gameObject.activeSelf;
        public string NameLabel => _name.text;
        public Sprite CharacterSprite => _character.sprite;
        public RectTransform Root => _root;

        public CutInView(UIFactory ui, Transform parent, SkinConfig skin)
        {
            _root = UIFactory.CreateRect("CutIn", parent);
            UIFactory.Stretch(_root);
            _band = UIFactory.CreateRect("CutInBand", _root);
            UIFactory.Place(_band, 960f, Y, BandSize.x, BandSize.y);
            var bandImage = UIFactory.CreateImage("CutInBandImage", _band, skin.cutInBand, BandColor, BandSize.x / 2, BandSize.y / 2, BandSize.x, BandSize.y);
            if (skin.cutInBand == null)
            {
                UIFactory.CreateImage("CutInEdgeTop", _band, null, EdgeColor, BandSize.x / 2, BandSize.y - 6, BandSize.x, 8);
                UIFactory.CreateImage("CutInEdgeBottom", _band, null, EdgeColor, BandSize.x / 2, 6, BandSize.x, 8);
            }
            bandImage.raycastTarget = true;
            _character = UIFactory.CreateImage("CutInCharacter", _root, null, Color.white, CharacterX, Y, CharacterBox.x, CharacterBox.y);
            _owner = ui.CreateText("CutInOwner", _root, "", 40, NameX, Y + 80, 1000, 60);
            _name = ui.CreateText("CutInName", _root, "", 96, NameX, Y - 20, 1000, 140);
            _root.gameObject.SetActive(false);
        }

        public void Show(CharacterSprites character, string specialName)
        {
            var sprite = character == null ? null : character.cutIn != null ? character.cutIn : character.PoseSprite(CharacterPose.Attack);
            _character.sprite = sprite;
            _character.enabled = sprite != null;
            if (sprite != null) _character.rectTransform.sizeDelta = CharacterView.PixelSize(sprite, CharacterBox);
            _owner.text = character != null && !string.IsNullOrEmpty(character.displayName) ? $"{character.displayName}の必殺技" : "必殺技";
            _name.text = specialName;
            _root.SetAsLastSibling();
            _root.gameObject.SetActive(true);
            Apply(0f, 1f);
        }

        public void Hide() => _root.gameObject.SetActive(false);

        public IEnumerator Play(CharacterSprites character, string specialName, float seconds)
        {
            Show(character, specialName);
            if (seconds > 0f)
            {
                for (float e = 0f; e < seconds; e += Time.deltaTime)
                {
                    Apply(e, seconds);
                    yield return null;
                }
            }
            Hide();
        }

        public void Apply(float elapsed, float seconds)
        {
            float edge = Mathf.Max(0.0001f, Mathf.Min(0.18f, seconds * 0.15f));
            float open = Mathf.Clamp01(Mathf.Min(elapsed / edge, (seconds - elapsed) / edge));
            _band.localScale = new Vector3(1f, open, 1f);
            float slide = 1f - Mathf.Clamp01(elapsed / edge);
            slide *= slide;
            float leave = Mathf.Clamp01((elapsed - (seconds - edge)) / edge);
            _character.rectTransform.anchoredPosition = new Vector2(Mathf.Round(CharacterX - 700f * slide + 700f * leave), Y);
            _name.rectTransform.anchoredPosition = new Vector2(Mathf.Round(NameX + 900f * slide - 900f * leave), Y - 20);
            _owner.rectTransform.anchoredPosition = new Vector2(Mathf.Round(NameX + 900f * slide - 900f * leave), Y + 80);
        }
    }
}
