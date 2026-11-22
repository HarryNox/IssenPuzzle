using System.Collections.Generic;
using System.Linq;
using LineBattle.Core;
using NUnit.Framework;

namespace LineBattle.Tests
{
    public class LineHitTestTests
    {
        private const int N = 7;
        private const float Thickness = 1f / 3f;
        private const float Tap = 0.1f;

        private static List<Cell> Hit(float x0, float y0, float x1, float y1) =>
            LineHitTest.GetHitCells(new Vec2(x0, y0), new Vec2(x1, y1), N, N, Thickness, Tap);

        private static void AssertCells(IEnumerable<Cell> actual, params (int c, int r)[] expected)
        {
            var a = new HashSet<Cell>(actual);
            var e = new HashSet<Cell>(expected.Select(p => new Cell(p.c, p.r)));
            Assert.That(a.SetEquals(e), $"expected {{{string.Join(",", e.OrderBy(x => x.Row).ThenBy(x => x.Col))}}}\n" +
                                        $"actual   {{{string.Join(",", a.OrderBy(x => x.Row).ThenBy(x => x.Col))}}}");
        }

        [Test]
        public void Horizontal_line_through_row_centers_hits_only_that_row()
        {
            var cells = Hit(0.5f, 3.5f, 6.5f, 3.5f);
            AssertCells(cells, (0, 3), (1, 3), (2, 3), (3, 3), (4, 3), (5, 3), (6, 3));
        }

        [Test]
        public void Band_is_one_third_of_a_cell_thick()
        {
            // 中心線 y=3.82 なら帯の上端は 3.987 で上の行に届かない。
            Assert.That(Hit(0.5f, 3.82f, 6.5f, 3.82f).All(c => c.Row == 3), Is.True);
            // 中心線 y=3.84 なら帯の上端は 4.007 で上の行にもかかる。
            var cells = Hit(0.5f, 3.84f, 6.5f, 3.84f);
            Assert.That(cells.Count(c => c.Row == 3), Is.EqualTo(7));
            Assert.That(cells.Count(c => c.Row == 4), Is.EqualTo(7));
        }

        [Test]
        public void Line_along_grid_line_hits_both_rows()
        {
            var cells = Hit(0.5f, 3.0f, 6.5f, 3.0f);
            Assert.That(cells.Count, Is.EqualTo(14));
            Assert.That(cells.All(c => c.Row == 2 || c.Row == 3), Is.True);
        }

        [Test]
        public void Diagonal_through_cell_corners_hits_corner_neighbors_too()
        {
            // 45 度の線はマスの角 (1,1)…(6,6) を通るので、帯が角の両隣のマスにもかかる。
            var cells = Hit(0.5f, 0.5f, 6.5f, 6.5f);
            var expected = new List<(int, int)>();
            for (int i = 0; i < N; i++) expected.Add((i, i));
            for (int k = 1; k < N; k++)
            {
                expected.Add((k - 1, k));
                expected.Add((k, k - 1));
            }
            AssertCells(cells, expected.ToArray());
        }

        [Test]
        public void Free_angle_line_is_not_snapped()
        {
            var cells = Hit(0.5f, 0.5f, 6.5f, 2.5f);
            Assert.That(cells, Has.Member(new Cell(0, 0)));
            Assert.That(cells, Has.Member(new Cell(3, 1)));
            Assert.That(cells, Has.Member(new Cell(6, 2)));
            Assert.That(cells, Has.No.Member(new Cell(3, 3)));
            Assert.That(cells, Has.No.Member(new Cell(6, 6)));
            Assert.That(cells.Any(c => c.Row == 3), Is.False);
        }

        [Test]
        public void Band_grazing_a_cell_corner_removes_that_cell()
        {
            // 中心線 x+y=1.9 はマス(1,1)に入らないが、角(1,1)との距離 0.071 < 1/6 なので帯がかすめる。
            AssertCells(Hit(0.1f, 1.8f, 1.8f, 0.1f), (0, 0), (0, 1), (1, 0), (1, 1));
            // x+y=1.7 だと距離 0.212 > 1/6 で、かすめない。
            AssertCells(Hit(0.1f, 1.6f, 1.6f, 0.1f), (0, 0), (0, 1), (1, 0));
        }

        [Test]
        public void Tap_removes_only_the_start_cell()
        {
            AssertCells(Hit(2.5f, 2.5f, 2.5f, 2.5f), (2, 2));
            // 端ぎりぎりで押して少しだけ動いても、始点の1マスだけ。
            AssertCells(Hit(2.02f, 2.98f, 2.05f, 2.95f), (2, 2));
        }

        [Test]
        public void Release_outside_board_cuts_line_at_board_edge()
        {
            var end = LineHitTest.ClipEndToBoard(new Vec2(3.5f, 3.5f), new Vec2(3.5f, 20f), N, N);
            Assert.That(end.X, Is.EqualTo(3.5f).Within(1e-5));
            Assert.That(end.Y, Is.EqualTo(7f).Within(1e-5));
            AssertCells(Hit(3.5f, 3.5f, 3.5f, 20f), (3, 3), (3, 4), (3, 5), (3, 6));
        }

        [Test]
        public void Release_outside_board_diagonally_is_cut_at_board_corner()
        {
            var end = LineHitTest.ClipEndToBoard(new Vec2(5.5f, 5.5f), new Vec2(9.5f, 9.5f), N, N);
            Assert.That(end.X, Is.EqualTo(7f).Within(1e-5));
            Assert.That(end.Y, Is.EqualTo(7f).Within(1e-5));
            AssertCells(Hit(5.5f, 5.5f, 9.5f, 9.5f), (5, 5), (6, 6), (5, 6), (6, 5));
        }

        [Test]
        public void Release_outside_with_shallow_angle_is_cut_at_side_edge()
        {
            // 右へ長く伸ばした線。右端 x=7 で切れるので y は 3.5 + 0.1*(7-0.5) = 4.15 で止まる。
            var end = LineHitTest.ClipEndToBoard(new Vec2(0.5f, 3.5f), new Vec2(30.5f, 6.5f), N, N);
            Assert.That(end.X, Is.EqualTo(7f).Within(1e-4));
            Assert.That(end.Y, Is.EqualTo(4.15f).Within(1e-4));
            var cells = Hit(0.5f, 3.5f, 30.5f, 6.5f);
            Assert.That(cells.All(c => c.Row == 3 || c.Row == 4), Is.True);
            Assert.That(cells, Has.Member(new Cell(6, 4)));
        }

        [Test]
        public void Press_outside_board_removes_nothing()
        {
            Assert.That(Hit(-0.5f, 3f, 3f, 3f), Is.Empty);
            Assert.That(Hit(3f, 7.2f, 3f, 3f), Is.Empty);
        }
    }
}
