using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>枠＋横に伸び縮みする中身＋数値の HP バー。</summary>
    public sealed class HpBar
    {
        private const float Inset = 4f;
        private readonly RectTransform _fill;
        private readonly float _innerWidth;
        private readonly Text _label;

        public string Label => _label.text;

        public HpBar(UIFactory ui, Transform parent, string name, Sprite frame, Sprite fill, Color fillFallback,
            float x, float y, float w = 400, float h = 40)
        {
            var frameImg = UIFactory.CreateImage(name, parent, frame, new Color(0.15f, 0.15f, 0.15f), x, y, w, h);
            _innerWidth = w - Inset * 2;
            var fillImg = UIFactory.CreateImage("Fill", frameImg.transform, fill, fillFallback, 0, 0, _innerWidth, h - Inset * 2);
            _fill = fillImg.rectTransform;
            _fill.pivot = new Vector2(0f, 0.5f);
            _fill.anchoredPosition = new Vector2(Inset, h / 2);
            _label = ui.CreateText("Value", frameImg.transform, "", 26, Color.white, w / 2, h / 2, w, h);
            _label.fontStyle = FontStyle.Bold;
            var outline = _label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
        }

        public void Set(int hp, int max)
        {
            float ratio = max > 0 ? Mathf.Clamp01((float)hp / max) : 0f;
            _fill.sizeDelta = new Vector2(_innerWidth * ratio, _fill.sizeDelta.y);
            _label.text = $"HP {hp} / {max}";
        }
    }
}
