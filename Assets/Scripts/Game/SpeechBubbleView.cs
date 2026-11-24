using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>
    /// ドット調の吹き出し（左にしっぽ）。画像の 1 ドットを 4px で描き、枠は 9 スライスで文章の量に合わせて下へ伸びる。
    /// 画像は Skin の tutorialBubble / tutorialBubbleTail。空なら、ここで作るドット絵（白地に黒い縁）を使う。
    /// 文章が決めた高さに収まらない時は、収まるまで文字を小さくする。
    /// </summary>
    public sealed class SpeechBubbleView : MonoBehaviour
    {
        /// <summary>1 ドットの大きさ（px）。</summary>
        public const int Dot = 4;

        private const int Padding = Dot * 5;
        private const int MaxFontSize = 28;
        private const int MinFontSize = 12;

        private static Sprite _dotBody, _dotTail;
        private readonly TextGenerator _generator = new TextGenerator();

        private RectTransform _rect;
        private Image _tail;
        private Text _text;
        private int _maxFontSize;
        private float _left, _top, _width, _minHeight, _maxHeight, _tailY, _scale;

        /// <summary>表示中の案内文（行を分ける前の文章）。</summary>
        public string Message { get; private set; } = "";
        public Text Text => _text;
        public Image Body { get; private set; }
        public Image Tail => _tail;

        /// <param name="left">枠の左端。しっぽはここから左へ出る。</param>
        /// <param name="top">枠の上端（文章が増えると下へ伸びる）。</param>
        /// <param name="tailY">しっぽの先の高さ。</param>
        public static SpeechBubbleView Create(UIFactory ui, Transform parent, SkinConfig skin,
            float left, float top, float width, float minHeight, float maxHeight, float tailY)
        {
            var body = UIFactory.CreateImage("TutorialBubble", parent,
                skin.tutorialBubble != null ? skin.tutorialBubble : DotBody, Color.white, 0, 0, width, minHeight);
            var view = body.gameObject.AddComponent<SpeechBubbleView>();
            view.Body = body;
            view._rect = body.rectTransform;
            view._left = left;
            view._top = top;
            view._width = width;
            view._minHeight = minHeight;
            view._maxHeight = maxHeight;
            view._tailY = tailY;
            body.type = body.hasBorder ? Image.Type.Sliced : Image.Type.Simple;

            var tail = skin.tutorialBubbleTail != null ? skin.tutorialBubbleTail : DotTail;
            view._tail = UIFactory.CreateImage("TutorialBubbleTail", body.transform, tail, Color.white,
                0, 0, tail.rect.width * Dot, tail.rect.height * Dot);

            view._text = ui.CreateText("TutorialMessage", body.transform, "", MaxFontSize, 0, 0, width, minHeight, TextAnchor.MiddleLeft, outline: false);
            view._maxFontSize = view._text.fontSize; // ドットフォントなら丸めた大きさ
            view._text.horizontalOverflow = HorizontalWrapMode.Wrap;
            view._text.color = UIFactory.StandardButtonTextColor;
            view.Layout();
            return view;
        }

        public void Show(string message)
        {
            Message = message ?? "";
            Layout();
        }

        /// <summary>画面の倍率が変わると文字の幅も少し変わるので、並べ直す。</summary>
        private void LateUpdate()
        {
            var canvas = _text.canvas;
            if (canvas != null && !Mathf.Approximately(canvas.scaleFactor, _scale)) Layout();
        }

        private void Layout()
        {
            var canvas = _text.canvas;
            _scale = canvas != null ? canvas.scaleFactor : 0f;
            if (canvas != null && Body.type == Image.Type.Sliced)
                Body.pixelsPerUnitMultiplier = canvas.referencePixelsPerUnit / (Body.sprite.pixelsPerUnit * Dot);

            float textWidth = _width - Padding * 2;
            _text.rectTransform.sizeDelta = new Vector2(textWidth, _maxHeight - Padding * 2);
            int size = _maxFontSize;
            SetText(size, textWidth);
            while (size > MinFontSize && _text.preferredHeight > _maxHeight - Padding * 2) SetText(--size, textWidth);

            float height = Mathf.Ceil((_text.preferredHeight + Padding * 2) / Dot) * Dot;
            height = Mathf.Clamp(height, _minHeight, _maxHeight);
            UIFactory.Place(_rect, _left + _width / 2, _top - height / 2, _width, height);
            UIFactory.Place(_text.rectTransform, _width / 2, height / 2, textWidth, height - Padding * 2);

            // しっぽの右端の 1 ドットを枠の縁に重ねて、枠とつながって見えるようにする
            var tail = _tail.rectTransform;
            tail.anchorMin = tail.anchorMax = Vector2.zero;
            tail.pivot = new Vector2(1f, 0.5f);
            float half = tail.sizeDelta.y / 2; // 枠のドットとそろうよう、下端を 1 ドットきざみにする
            tail.anchoredPosition = new Vector2(Dot, Mathf.Round((_tailY - (_top - height) - half) / Dot) * Dot + half);
        }

        // ---------------------------------------------------------------- 行の分け方

        private const string NotAtLineStart = "、。，．・：；？！）」』】ーぁぃぅぇぉっゃゅょァィゥェォッャュョ…";
        private const string NotAtLineEnd = "（「『【";

        /// <summary>Text の折り返しは「。」や「）」を行の頭に置くことがあるので、その時だけ手前で改行しておく。</summary>
        private void SetText(int fontSize, float width)
        {
            _text.fontSize = fontSize;
            string s = Message;
            var settings = _text.GetGenerationSettings(new Vector2(width, 0f));
            for (int guard = 0; guard <= Message.Length; guard++)
            {
                _generator.Populate(s, settings);
                int at = BadBreak(s);
                if (at < 0) break;
                s = s.Insert(at, "\n");
            }
            _text.text = s;
        }

        /// <summary>行の分かれ目が良くない最初の所の、改行を入れる位置（無ければ -1）。</summary>
        private int BadBreak(string s)
        {
            var lines = _generator.lines;
            for (int i = 1; i < lines.Count; i++)
            {
                int min = lines[i - 1].startCharIdx + 1, start = lines[i].startCharIdx;
                if (start <= min || start >= s.Length || s[start - 1] == '\n') continue;
                int at = start;
                while (at > min && (NotAtLineStart.IndexOf(s[at]) >= 0 || NotAtLineEnd.IndexOf(s[at - 1]) >= 0)) at--;
                if (at != start && at > min) return at;
            }
            return -1;
        }

        // ---------------------------------------------------------------- 空のスロット用のドット絵

        // # = 縁、. = 中、空白 = 透明（上の行から）
        private static readonly string[] BodyDots =
        {
            "  ########  ",
            " #........# ",
            "#..........#",
            "#..........#",
            "#..........#",
            "#..........#",
            "#..........#",
            "#..........#",
            "#..........#",
            "#..........#",
            " #........# ",
            "  ########  ",
        };

        private const int BodyBorder = 4;

        private static readonly string[] TailDots =
        {
            "    ##",
            "   #..",
            "  #...",
            " #....",
            "#.....",
            " #....",
            "  #...",
            "   #..",
            "    ##",
        };

        private static Sprite DotBody => _dotBody != null ? _dotBody : _dotBody = MakeSprite("DotBubble", BodyDots, BodyBorder);
        private static Sprite DotTail => _dotTail != null ? _dotTail : _dotTail = MakeSprite("DotBubbleTail", TailDots, 0);

        private static Sprite MakeSprite(string name, string[] rows, int border)
        {
            int w = rows[0].Length, h = rows.Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    char d = rows[h - 1 - y][x];
                    tex.SetPixel(x, y, d == '#' ? Color.black : d == '.' ? Color.white : Color.clear);
                }
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, Vector4.one * border);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
