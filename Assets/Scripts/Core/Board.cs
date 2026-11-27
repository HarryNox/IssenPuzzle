using System;
using System.Collections.Generic;

namespace LineBattle.Core
{
    /// <summary>ブロックの色。属性の意味は無く、難易度で使う色数だけが変わる。</summary>
    public enum BlockColor
    {
        Red = 0,
        Blue = 1,
        Yellow = 2,
        Green = 3,
        Purple = 4,
        Cyan = 5,
    }

    /// <summary>盤面上のマス。Row 0 が一番下。</summary>
    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int Col;
        public readonly int Row;

        public Cell(int col, int row)
        {
            Col = col;
            Row = row;
        }

        public bool Equals(Cell other) => Col == other.Col && Row == other.Row;
        public override bool Equals(object obj) => obj is Cell other && Equals(other);
        public override int GetHashCode() => (Col * 397) ^ Row;
        public override string ToString() => $"({Col},{Row})";
    }

    /// <summary>
    /// 盤面。値は色番号（0..ColorCount-1）、空きは <see cref="Empty"/>。
    /// 座標は左下原点、マス (c, r) は盤面座標で [c, c+1] x [r, r+1] を占める。
    /// </summary>
    public sealed class Board
    {
        public const int Empty = -1;
        public const int DefaultSize = 7;
        public const int MaxColors = 6;

        private readonly int[] _cells;

        public int Width { get; }
        public int Height { get; }
        public int ColorCount { get; }

        public int BannedColor { get; set; } = Empty;

        public int RefillColorCount => IsBanned(BannedColor) ? ColorCount - 1 : ColorCount;

        public int RefillColor(int i) => IsBanned(BannedColor) && i >= BannedColor ? i + 1 : i;

        private bool IsBanned(int color) => color >= 0 && color < ColorCount && ColorCount > 1;

        public Board(int width, int height, int colorCount)
        {
            if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (colorCount < 1 || colorCount > MaxColors) throw new ArgumentOutOfRangeException(nameof(colorCount));
            Width = width;
            Height = height;
            ColorCount = colorCount;
            _cells = new int[width * height];
            for (int i = 0; i < _cells.Length; i++) _cells[i] = Empty;
        }

        public int this[int col, int row]
        {
            get => _cells[row * Width + col];
            set => _cells[row * Width + col] = value;
        }

        public int this[Cell cell]
        {
            get => this[cell.Col, cell.Row];
            set => this[cell.Col, cell.Row] = value;
        }

        public bool InBounds(int col, int row) => col >= 0 && col < Width && row >= 0 && row < Height;

        public bool IsFull
        {
            get
            {
                foreach (var v in _cells)
                    if (v == Empty) return false;
                return true;
            }
        }

        public Board Clone()
        {
            var b = new Board(Width, Height, ColorCount) { BannedColor = BannedColor };
            Array.Copy(_cells, b._cells, _cells.Length);
            return b;
        }

        public int[] Snapshot() => (int[])_cells.Clone();

        /// <summary>上の行から書いた文字列で盤面を作る（テスト・デバッグ用）。'.' は空き、数字は色番号。</summary>
        public static Board FromRows(int colorCount, params string[] rowsTopToBottom)
        {
            int h = rowsTopToBottom.Length;
            int w = rowsTopToBottom[0].Length;
            var b = new Board(w, h, colorCount);
            for (int i = 0; i < h; i++)
            {
                var line = rowsTopToBottom[i];
                if (line.Length != w) throw new ArgumentException("rows must have equal length");
                int row = h - 1 - i;
                for (int c = 0; c < w; c++)
                    b[c, row] = line[c] == '.' ? Empty : line[c] - '0';
            }
            return b;
        }

        public override string ToString()
        {
            var lines = new List<string>();
            for (int r = Height - 1; r >= 0; r--)
            {
                var chars = new char[Width];
                for (int c = 0; c < Width; c++)
                    chars[c] = this[c, r] == Empty ? '.' : (char)('0' + this[c, r]);
                lines.Add(new string(chars));
            }
            return string.Join("\n", lines);
        }
    }
}
