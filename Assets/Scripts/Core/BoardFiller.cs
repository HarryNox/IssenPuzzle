using System.Collections.Generic;

namespace LineBattle.Core
{
    /// <summary>上から補充されたブロック。FromRow は盤面より上（Height 以上）の仮想位置。</summary>
    public readonly struct BlockSpawn
    {
        public readonly int Col;
        public readonly int FromRow;
        public readonly int ToRow;
        public readonly int Color;

        public BlockSpawn(int col, int fromRow, int toRow, int color)
        {
            Col = col;
            FromRow = fromRow;
            ToRow = toRow;
            Color = color;
        }
    }

    /// <summary>
    /// 初期盤面の生成と補充。どちらも「置いた瞬間に縦横3つ並ぶ色」は選ばない。
    /// </summary>
    public static class BoardFiller
    {
        private const int RefillRetries = 32;

        public static Board CreateInitial(int width, int height, int colorCount, GameRandom rng)
        {
            var board = new Board(width, height, colorCount);
            // 左下から順に置く。この順だと制約は「左2つ」「下2つ」だけなので、2色以上あれば必ず置ける。
            for (int r = 0; r < height; r++)
                for (int c = 0; c < width; c++)
                    board[c, r] = PickColor(board, c, r, rng, out _);
            return board;
        }

        /// <summary>
        /// 空きマスを埋める（落下後に呼ぶ前提なので、空きは各列の上側にまとまっている）。
        /// 3つ並びを作らない色の組み合わせが見つからない場合だけ、並びを許して埋める（その並びは連鎖として消える）。
        /// </summary>
        public static List<BlockSpawn> Refill(Board board, GameRandom rng)
        {
            var empties = new List<Cell>();
            for (int c = 0; c < board.Width; c++)
                for (int r = 0; r < board.Height; r++)
                    if (board[c, r] == Board.Empty) empties.Add(new Cell(c, r));

            for (int attempt = 0; attempt <= RefillRetries; attempt++)
            {
                bool allowMatch = attempt == RefillRetries;
                bool ok = true;
                foreach (var cell in empties)
                {
                    int color = PickColor(board, cell.Col, cell.Row, rng, out bool safe);
                    if (!safe && !allowMatch)
                    {
                        ok = false;
                        break;
                    }
                    board[cell] = color;
                }
                if (ok) break;
                foreach (var cell in empties) board[cell] = Board.Empty;
            }

            var spawns = new List<BlockSpawn>(empties.Count);
            for (int c = 0; c < board.Width; c++)
            {
                int k = 0;
                foreach (var cell in empties)
                {
                    if (cell.Col != c) continue;
                    // 一番下の空きから順に、盤面のすぐ上から降ってくる位置を割り当てる。
                    spawns.Add(new BlockSpawn(c, board.Height + k, cell.Row, board[cell]));
                    k++;
                }
            }
            return spawns;
        }

        /// <summary>(col,row) に色を置いたとき、縦か横に同色が3つ以上つながるか。空きマスは無視する。</summary>
        public static bool WouldMatch(Board board, int col, int row, int color)
        {
            int horizontal = 1 + CountRun(board, col, row, -1, 0, color) + CountRun(board, col, row, 1, 0, color);
            if (horizontal >= 3) return true;
            int vertical = 1 + CountRun(board, col, row, 0, -1, color) + CountRun(board, col, row, 0, 1, color);
            return vertical >= 3;
        }

        private static int CountRun(Board board, int col, int row, int dc, int dr, int color)
        {
            int n = 0;
            int c = col + dc, r = row + dr;
            while (board.InBounds(c, r) && board[c, r] == color)
            {
                n++;
                c += dc;
                r += dr;
            }
            return n;
        }

        private static int PickColor(Board board, int col, int row, GameRandom rng, out bool safe)
        {
            var candidates = new List<int>(board.ColorCount);
            for (int color = 0; color < board.ColorCount; color++)
                if (!WouldMatch(board, col, row, color)) candidates.Add(color);

            safe = candidates.Count > 0;
            return safe ? candidates[rng.Next(candidates.Count)] : rng.Next(board.ColorCount);
        }
    }
}
