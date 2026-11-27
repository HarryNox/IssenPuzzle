using System;
using System.Collections;
using System.Collections.Generic;
using LineBattle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>
    /// ブロックを消す時の「斬る」演出（盤面の上に重ねる）。
    /// 太刀筋・火花は低解像度のテクスチャ（1ドット = dotSize px）に描いてポイントフィルタで拡大する。
    /// SlashEffectConfig に画像があれば、その画像（コマ送り）を代わりに置く。
    /// 斬られたブロックは斬った線で2つに割れ（Mask で半分ずつ切り抜く）、ずれながら消える。
    /// 座標は盤面の左下を原点とした px。
    /// </summary>
    public sealed class SlashEffectView : MonoBehaviour
    {
        private sealed class Stroke
        {
            public Vector2 A, B;
            public float Start, Duration;
            public Sprite[] Frames;
            public float SpriteThickness;
            public Image SpriteImage;
        }

        private sealed class Cut
        {
            public Cell Cell;
            public float Time;
            public Vector2 Point;
            public Vector2 Dir;
            public bool Done;
            public RectTransform Upper, Lower;
            public CanvasGroup UpperGroup, LowerGroup;
            public Image SparkImage;
        }

        private struct Spark
        {
            public float Birth;
            public Vector2 Pos, Vel; // ドット
        }

        private Image[,] _cells;
        private Image[,] _effects;
        private float _cellPitch, _cellSize;
        private Vector2 _boardSize;
        private RectTransform _halvesRoot, _spritesRoot;
        private RawImage _pixels;
        private Texture2D _tex;
        private Color32[] _buf;
        private int _dot;
        private bool _busy;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly List<Spark> _sparks = new List<Spark>();
        private int _seed;

        /// <summary>演出をしていない（割れたブロック・太刀筋・火花が残っていない）。</summary>
        public bool IsIdle => !_busy && _spawned.Count == 0 && (_pixels == null || !_pixels.enabled);

        /// <summary>コードで描いたドット（太刀筋・火花）を今出しているか（確認用）。</summary>
        public bool ShowsPixels => _pixels != null && _pixels.enabled;

        /// <summary>ドットを描いているテクスチャ（確認用）。</summary>
        public Texture2D PixelTexture => _tex;

        /// <summary>今出している、画像スロットの絵（太刀筋・一閃・火花）。</summary>
        public IEnumerable<Image> SpriteImages
        {
            get
            {
                foreach (var go in _spawned)
                    if (go != null && go.name.StartsWith("SlashSprite_")) yield return go.GetComponent<Image>();
            }
        }

        /// <summary>今出している、割れたブロックの半分の数。</summary>
        public int HalfCount
        {
            get
            {
                int n = 0;
                foreach (var go in _spawned) if (go != null && go.name == "SlashHalf") n++;
                return n;
            }
        }

        private static SlashEffectConfig Cfg => SlashEffectConfig.Current;

        public static SlashEffectView Create(RectTransform board, Image[,] cells, Image[,] effects, float cellPitch, float cellSize)
        {
            var rt = UIFactory.CreateRect("Slash", board);
            UIFactory.Stretch(rt);
            var view = rt.gameObject.AddComponent<SlashEffectView>();
            view._cells = cells;
            view._effects = effects;
            view._cellPitch = cellPitch;
            view._cellSize = cellSize;
            view._boardSize = new Vector2(cells.GetLength(0) * cellPitch, cells.GetLength(1) * cellPitch);

            view._halvesRoot = UIFactory.CreateRect("Halves", rt);
            UIFactory.Stretch(view._halvesRoot);

            var px = UIFactory.CreateRect("SlashPixels", rt);
            px.anchorMin = px.anchorMax = Vector2.zero;
            px.pivot = Vector2.zero;
            px.anchoredPosition = Vector2.zero;
            view._pixels = px.gameObject.AddComponent<RawImage>();
            view._pixels.raycastTarget = false;
            view._pixels.enabled = false;

            view._spritesRoot = UIFactory.CreateRect("SlashSprites", rt);
            UIFactory.Stretch(view._spritesRoot);
            return view;
        }

        private void EnsureTexture()
        {
            int dot = Mathf.Max(1, Cfg.dotSize);
            int w = Mathf.CeilToInt(_boardSize.x / dot), h = Mathf.CeilToInt(_boardSize.y / dot);
            if (_tex != null && _dot == dot && _tex.width == w && _tex.height == h) return;
            if (_tex != null) Destroy(_tex);
            _dot = dot;
            _tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "SlashPixels",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            _buf = new Color32[w * h];
            _pixels.texture = _tex;
            _pixels.rectTransform.sizeDelta = new Vector2(w * dot, h * dot);
        }

        private void OnDestroy()
        {
            if (_tex != null) Destroy(_tex);
        }

        // ---------------------------------------------------------------- 入口

        /// <summary>線で消す：start→end の太刀筋が走り、通ったブロックから割れる。</summary>
        public IEnumerator PlayLine(IList<Cell> cleared, Vector2 start, Vector2 end, float splitTime)
        {
            var cfg = Cfg;
            var d = end - start;
            float len = d.magnitude;
            var dir = len > 0.001f ? d / len : Vector2.right;
            // 盤面の端まで斬り抜けて見えるよう、少し延ばす
            float ext = _cellPitch * 0.25f;
            var a = start - dir * ext;
            var b = end + dir * ext;
            float total = len + 2f * ext;

            var strokes = new List<Stroke>
            {
                new Stroke { A = a, B = b, Start = 0f, Duration = cfg.slashTime, Frames = cfg.slashFrames, SpriteThickness = cfg.slashSpriteThickness },
            };
            var n = new Vector2(-dir.y, dir.x);
            var cuts = new List<Cut>();
            foreach (var cell in cleared)
            {
                var c = CellCenter(cell);
                float t = Mathf.Clamp(Vector2.Dot(c - a, dir), 0f, total);
                var q = a + dir * t;
                cuts.Add(new Cut { Cell = cell, Time = cfg.slashTime * (t / total), Point = q, Dir = dir });
            }
            return Run(strokes, cuts, splitTime);
        }

        public IEnumerator PlayStorm(IList<Cell> cleared, IList<(Vector2 a, Vector2 b)> lines, float interval, float splitTime)
        {
            var cfg = Cfg;
            var strokes = new List<Stroke>();
            float ext = _cellPitch * 0.15f;
            for (int i = 0; i < lines.Count; i++)
            {
                var d = lines[i].b - lines[i].a;
                var dir = d.magnitude > 0.001f ? d.normalized : Vector2.right;
                strokes.Add(new Stroke
                {
                    A = lines[i].a - dir * ext, B = lines[i].b + dir * ext, Start = interval * i, Duration = cfg.slashTime,
                    Frames = cfg.slashFrames, SpriteThickness = cfg.slashSpriteThickness,
                });
            }
            var cuts = new List<Cut>();
            foreach (var cell in cleared)
            {
                var c = CellCenter(cell);
                Stroke best = null, nearest = null;
                float bestTime = float.MaxValue, bestT = 0f, nearestDist = float.MaxValue, nearestT = 0f;
                foreach (var st in strokes)
                {
                    var ab = st.B - st.A;
                    float t = Mathf.Clamp01(Vector2.Dot(c - st.A, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
                    float dist = (st.A + ab * t - c).magnitude;
                    float time = st.Start + st.Duration * t;
                    if (dist < _cellPitch * 0.75f && time < bestTime)
                    {
                        best = st;
                        bestTime = time;
                        bestT = t;
                    }
                    if (dist < nearestDist)
                    {
                        nearest = st;
                        nearestDist = dist;
                        nearestT = t;
                    }
                }
                if (best == null)
                {
                    best = nearest;
                    bestT = nearestT;
                }
                if (best == null)
                {
                    cuts.Add(new Cut { Cell = cell, Time = 0f, Point = c, Dir = Vector2.right });
                    continue;
                }
                var sdir = (best.B - best.A).normalized;
                cuts.Add(new Cut { Cell = cell, Time = best.Start + best.Duration * bestT, Point = best.A + (best.B - best.A) * bestT, Dir = sdir });
            }
            return Run(strokes, cuts, splitTime);
        }

        /// <summary>連鎖で消す（線ではない）：消えるブロックごとに斜めの一閃。</summary>
        public IEnumerator PlayCuts(IList<Cell> cleared, float splitTime)
        {
            var cfg = Cfg;
            var strokes = new List<Stroke>();
            var cuts = new List<Cut>();
            float half = _cellSize * 0.62f;
            foreach (var cell in cleared)
            {
                var c = CellCenter(cell);
                // マスごとに右上がり／右下がりを交互にして、並んだ時に×字に見えるようにする
                var dir = ((cell.Col + cell.Row) & 1) == 0 ? new Vector2(1f, 1f).normalized : new Vector2(1f, -1f).normalized;
                strokes.Add(new Stroke
                {
                    A = c - dir * half, B = c + dir * half, Start = 0f, Duration = cfg.cutTime,
                    Frames = cfg.CutFramesOrSlash, SpriteThickness = cfg.cutSpriteThickness,
                });
                cuts.Add(new Cut { Cell = cell, Time = cfg.cutTime * 0.5f, Point = c, Dir = dir });
            }
            return Run(strokes, cuts, splitTime);
        }

        private Vector2 CellCenter(Cell c) => new Vector2((c.Col + 0.5f) * _cellPitch, (c.Row + 0.5f) * _cellPitch);

        // ---------------------------------------------------------------- 進行

        private IEnumerator Run(List<Stroke> strokes, List<Cut> cuts, float splitTime)
        {
            _busy = true;
            var cfg = Cfg;
            EnsureTexture();
            _sparks.Clear();
            var rng = new System.Random(unchecked(++_seed * 7919));

            float end = 0f;
            foreach (var s in strokes) end = Mathf.Max(end, s.Start + s.Duration * (1f + cfg.slashTrail));
            foreach (var c in cuts) end = Mathf.Max(end, c.Time + Mathf.Max(splitTime, cfg.sparkLife));

            float e = 0f;
            while (true)
            {
                Apply(e, strokes, cuts, splitTime, rng);
                if (e >= end) break;
                yield return null;
                e += Time.deltaTime;
            }
            foreach (var c in cuts) _effects[c.Cell.Col, c.Cell.Row].gameObject.SetActive(false);
            Clear();
            _busy = false;
        }

        private void Clear()
        {
            foreach (var go in _spawned) if (go != null) Destroy(go);
            _spawned.Clear();
            _sparks.Clear();
            _pixels.enabled = false;
        }

        private static float Progress(float elapsed, float duration)
        {
            if (elapsed < 0f) return 0f;
            return duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
        }

        private void Apply(float e, List<Stroke> strokes, List<Cut> cuts, float splitTime, System.Random rng)
        {
            var cfg = Cfg;
            bool drew = false;
            Array.Clear(_buf, 0, _buf.Length);

            foreach (var s in strokes)
            {
                float head = Progress(e - s.Start, s.Duration);
                float tail = Progress(e - s.Start - s.Duration * cfg.slashTrail, s.Duration);
                bool visible = e >= s.Start && tail < 1f;
                if (s.Frames != null && s.Frames.Length > 0)
                {
                    UpdateStrokeSprite(s, e, visible);
                }
                else if (visible && head > tail)
                {
                    DrawStroke(s.A / _dot, s.B / _dot, tail, head, cfg);
                    drew = true;
                }
            }

            foreach (var c in cuts)
            {
                if (!c.Done && e >= c.Time) DoCut(c, rng, cfg);
                if (!c.Done) continue;
                float k = Progress(e - c.Time, splitTime);
                UpdateHalves(c, k, cfg);
                var fx = _effects[c.Cell.Col, c.Cell.Row];
                fx.rectTransform.localScale = Vector3.one * (1f + 0.6f * k);
                fx.gameObject.SetActive(k < 1f);
                if (c.SparkImage != null)
                {
                    float sk = Progress(e - c.Time, cfg.sparkLife);
                    var frames = cfg.sparkFrames;
                    c.SparkImage.gameObject.SetActive(sk < 1f);
                    c.SparkImage.sprite = frames[Mathf.Min(frames.Length - 1, (int)(sk * frames.Length))];
                }
            }

            for (int i = 0; i < _sparks.Count; i++)
            {
                var sp = _sparks[i];
                float age = e - sp.Birth;
                if (age < 0f || age >= cfg.sparkLife) continue;
                var p = sp.Pos + sp.Vel * age + new Vector2(0f, -40f) * (0.5f * age * age);
                bool young = age < cfg.sparkLife * 0.5f;
                var col = (Color32)(young ? cfg.sparkColor : cfg.sparkFadeColor);
                Plot(p, col);
                if (young) Plot(p - sp.Vel.normalized * 1.2f, col);
                drew = true;
            }

            _pixels.enabled = drew;
            if (drew)
            {
                _tex.SetPixels32(_buf);
                _tex.Apply(false);
            }
        }

        // ---------------------------------------------------------------- ドット

        private void Plot(Vector2 p, Color32 c)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
            if (x < 0 || y < 0 || x >= _tex.width || y >= _tex.height) return;
            _buf[y * _tex.width + x] = c;
        }

        /// <summary>a→b（ドット）の tail〜head の区間に、先頭が太く尻尾が細い太刀筋を描く。芯は白、ふちは薄い水色。</summary>
        private void DrawStroke(Vector2 a, Vector2 b, float tail, float head, SlashEffectConfig cfg)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return;
            var dir = d / len;
            var p0 = a + d * tail;
            var p1 = a + d * head;
            float maxHalf = cfg.slashHalfWidth;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p0.x, p1.x) - maxHalf - 1));
            int x1 = Mathf.Min(_tex.width - 1, Mathf.CeilToInt(Mathf.Max(p0.x, p1.x) + maxHalf + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p0.y, p1.y) - maxHalf - 1));
            int y1 = Mathf.Min(_tex.height - 1, Mathf.CeilToInt(Mathf.Max(p0.y, p1.y) + maxHalf + 1));
            var core = (Color32)cfg.slashCoreColor;
            var edge = (Color32)cfg.slashEdgeColor;
            float span = Mathf.Max(0.0001f, head - tail);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    var rel = new Vector2(x + 0.5f, y + 0.5f) - a;
                    float t = Vector2.Dot(rel, dir) / len;
                    if (t < tail || t > head) continue;
                    float s = (t - tail) / span;                       // 0 = 尻尾、1 = 先頭
                    float tip = Mathf.Clamp01((head - t) * len / 3f);  // 先頭の3ドットでとがらせる
                    float w = 0.5f + (maxHalf - 0.5f) * s * tip;
                    float dist = Mathf.Abs(rel.x * dir.y - rel.y * dir.x);
                    if (dist > w) continue;
                    _buf[y * _tex.width + x] = dist <= w - 1.2f ? core : edge;
                }
            }
        }

        // ---------------------------------------------------------------- 画像スロット

        private void UpdateStrokeSprite(Stroke s, float e, bool visible)
        {
            if (s.SpriteImage == null)
            {
                if (!visible) return;
                var d = s.B - s.A;
                var img = NewImage("SlashSprite_Slash", _spritesRoot);
                var rt = img.rectTransform;
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = s.A;
                rt.sizeDelta = new Vector2(d.magnitude, s.SpriteThickness);
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                s.SpriteImage = img;
            }
            float total = s.Duration * (1f + Cfg.slashTrail);
            float k = Progress(e - s.Start, total);
            s.SpriteImage.sprite = s.Frames[Mathf.Min(s.Frames.Length - 1, (int)(k * s.Frames.Length))];
            s.SpriteImage.gameObject.SetActive(visible);
        }

        private Image NewImage(string name, Transform parent)
        {
            var rt = UIFactory.CreateRect(name, parent);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            _spawned.Add(rt.gameObject);
            return img;
        }

        // ---------------------------------------------------------------- 割れる

        private void DoCut(Cut c, System.Random rng, SlashEffectConfig cfg)
        {
            c.Done = true;
            var src = _cells[c.Cell.Col, c.Cell.Row];
            var center = CellCenter(c.Cell);
            var n = new Vector2(-c.Dir.y, c.Dir.x);
            // 斬った線（Point を通り Dir 向き）からマスの中心までの符号つき距離。線がマスの端をかすめた時は割れ目も端寄り
            float off = Mathf.Clamp(Vector2.Dot(center - c.Point, n), -_cellSize * 0.4f, _cellSize * 0.4f);
            var q = center - n * off;
            c.Point = q;
            float angle = Mathf.Atan2(c.Dir.y, c.Dir.x) * Mathf.Rad2Deg;
            if (src.enabled)
            {
                c.Upper = MakeHalf(src, q, angle, off, true, out c.UpperGroup);
                c.Lower = MakeHalf(src, q, angle, off, false, out c.LowerGroup);
            }
            src.rectTransform.localScale = Vector3.zero;

            var fx = _effects[c.Cell.Col, c.Cell.Row];
            fx.gameObject.SetActive(true);
            fx.rectTransform.localScale = Vector3.one;

            if (cfg.sparkFrames != null && cfg.sparkFrames.Length > 0)
            {
                var img = NewImage("SlashSprite_Spark", _spritesRoot);
                var rt = img.rectTransform;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = q;
                rt.sizeDelta = Vector2.one * cfg.sparkSpriteSize;
                rt.localRotation = Quaternion.Euler(0f, 0f, angle);
                img.sprite = cfg.sparkFrames[0];
                c.SparkImage = img;
            }
            else
            {
                var qd = q / _dot;
                for (int i = 0; i < cfg.sparksPerCut; i++)
                {
                    // 斬った線から左右に散る（線の向きの成分は弱め）
                    float side = (i & 1) == 0 ? 1f : -1f;
                    float along = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.8f;
                    var v = (n * side + c.Dir * along).normalized;
                    float speed = Mathf.Lerp(cfg.sparkSpeed.x, cfg.sparkSpeed.y, (float)rng.NextDouble());
                    _sparks.Add(new Spark { Birth = c.Time, Pos = qd, Vel = v * speed });
                }
            }
        }

        /// <summary>斬った線より上（法線側）か下の半分を、回した Mask で切り抜いたブロックの写し。</summary>
        private RectTransform MakeHalf(Image src, Vector2 q, float angle, float off, bool upper, out CanvasGroup group)
        {
            var rt = UIFactory.CreateRect("SlashHalf", _halvesRoot);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, upper ? 0f : 1f);
            rt.anchoredPosition = q;
            rt.sizeDelta = Vector2.one * (_cellSize * 1.6f);
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            var maskImg = rt.gameObject.AddComponent<Image>();
            maskImg.raycastTarget = false;
            rt.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            group = rt.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            _spawned.Add(rt.gameObject);

            var child = UIFactory.CreateRect("Block", rt);
            child.anchorMin = child.anchorMax = rt.pivot;
            child.pivot = new Vector2(0.5f, 0.5f);
            child.anchoredPosition = new Vector2(0f, off);
            child.sizeDelta = Vector2.one * _cellSize;
            child.localRotation = Quaternion.Euler(0f, 0f, -angle);
            var img = child.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            img.sprite = src.sprite;
            img.color = src.color;
            img.type = src.type;
            img.preserveAspect = src.preserveAspect;
            return rt;
        }

        private void UpdateHalves(Cut c, float k, SlashEffectConfig cfg)
        {
            if (c.Upper == null) return;
            float ease = 1f - (1f - k) * (1f - k);
            var n = new Vector2(-c.Dir.y, c.Dir.x);
            var shift = Snap(c.Dir * (cfg.splitSlide * ease) + n * (cfg.splitGap * ease));
            c.Upper.anchoredPosition = c.Point + shift;
            c.Lower.anchoredPosition = c.Point - shift;
            // 後半で4段階に薄くなって消える（ドットらしく、なめらかにはしない）
            float alpha = k < 0.5f ? 1f : Mathf.Ceil((1f - (k - 0.5f) * 2f) * 4f) / 4f;
            if (k >= 1f) alpha = 0f;
            c.UpperGroup.alpha = c.LowerGroup.alpha = alpha;
        }

        /// <summary>ずれをドットの大きさの倍数にそろえる。</summary>
        private Vector2 Snap(Vector2 v) => new Vector2(Mathf.Round(v.x / _dot) * _dot, Mathf.Round(v.y / _dot) * _dot);
    }
}
