using System;
using System.Collections.Generic;

namespace LineBattle.Core
{
    public enum SpecialKind
    {
        None,
        MettaSlash,
        ColorBan,
    }

    public sealed class SpecialParams
    {
        public SpecialKind Kind = SpecialKind.None;
        public int GaugeMax = 100;
        public int SlashCells = 24;
        public float SlashLengthMin = 2f;
        public float SlashLengthMax = 4f;
        public int BanTurns = 2;
        public bool RecolorMakesChains = true;
    }

    public readonly struct SlashLine
    {
        public readonly Vec2 A;
        public readonly Vec2 B;

        public SlashLine(Vec2 a, Vec2 b)
        {
            A = a;
            B = b;
        }
    }

    public sealed class SpecialReport
    {
        public SpecialKind Kind;
        public List<SlashLine> Slashes = new List<SlashLine>();
        public int BannedColor = Board.Empty;
        public int BanTurns;
        public List<Cell> Recolored = new List<Cell>();
        public int[] BoardBeforeRecolor;
        public int[] BoardAfterRecolor;
        public TurnReport Puzzle;
        public int Gained => Puzzle != null ? Puzzle.Damage : 0;
    }

    public sealed class SpecialState
    {
        private readonly SpecialParams _params;

        public SpecialState(SpecialParams p)
        {
            _params = p ?? new SpecialParams();
        }

        public SpecialKind Kind => _params.Kind;
        public int GaugeMax => Math.Max(1, _params.GaugeMax);
        public int Gauge { get; private set; }
        public float GaugeRatio => Math.Min(1f, Gauge / (float)GaugeMax);
        public bool IsReady => Kind != SpecialKind.None && Gauge >= GaugeMax;
        public int BanTurnsLeft { get; private set; }
        public int BannedColor { get; private set; } = Board.Empty;
        public bool IsBanActive => BanTurnsLeft > 0;
        public int Activations { get; private set; }

        public void AfterTurn(Board board, TurnReport report)
        {
            if (BanTurnsLeft > 0)
            {
                BanTurnsLeft--;
                if (BanTurnsLeft == 0)
                {
                    BannedColor = Board.Empty;
                    board.BannedColor = Board.Empty;
                }
            }
            if (Kind == SpecialKind.None || report == null) return;
            Gauge = Math.Min(GaugeMax, Gauge + report.TotalCleared);
        }

        public void SetGauge(int value) => Gauge = Math.Max(0, Math.Min(GaugeMax, value));

        public SpecialReport Activate(Board board, GameRandom rng, DamageRule rule, float thickness)
        {
            if (!IsReady) return null;
            Gauge = 0;
            Activations++;
            var report = new SpecialReport { Kind = Kind };
            if (Kind == SpecialKind.MettaSlash)
            {
                var cells = PickSlashes(board, rng, thickness, report.Slashes);
                report.Puzzle = TurnResolver.Resolve(board, cells, rng, rule);
            }
            else
            {
                Ban(board, rng, report);
                report.Puzzle = TurnResolver.ResolveChains(board, rng, rule);
            }
            return report;
        }

        private List<Cell> PickSlashes(Board board, GameRandom rng, float thickness, List<SlashLine> slashes)
        {
            var hit = new HashSet<Cell>();
            var order = new List<Cell>();
            int target = Math.Min(Math.Max(1, _params.SlashCells), board.Width * board.Height);
            var uncut = new List<Cell>();
            while (hit.Count < target)
            {
                uncut.Clear();
                for (int r = 0; r < board.Height; r++)
                    for (int c = 0; c < board.Width; c++)
                        if (!hit.Contains(new Cell(c, r))) uncut.Add(new Cell(c, r));
                var anchor = uncut[rng.Next(uncut.Count)];
                var center = new Vec2(anchor.Col + 0.25f + 0.5f * U(rng), anchor.Row + 0.25f + 0.5f * U(rng));
                double angle = Math.PI * U(rng);
                float half = (_params.SlashLengthMin + (_params.SlashLengthMax - _params.SlashLengthMin) * U(rng)) / 2f;
                var dir = new Vec2((float)Math.Cos(angle), (float)Math.Sin(angle));
                var a = Clamp(LineHitTest.ClipEndToBoard(center, center - dir * half, board.Width, board.Height), board);
                var b = Clamp(LineHitTest.ClipEndToBoard(center, center + dir * half, board.Width, board.Height), board);
                slashes.Add(new SlashLine(a, b));
                foreach (var end in new[] { a, b })
                    foreach (var c in LineHitTest.GetHitCells(center, end, board.Width, board.Height, thickness, 0f))
                        if (hit.Add(c)) order.Add(c);
                if (hit.Add(anchor)) order.Add(anchor);
            }
            return order;
        }

        private static Vec2 Clamp(Vec2 p, Board board) =>
            new Vec2(Math.Max(0f, Math.Min(board.Width, p.X)), Math.Max(0f, Math.Min(board.Height, p.Y)));

        private static float U(GameRandom rng) => (rng.Next(1 << 16) + 0.5f) / (1 << 16);

        private void Ban(Board board, GameRandom rng, SpecialReport report)
        {
            int color = IsBanActive ? BannedColor : MostCommonColor(board);
            BannedColor = color;
            BanTurnsLeft = Math.Max(1, _params.BanTurns);
            board.BannedColor = color;
            report.BannedColor = color;
            report.BanTurns = BanTurnsLeft;
            report.BoardBeforeRecolor = board.Snapshot();

            var candidates = new List<int>(board.ColorCount);
            for (int r = 0; r < board.Height; r++)
            {
                for (int c = 0; c < board.Width; c++)
                {
                    if (board[c, r] != color) continue;
                    board[c, r] = Board.Empty;
                    candidates.Clear();
                    if (!_params.RecolorMakesChains)
                        for (int k = 0; k < board.ColorCount; k++)
                            if (k != color && !BoardFiller.WouldMatch(board, c, r, k)) candidates.Add(k);
                    board[c, r] = candidates.Count > 0
                        ? candidates[rng.Next(candidates.Count)]
                        : board.RefillColor(rng.Next(board.RefillColorCount));
                    report.Recolored.Add(new Cell(c, r));
                }
            }
            report.BoardAfterRecolor = board.Snapshot();
        }

        private static int MostCommonColor(Board board)
        {
            var count = new int[board.ColorCount];
            for (int r = 0; r < board.Height; r++)
                for (int c = 0; c < board.Width; c++)
                    if (board[c, r] >= 0 && board[c, r] < board.ColorCount) count[board[c, r]]++;
            int best = 0;
            for (int k = 1; k < count.Length; k++)
                if (count[k] > count[best]) best = k;
            return best;
        }
    }
}
