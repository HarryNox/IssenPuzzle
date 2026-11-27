using System.Collections.Generic;
using System.Linq;
using LineBattle.Core;
using NUnit.Framework;

namespace LineBattle.Tests
{
    public class BoardTests
    {
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void Initial_board_is_full_and_has_no_three_in_a_row(int colorCount)
        {
            var usedColors = new HashSet<int>();
            for (int seed = 1; seed <= 300; seed++)
            {
                var board = BoardFiller.CreateInitial(7, 7, colorCount, new GameRandom(seed));
                Assert.That(board.IsFull, Is.True);
                Assert.That(MatchFinder.FindGroups(board), Is.Empty, $"seed {seed}\n{board}");
                for (int r = 0; r < 7; r++)
                    for (int c = 0; c < 7; c++)
                    {
                        Assert.That(board[c, r], Is.InRange(0, colorCount - 1));
                        usedColors.Add(board[c, r]);
                    }
            }
            Assert.That(usedColors.Count, Is.EqualTo(colorCount), "全色が使われる");
        }

        [Test]
        public void Same_seed_gives_same_board()
        {
            var a = BoardFiller.CreateInitial(7, 7, 6, new GameRandom(42));
            var b = BoardFiller.CreateInitial(7, 7, 6, new GameRandom(42));
            Assert.That(a.ToString(), Is.EqualTo(b.ToString()));
        }

        [Test]
        public void Gravity_drops_blocks_and_refill_makes_board_full()
        {
            var board = Board.FromRows(4,
                "0123",
                "1..0",
                "2.31",
                "3.02");
            var moves = Gravity.Apply(board);
            Assert.That(board.ToString(), Is.EqualTo(
                "0..3\n" +
                "1.20\n" +
                "2.31\n" +
                "3102"));
            Assert.That(moves, Has.Count.EqualTo(2));
            Assert.That(moves.Any(m => m.Col == 2 && m.FromRow == 3 && m.ToRow == 2), Is.True);
            Assert.That(moves.Any(m => m.Col == 1 && m.FromRow == 3 && m.ToRow == 0), Is.True);

            var spawns = BoardFiller.Refill(board, new GameRandom(7));
            Assert.That(board.IsFull, Is.True);
            Assert.That(spawns, Has.Count.EqualTo(4));
            Assert.That(spawns.All(s => s.FromRow >= board.Height), Is.True, "補充は盤面の上から降ってくる");
            Assert.That(spawns.All(s => board[s.Col, s.ToRow] == s.Color), Is.True);
        }

        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void Refill_picks_every_color_evenly_without_avoiding_matches(int colorCount)
        {
            var counts = new int[colorCount];
            int total = 0, refillsWithMatch = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                var rng = new GameRandom(seed);
                var board = BoardFiller.CreateInitial(7, 7, colorCount, rng);
                // ランダムに縦長の穴をあける
                for (int k = 0; k < 10; k++) board[rng.Next(7), rng.Next(7)] = Board.Empty;
                Gravity.Apply(board);
                var spawns = BoardFiller.Refill(board, rng);
                Assert.That(board.IsFull, Is.True);

                foreach (var s in spawns) counts[s.Color]++;
                total += spawns.Count;
                var spawned = new HashSet<Cell>(spawns.Select(s => new Cell(s.Col, s.ToRow)));
                if (MatchFinder.FindGroups(board).Any(g => g.Any(spawned.Contains))) refillsWithMatch++;
            }
            for (int color = 0; color < colorCount; color++)
                Assert.That((double)counts[color] / total, Is.EqualTo(1.0 / colorCount).Within(0.03), $"色 {color}");
            Assert.That(refillsWithMatch, Is.GreaterThan(0), "補充したブロックで3つ並ぶことがある");
        }

        [Test]
        public void Finds_horizontal_and_vertical_runs_of_three_or_more()
        {
            var board = Board.FromRows(6,
                ".....",
                "3....",
                "3....",
                "3.1..",
                "3.1..",
                "000.1");
            var groups = MatchFinder.FindGroups(board);
            Assert.That(groups, Has.Count.EqualTo(2));
            Assert.That(groups.Select(g => g.Count).OrderBy(x => x), Is.EqualTo(new[] { 3, 4 }));
        }

        [Test]
        public void Two_in_a_row_does_not_match()
        {
            var board = Board.FromRows(4,
                "0011",
                "1100",
                "0011");
            Assert.That(MatchFinder.FindGroups(board), Is.Empty);
        }

        [Test]
        public void L_shape_is_cleared_as_one_group()
        {
            var board = Board.FromRows(4,
                "1....",
                "1....",
                "111..");
            var groups = MatchFinder.FindGroups(board);
            Assert.That(groups, Has.Count.EqualTo(1));
            Assert.That(groups[0], Has.Count.EqualTo(5));
        }

        [Test]
        public void T_shape_is_cleared_as_one_group()
        {
            var board = Board.FromRows(4,
                "222",
                ".2.",
                ".2.");
            var groups = MatchFinder.FindGroups(board);
            Assert.That(groups, Has.Count.EqualTo(1));
            Assert.That(groups[0], Has.Count.EqualTo(5));
        }

        [Test]
        public void Same_color_cell_next_to_a_run_but_not_in_a_run_stays()
        {
            // 横3つの上に1つだけ同色がくっついていても、それ自体は3つ並んでいないので消えない。
            var board = Board.FromRows(4,
                ".0.",
                "000");
            var groups = MatchFinder.FindGroups(board);
            Assert.That(groups, Has.Count.EqualTo(1));
            Assert.That(groups[0], Has.Count.EqualTo(3));
        }
    }
}
