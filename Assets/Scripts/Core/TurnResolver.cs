using System;
using System.Collections.Generic;

namespace LineBattle.Core
{
    /// <summary>連鎖倍率とダメージ計算。</summary>
    public sealed class DamageRule
    {
        /// <summary>1連鎖のときの倍率。</summary>
        public float BaseMultiplier { get; }

        /// <summary>連鎖が1つ増えるごとに足す倍率。</summary>
        public float StepPerChain { get; }

        public DamageRule(float baseMultiplier = 1.0f, float stepPerChain = 0.5f)
        {
            BaseMultiplier = baseMultiplier;
            StepPerChain = stepPerChain;
        }

        /// <summary>
        /// 連鎖倍率。chainCount は「落下後に同色3つ以上がそろって消えた回数」。
        /// 0（線で消しただけ）と 1 はどちらも ×BaseMultiplier、以降 1 つごとに +StepPerChain。
        /// </summary>
        public float Multiplier(int chainCount)
        {
            int n = Math.Max(1, chainCount);
            return BaseMultiplier + StepPerChain * (n - 1);
        }

        /// <summary>（線で消した数＋連鎖で消した数）× 連鎖倍率。端数は切り捨て。</summary>
        public int Damage(int lineCleared, int chainCleared, int chainCount)
        {
            double raw = (lineCleared + chainCleared) * (double)Multiplier(chainCount);
            return (int)Math.Floor(raw + 1e-6);
        }
    }

    /// <summary>消去→落下→補充を1回分。</summary>
    public sealed class ResolveStep
    {
        /// <summary>0 = 線による消去、1 以上 = 連鎖の何回目か。</summary>
        public int ChainIndex;
        public List<Cell> Cleared = new List<Cell>();
        public List<List<Cell>> Groups = new List<List<Cell>>();
        /// <summary>消去前の盤面（row*Width+col の並び）。</summary>
        public int[] BoardBefore;
        public List<BlockMove> Moves = new List<BlockMove>();
        public List<BlockSpawn> Spawns = new List<BlockSpawn>();
        /// <summary>落下・補充後の盤面。</summary>
        public int[] BoardAfter;
    }

    public sealed class TurnReport
    {
        public List<Cell> LineCells = new List<Cell>();
        public List<ResolveStep> Steps = new List<ResolveStep>();
        public int LineCleared;
        public int ChainCleared;
        public int ChainCount;
        public float Multiplier;
        public int Damage;
        public int TotalCleared => LineCleared + ChainCleared;
    }

    public static class TurnResolver
    {
        private const int MaxChains = 1000;

        /// <summary>線で消すマスを消し、落下・補充・連鎖を止まるまで繰り返す。盤面は書き換えられる。</summary>
        public static TurnReport Resolve(Board board, IReadOnlyCollection<Cell> lineCells, GameRandom rng, DamageRule rule)
        {
            var report = new TurnReport();
            report.LineCells.AddRange(lineCells);

            var first = ClearFallRefill(board, lineCells, 0, rng);
            report.LineCleared = first.Cleared.Count;
            report.Steps.Add(first);
            ResolveChainsInto(report, board, rng, rule);
            return report;
        }

        public static TurnReport ResolveChains(Board board, GameRandom rng, DamageRule rule)
        {
            var report = new TurnReport();
            ResolveChainsInto(report, board, rng, rule);
            return report;
        }

        private static void ResolveChainsInto(TurnReport report, Board board, GameRandom rng, DamageRule rule)
        {
            int chain = 0;
            while (chain < MaxChains)
            {
                var groups = MatchFinder.FindGroups(board);
                if (groups.Count == 0) break;
                chain++;
                var cells = new List<Cell>();
                foreach (var g in groups) cells.AddRange(g);
                var step = ClearFallRefill(board, cells, chain, rng);
                step.Groups = groups;
                report.ChainCleared += step.Cleared.Count;
                report.Steps.Add(step);
            }

            report.ChainCount = chain;
            report.Multiplier = rule.Multiplier(chain);
            report.Damage = rule.Damage(report.LineCleared, report.ChainCleared, chain);
        }

        private static ResolveStep ClearFallRefill(Board board, IEnumerable<Cell> cells, int chainIndex, GameRandom rng)
        {
            var step = new ResolveStep { ChainIndex = chainIndex, BoardBefore = board.Snapshot() };
            var seen = new HashSet<Cell>();
            foreach (var cell in cells)
            {
                if (!board.InBounds(cell.Col, cell.Row) || !seen.Add(cell)) continue;
                if (board[cell] == Board.Empty) continue;
                board[cell] = Board.Empty;
                step.Cleared.Add(cell);
            }
            step.Moves = Gravity.Apply(board);
            step.Spawns = BoardFiller.Refill(board, rng);
            step.BoardAfter = board.Snapshot();
            return step;
        }
    }
}
