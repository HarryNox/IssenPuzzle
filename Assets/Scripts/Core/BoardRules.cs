using System.Collections.Generic;

namespace LineBattle.Core
{
    /// <summary>落下で動いたブロック。</summary>
    public readonly struct BlockMove
    {
        public readonly int Col;
        public readonly int FromRow;
        public readonly int ToRow;

        public BlockMove(int col, int fromRow, int toRow)
        {
            Col = col;
            FromRow = fromRow;
            ToRow = toRow;
        }
    }

    public static class MatchFinder
    {
        /// <summary>
        /// 縦か横に同色3つ以上並んだマスを探し、つながった同色ごとにまとめて返す（L字・T字は1グループ）。
        /// </summary>
        public static List<List<Cell>> FindGroups(Board board)
        {
            int w = board.Width, h = board.Height;
            var matched = new bool[w, h];

            for (int r = 0; r < h; r++)
                MarkRuns(board, matched, w, i => new Cell(i, r));
            for (int c = 0; c < w; c++)
                MarkRuns(board, matched, h, i => new Cell(c, i));

            var groups = new List<List<Cell>>();
            var visited = new bool[w, h];
            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    if (!matched[c, r] || visited[c, r]) continue;
                    int color = board[c, r];
                    var group = new List<Cell>();
                    var stack = new Stack<Cell>();
                    stack.Push(new Cell(c, r));
                    visited[c, r] = true;
                    while (stack.Count > 0)
                    {
                        var cell = stack.Pop();
                        group.Add(cell);
                        foreach (var n in Neighbors(cell))
                        {
                            if (!board.InBounds(n.Col, n.Row)) continue;
                            if (visited[n.Col, n.Row] || !matched[n.Col, n.Row] || board[n] != color) continue;
                            visited[n.Col, n.Row] = true;
                            stack.Push(n);
                        }
                    }
                    groups.Add(group);
                }
            }
            return groups;
        }

        private static void MarkRuns(Board board, bool[,] matched, int length, System.Func<int, Cell> at)
        {
            int runStart = 0;
            for (int i = 1; i <= length; i++)
            {
                bool continues = i < length && board[at(i)] != Board.Empty && board[at(i)] == board[at(runStart)];
                if (continues) continue;
                if (board[at(runStart)] != Board.Empty && i - runStart >= 3)
                {
                    for (int k = runStart; k < i; k++)
                    {
                        var cell = at(k);
                        matched[cell.Col, cell.Row] = true;
                    }
                }
                runStart = i;
            }
        }

        private static IEnumerable<Cell> Neighbors(Cell c)
        {
            yield return new Cell(c.Col - 1, c.Row);
            yield return new Cell(c.Col + 1, c.Row);
            yield return new Cell(c.Col, c.Row - 1);
            yield return new Cell(c.Col, c.Row + 1);
        }
    }

    public static class Gravity
    {
        /// <summary>各列の空きを詰めて、ブロックを下に落とす。</summary>
        public static List<BlockMove> Apply(Board board)
        {
            var moves = new List<BlockMove>();
            for (int c = 0; c < board.Width; c++)
            {
                int write = 0;
                for (int r = 0; r < board.Height; r++)
                {
                    int v = board[c, r];
                    if (v == Board.Empty) continue;
                    if (r != write)
                    {
                        board[c, write] = v;
                        board[c, r] = Board.Empty;
                        moves.Add(new BlockMove(c, r, write));
                    }
                    write++;
                }
            }
            return moves;
        }
    }
}
