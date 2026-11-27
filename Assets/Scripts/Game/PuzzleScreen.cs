using System;
using System.Collections;
using System.Collections.Generic;
using LineBattle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>
    /// 右のパズルゾーン（7x7 の盤面・線を引く入力・消去／落下の演出）を持つ画面の共通部分。
    /// バトル（BattleScreen）とスコアアタック（ScoreAttackScreen）がこれを使い、左のゾーンとターンの結果の扱いだけを持つ。
    /// チュートリアル（TutorialGuide）は、入力の止め・線の絞り込み・ヒントのマス・ターン終了の通知をここから使う。
    /// </summary>
    public abstract class PuzzleScreen : MonoBehaviour
    {
        public const float BattleZoneWidth = 480f;
        public const float CellPitch = 134f;
        public const float CellSize = 128f;
        /// <summary>左ゾーン・キャラ選択・リザルトでキャラを収める大きさ（112x96 の絵なら 3 倍の 336x288）。</summary>
        public static readonly Vector2 CharacterBox = new Vector2(340f, 300f);
        /// <summary>チュートリアルの間、キャラ（吹き出しで話す）を出す左上の位置と大きさ（112x96 の絵なら 2 倍の 224x192）。</summary>
        public static readonly Vector2 TutorialCharacterPos = new Vector2(124f, 956f);
        public static readonly Vector2 TutorialCharacterBox = new Vector2(240f, 200f);
        public static readonly Vector2 BoardCenter = new Vector2(1200f, 540f);

        /// <summary>Skin が空の時のブロックの色（色の区別はルールそのものなので単色で出す）。</summary>
        public static Color FallbackBlockColor(int color) => FallbackBlockColors[color % FallbackBlockColors.Length];

        private static readonly Color[] FallbackBlockColors =
        {
            new Color32(0xE9, 0x48, 0x3F, 0xFF), // 赤
            new Color32(0x5B, 0x72, 0xF2, 0xFF), // 青
            new Color32(0xF9, 0xDC, 0x6E, 0xFF), // 黄
            new Color32(0x4C, 0xBF, 0x6B, 0xFF), // 緑
            new Color32(0xA3, 0x66, 0xD9, 0xFF), // 紫
            new Color32(0x4F, 0xD0, 0xE8, 0xFF), // 水色
        };

        protected GameRoot Root;
        protected UIFactory UI;
        protected GameConfig Config;
        protected SkinConfig Skin;

        private RectTransform _boardRoot;
        private Image[,] _cells;
        private Image[,] _previews;
        private Image[,] _effects;
        private int[] _shown;
        private Image _line;
        private Text _chainText;
        private SlashEffectView _slash;
        private Vec2? _slashFrom, _slashTo;
        private SpecialGaugeView _gauge;
        private CutInView _cutIn;

        private bool _dragging;
        private Vec2 _dragStart;
        private float _previewPulse;
        private readonly HashSet<Cell> _hint = new HashSet<Cell>();

        public Difficulty Difficulty { get; protected set; }
        public bool IsBusy { get; protected set; }
        public bool IsDragging => _dragging;
        public int TurnsPlayed { get; protected set; }
        public RectTransform BoardRect => _boardRoot;

        /// <summary>このプレイの記録（引いた本数・消したブロック数・最大連鎖）。ターンが始まった時点で数える。</summary>
        public PlayStats Stats { get; } = new PlayStats();

        /// <summary>今表示している盤面の色（row*Width+col の並び。ロジックの盤面と比べる用）。</summary>
        public int[] ShownBoard => (int[])_shown.Clone();

        /// <summary>落下・消去の演出の途中でなく、すべてのブロックが自分のマスに元の大きさで置かれているか。</summary>
        public bool ViewIsSettled
        {
            get
            {
                for (int r = 0; r < PuzzleBoard.Height; r++)
                    for (int c = 0; c < PuzzleBoard.Width; c++)
                    {
                        var rt = _cells[c, r].rectTransform;
                        if ((rt.anchoredPosition - CellCenter(c, r)).sqrMagnitude > 0.01f) return false;
                        if (rt.localScale != Vector3.one) return false;
                        if (_effects[c, r].gameObject.activeSelf) return false;
                    }
                return _slash.IsIdle;
            }
        }

        /// <summary>連鎖数・個数×倍率の文字（演出の確認用）。</summary>
        public string ChainLabel => _chainText.text;

        /// <summary>消す時の「斬る」演出（確認用）。</summary>
        public SlashEffectView Slash => _slash;

        /// <summary>チュートリアルとして動かしている（勝ち負け・終了でリザルトへ行かず、記録もしない）。</summary>
        public bool IsTutorial { get; set; }

        /// <summary>true の間は線を引けない（チュートリアルの説明を読んでいる間など）。</summary>
        public bool InputLocked { get; set; }

        /// <summary>null 以外なら、離した時に消えるマスをこれに渡し、false なら線を取り消す（ターンは進まない）。</summary>
        public Func<List<Cell>, bool> LineFilter { get; set; }

        /// <summary>1ターンの演出が終わった時（リザルトへ移る場合を除く）。</summary>
        public event Action TurnFinished;

        /// <summary>盤面のルール側の状態。</summary>
        public abstract Board PuzzleBoard { get; }

        public abstract SpecialState Special { get; }
        public string SpecialName { get; protected set; } = "";
        public SpecialGaugeView Gauge => _gauge;
        public CutInView CutIn => _cutIn;
        public bool IsPlayingSpecial { get; private set; }

        /// <summary>自機のキャラの表示（チュートリアルでは左上で案内する）。</summary>
        public CharacterView PlayerView { get; private set; }

        protected abstract float LineThickness { get; }

        /// <summary>勝ち負け・終了が決まっていない（まだ線を引ける）。</summary>
        protected abstract bool IsPlayable { get; }

        /// <summary>終盤（バトルの最後の敵・スコアアタックの残りわずか）に入っている。BGM の切り替えに使う。</summary>
        public abstract bool IsFinale { get; }

        protected abstract List<Cell> ComputeCells(Vec2 start, Vec2 end);
        protected abstract bool CanStartAt(Vec2 p);

        /// <summary>線を1本引いてターンを進める。ターンが始まったら演出を始めて true。</summary>
        protected abstract bool PlayLine(Vec2 start, Vec2 end);

        public bool AcceptsInput => !IsBusy && !InputLocked && IsPlayable && (Root == null || !Root.IsPlayStopped);

        /// <summary>予告（またはヒント）で光っているマス。</summary>
        public List<Cell> PreviewedCells
        {
            get
            {
                var list = new List<Cell>();
                for (int r = 0; r < PuzzleBoard.Height; r++)
                    for (int c = 0; c < PuzzleBoard.Width; c++)
                        if (_previews[c, r].gameObject.activeSelf) list.Add(new Cell(c, r));
                return list;
            }
        }

        protected void InitBase(GameRoot root, UIFactory ui, GameConfig config, SkinConfig skin, Difficulty difficulty)
        {
            Root = root;
            UI = ui;
            Config = config;
            Skin = skin;
            Difficulty = difficulty;
        }

        // ---------------------------------------------------------------- 組み立て

        /// <summary>選んだキャラを待機ポーズで出す。チュートリアルの間は左上（吹き出しの横）に小さめに出す。</summary>
        protected CharacterView BuildPlayer(Vector2 pos, Color? fallback = null, float fallbackSize = 0f)
        {
            PlayerView = IsTutorial
                ? new CharacterView("Player", transform, TutorialCharacterPos.x, TutorialCharacterPos.y, TutorialCharacterBox,
                    fallback, Mathf.Min(fallbackSize, TutorialCharacterBox.y))
                : new CharacterView("Player", transform, pos.x, pos.y, CharacterBox, fallback, fallbackSize);
            PlayerView.Show(Root.SelectedCharacter, CharacterPose.Idle);
            return PlayerView;
        }

        /// <summary>右のパズルゾーン（背景・枠・盤面・入力・連鎖の文字）。背景・枠は Skin が空なら描かない。</summary>
        protected void BuildPuzzleZone()
        {
            var t = transform;
            int w = PuzzleBoard.Width, h = PuzzleBoard.Height;
            _shown = new int[w * h];

            UIFactory.CreateBackground("PuzzleBackground", t, Skin.puzzleBackground,
                BattleZoneWidth + (1920 - BattleZoneWidth) / 2, 540, 1920 - BattleZoneWidth, 1080, extendLeft: false);
            UIFactory.CreateSkinImage("BoardFrame", t, Skin.boardFrame, BoardCenter.x, BoardCenter.y, 940, 940);

            float boardSize = CellPitch * w;
            _boardRoot = UIFactory.CreateRect("Board", t);
            UIFactory.Place(_boardRoot, BoardCenter.x, BoardCenter.y, boardSize, CellPitch * h);
            _boardRoot.gameObject.AddComponent<RectMask2D>();

            _cells = new Image[w, h];
            _effects = new Image[w, h];
            _previews = new Image[w, h];
            var cellLayer = UIFactory.CreateRect("Cells", _boardRoot);
            UIFactory.Stretch(cellLayer);
            var effectLayer = UIFactory.CreateRect("Effects", _boardRoot);
            UIFactory.Stretch(effectLayer);
            _slash = SlashEffectView.Create(_boardRoot, _cells, _effects, CellPitch, CellSize);
            var previewLayer = UIFactory.CreateRect("Previews", _boardRoot);
            UIFactory.Stretch(previewLayer);
            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    var p = CellCenter(c, r);
                    _cells[c, r] = UIFactory.CreateImage($"Cell_{c}_{r}", cellLayer, null, Color.white, p.x, p.y, CellSize, CellSize);
                    _effects[c, r] = UIFactory.CreateSkinImage($"Effect_{c}_{r}", effectLayer, Skin.clearEffect, p.x, p.y, CellSize, CellSize);
                    _effects[c, r].gameObject.SetActive(false);
                    _previews[c, r] = UIFactory.CreateImage($"Preview_{c}_{r}", previewLayer, Skin.previewFrame, new Color(1f, 1f, 0.6f, 0.6f), p.x, p.y, CellSize, CellSize);
                    _previews[c, r].gameObject.SetActive(false);
                }
            }

            _line = UIFactory.CreateImage("Line", _boardRoot, Skin.line, new Color(0.1f, 0.1f, 0.1f, 0.85f), 0, 0, 1, 1);
            _line.rectTransform.pivot = new Vector2(0f, 0.5f);
            _line.gameObject.SetActive(false);

            // パズルゾーン全体で入力を受ける。盤面の外で押した場合は何も起きず、盤面の外で離した場合は端で線を切る。
            var input = UIFactory.CreateImage("BoardInput", t, null, Color.clear,
                BattleZoneWidth + (1920 - BattleZoneWidth) / 2, 540, 1920 - BattleZoneWidth, 1080, raycast: true);
            input.gameObject.AddComponent<BoardInput>().Owner = this;

            _chainText = UI.CreateText("ChainText", t, "", 90, BoardCenter.x, BoardCenter.y, 900, 200);

            if (Special.Kind == SpecialKind.None) return;
            _gauge = new SpecialGaugeView(UI, t, Skin);
            _cutIn = new CutInView(UI, t, Skin);
            RefreshSpecialHud();
        }

        protected SpecialConfig SelectedSpecial => IsTutorial ? new SpecialConfig(SpecialKind.None, "") : Root.SelectedSpecial;

        protected void RefreshSpecialHud()
        {
            if (_gauge == null) return;
            _gauge.Set(Special.GaugeRatio);
            _gauge.SetBan(Special.BannedColor, Special.BanTurnsLeft);
        }

        private static Vector2 CellCenter(float col, float row) =>
            new Vector2((col + 0.5f) * CellPitch, (row + 0.5f) * CellPitch);

        private void SetCellColor(Image img, int color)
        {
            if (color == Board.Empty)
            {
                img.enabled = false;
                return;
            }
            img.enabled = true;
            UIFactory.SetSprite(img, Skin.Block(color), FallbackBlockColor(color));
        }

        protected void ShowBoard(int[] snapshot)
        {
            int w = PuzzleBoard.Width, h = PuzzleBoard.Height;
            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    var img = _cells[c, r];
                    SetCellColor(img, snapshot[r * w + c]);
                    _shown[r * w + c] = snapshot[r * w + c];
                    img.rectTransform.anchoredPosition = CellCenter(c, r);
                    img.rectTransform.localScale = Vector3.one;
                }
            }
        }

        /// <summary>盤面の表示を今のロジック盤面に合わせる。</summary>
        public void RefreshBoardView() => ShowBoard(PuzzleBoard.Snapshot());

        /// <summary>盤面の中身を決まった盤面に置き換える（チュートリアル用）。</summary>
        public void LoadBoard(Board src)
        {
            TutorialBoards.CopyInto(src, PuzzleBoard);
            RefreshBoardView();
        }

        /// <summary>線を引いていない間も光らせておくマス（チュートリアルで「ここを押す」を示す）。空で消す。</summary>
        public void SetHint(IEnumerable<Cell> cells)
        {
            _hint.Clear();
            if (cells != null) foreach (var c in cells) _hint.Add(c);
            if (!_dragging) ShowHint();
        }

        private void ShowHint()
        {
            for (int r = 0; r < PuzzleBoard.Height; r++)
                for (int c = 0; c < PuzzleBoard.Width; c++)
                    _previews[c, r].gameObject.SetActive(_hint.Contains(new Cell(c, r)));
        }

        // ---------------------------------------------------------------- 入力

        public Vec2 ScreenToBoard(Vector2 screenPos)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_boardRoot, screenPos, CanvasCamera, out var local);
            var size = _boardRoot.rect.size;
            return new Vec2((local.x + size.x / 2) / CellPitch, (local.y + size.y / 2) / CellPitch);
        }

        public Vector2 BoardToScreen(Vec2 boardPos)
        {
            var size = _boardRoot.rect.size;
            var local = new Vector3(boardPos.X * CellPitch - size.x / 2, boardPos.Y * CellPitch - size.y / 2, 0f);
            return RectTransformUtility.WorldToScreenPoint(CanvasCamera, _boardRoot.TransformPoint(local));
        }

        private Camera CanvasCamera =>
            Root.Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : Root.Canvas.worldCamera;

        public void BeginLine(Vector2 screenPos)
        {
            if (!AcceptsInput) return;
            var p = ScreenToBoard(screenPos);
            if (!CanStartAt(p)) return;
            _dragging = true;
            _dragStart = p;
            UpdatePreview(p);
            Root.Sound.PlaySe(SoundCue.LineStart);
        }

        /// <summary>引いている途中の線を取り消す（一時停止した時など）。ターンは進まない。</summary>
        public void CancelLine()
        {
            if (!_dragging) return;
            _dragging = false;
            HidePreview();
        }

        public void UpdateLine(Vector2 screenPos)
        {
            if (!_dragging) return;
            UpdatePreview(ScreenToBoard(screenPos));
        }

        public void EndLine(Vector2 screenPos)
        {
            if (!_dragging) return;
            _dragging = false;
            HidePreview();
            var end = ScreenToBoard(screenPos);
            if (LineFilter != null && !LineFilter(ComputeCells(_dragStart, end))) return;
            _slashFrom = _dragStart;
            _slashTo = end;
            if (!PlayLine(_dragStart, end)) return;
            TurnsPlayed++;
        }

        private void UpdatePreview(Vec2 end)
        {
            var set = new HashSet<Cell>(ComputeCells(_dragStart, end));
            for (int r = 0; r < PuzzleBoard.Height; r++)
                for (int c = 0; c < PuzzleBoard.Width; c++)
                    _previews[c, r].gameObject.SetActive(set.Contains(new Cell(c, r)));

            var clipped = LineHitTest.ClipEndToBoard(_dragStart, end, PuzzleBoard.Width, PuzzleBoard.Height);
            var a = new Vector2(_dragStart.X * CellPitch, _dragStart.Y * CellPitch);
            var b = new Vector2(clipped.X * CellPitch, clipped.Y * CellPitch);
            var d = b - a;
            var rt = _line.rectTransform;
            rt.anchoredPosition = a;
            rt.sizeDelta = new Vector2(Mathf.Max(d.magnitude, 1f), LineThickness * CellPitch);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            _line.gameObject.SetActive(d.magnitude > 1f);
        }

        private void HidePreview()
        {
            _line.gameObject.SetActive(false);
            ShowHint();
        }

        protected virtual void Update()
        {
            _gauge?.Tick(Time.deltaTime);
            if (!_dragging && _hint.Count == 0) return;
            // 予告枠をゆっくり明滅させる
            _previewPulse += Time.unscaledDeltaTime * 6f;
            float a = 0.65f + 0.35f * Mathf.Sin(_previewPulse);
            foreach (var p in _previews)
            {
                var c = p.color;
                c.a = a;
                p.color = c;
            }
        }

        // ---------------------------------------------------------------- 演出

        /// <summary>線で消す → 落下・補充 → 連鎖、を1段ずつ見せる。最後に「○個 × 倍率」を出す。</summary>
        protected IEnumerator AnimatePuzzle(TurnReport puzzle, IList<SlashLine> storm = null)
        {
            foreach (var step in puzzle.Steps)
            {
                if (step.ChainIndex > 0) ShowChainText($"{step.ChainIndex}連鎖！");
                Root.Sound.PlaySe(step.ChainIndex > 0 ? SoundCue.Chain : SoundCue.LineClear);
                yield return AnimateStep(step, storm);
                yield return Wait(Config.chainPause);
            }
            if (puzzle.Steps.Count > 0) ShowChainText($"{puzzle.TotalCleared}個 × {puzzle.Multiplier:0.0#}");
            _slashFrom = _slashTo = null;
        }

        private IEnumerator AnimateStep(ResolveStep step, IList<SlashLine> storm)
        {
            ShowBoard(step.BoardBefore);

            // 斬られて消える：線は始点→終点の太刀筋、連鎖（と押してすぐ離した時）はマスごとの一閃
            if (step.ChainIndex == 0 && storm != null)
            {
                var lines = new List<(Vector2 a, Vector2 b)>();
                foreach (var l in storm)
                    lines.Add((new Vector2(l.A.X * CellPitch, l.A.Y * CellPitch), new Vector2(l.B.X * CellPitch, l.B.Y * CellPitch)));
                float interval = Mathf.Min(Config.specialSlashInterval, 0.8f / Mathf.Max(1, lines.Count));
                yield return _slash.PlayStorm(step.Cleared, lines, interval, Config.clearTime);
            }
            else if (step.ChainIndex == 0 && TrySlashLine(out var from, out var to))
                yield return _slash.PlayLine(step.Cleared, from, to, Config.clearTime);
            else
                yield return _slash.PlayCuts(step.Cleared, Config.clearTime);

            // 落下・補充：落下後の盤面を、元の高さから落とす
            var fromRow = new Dictionary<Cell, int>();
            foreach (var m in step.Moves) fromRow[new Cell(m.Col, m.ToRow)] = m.FromRow;
            foreach (var s in step.Spawns) fromRow[new Cell(s.Col, s.ToRow)] = s.FromRow;

            ShowBoard(step.BoardAfter);
            var falling = new List<(Image img, Vector2 from, Vector2 to)>();
            foreach (var kv in fromRow)
            {
                var img = _cells[kv.Key.Col, kv.Key.Row];
                falling.Add((img, CellCenter(kv.Key.Col, kv.Value), CellCenter(kv.Key.Col, kv.Key.Row)));
            }
            yield return Tween(Config.fallTime, k =>
            {
                float e = k * k;
                foreach (var f in falling) f.img.rectTransform.anchoredPosition = Vector2.LerpUnclamped(f.from, f.to, e);
            });
            ShowBoard(step.BoardAfter);
        }

        /// <summary>最後に引いた線（盤面の端で切った物）を盤面の px で。短すぎる（押してすぐ離した）なら false。</summary>
        private bool TrySlashLine(out Vector2 from, out Vector2 to)
        {
            from = to = Vector2.zero;
            if (_slashFrom == null || _slashTo == null) return false;
            var a = _slashFrom.Value;
            var b = LineHitTest.ClipEndToBoard(a, _slashTo.Value, PuzzleBoard.Width, PuzzleBoard.Height);
            from = new Vector2(a.X * CellPitch, a.Y * CellPitch);
            to = new Vector2(b.X * CellPitch, b.Y * CellPitch);
            return (to - from).magnitude > Mathf.Max(Config.tapThreshold, 0.05f) * CellPitch;
        }

        protected void ShowChainText(string text) => _chainText.text = text;

        protected IEnumerator PlaySpecialEffect(SpecialReport report)
        {
            IsPlayingSpecial = true;
            _gauge?.Set(1f);
            yield return Wait(Config.specialReadyPause);
            _gauge?.Set(0f);
            Root.Sound.PlaySe(SoundCue.Special);
            PlayerView.SetPose(CharacterPose.Attack);
            if (_cutIn != null) yield return _cutIn.Play(Root.SelectedCharacter, SpecialName, Config.cutInTime);
            PlayerView.SetPose(CharacterPose.Idle);
            Stats.AddSpecial(report.Puzzle);
            if (report.Kind == SpecialKind.MettaSlash)
            {
                yield return AnimatePuzzle(report.Puzzle, report.Slashes);
            }
            else
            {
                yield return AnimateRecolor(report);
                RefreshSpecialHud();
                if (report.Puzzle.Steps.Count > 0) yield return AnimatePuzzle(report.Puzzle);
            }
            RefreshSpecialHud();
            IsPlayingSpecial = false;
        }

        private IEnumerator AnimateRecolor(SpecialReport report)
        {
            if (report.BoardBeforeRecolor == null) yield break;
            ShowBoard(report.BoardBeforeRecolor);
            if (report.Recolored.Count == 0) yield break;
            Root.Sound.PlaySe(SoundCue.Chain);
            bool swapped = false;
            yield return Tween(Config.recolorTime, k =>
            {
                if (!swapped && k >= 0.5f)
                {
                    ShowBoard(report.BoardAfterRecolor);
                    swapped = true;
                }
                float scale = k < 0.5f ? 1f - k * 2f : (k - 0.5f) * 2f;
                foreach (var c in report.Recolored) _cells[c.Col, c.Row].rectTransform.localScale = Vector3.one * scale;
            });
            ShowBoard(report.BoardAfterRecolor);
        }

        /// <summary>ターンの演出を終え、入力を受け付ける状態に戻す。</summary>
        protected void FinishTurn()
        {
            IsBusy = false;
            TurnFinished?.Invoke();
        }

        protected static IEnumerator Wait(float seconds)
        {
            if (seconds <= 0f)
            {
                yield return null;
                yield break;
            }
            for (float e = 0f; e < seconds; e += Time.deltaTime) yield return null;
        }

        protected static IEnumerator Tween(float seconds, Action<float> apply)
        {
            if (seconds > 0f)
            {
                for (float e = 0f; e < seconds; e += Time.deltaTime)
                {
                    apply(Mathf.Clamp01(e / seconds));
                    yield return null;
                }
            }
            apply(1f);
            yield return null;
        }
    }
}
