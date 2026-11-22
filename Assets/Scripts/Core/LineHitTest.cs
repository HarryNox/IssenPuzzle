using System;
using System.Collections.Generic;

namespace LineBattle.Core
{
    /// <summary>盤面座標の点（1マス = 1.0）。</summary>
    public readonly struct Vec2
    {
        public readonly float X;
        public readonly float Y;

        public Vec2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
        public static Vec2 operator *(Vec2 a, float s) => new Vec2(a.X * s, a.Y * s);
        public float Length => (float)Math.Sqrt(X * X + Y * Y);
        public override string ToString() => $"({X:0.###},{Y:0.###})";
    }

    /// <summary>
    /// 線（始点→終点の直線、太さ thickness マス分の帯）が重なるマスを求める。
    /// - 始点が盤面外なら何も消さない。
    /// - 終点が盤面外なら、盤面の端で線を切る。
    /// - 始点と終点がほぼ同じ（押してすぐ離した）なら、始点の1マスだけ。
    /// - 帯は線分の両側に thickness/2 ずつ広がる長方形（端は平ら）。マスと面積をもって重なれば消える。
    /// </summary>
    public static class LineHitTest
    {
        /// <summary>この幅以下の重なりは「触れているだけ」とみなして消さない。</summary>
        public const float OverlapEpsilon = 1e-4f;

        public static bool IsInsideBoard(Vec2 p, int width, int height) =>
            p.X >= 0f && p.X < width && p.Y >= 0f && p.Y < height;

        /// <summary>盤面内の start から end へ向かう線を盤面の端で切った終点。</summary>
        public static Vec2 ClipEndToBoard(Vec2 start, Vec2 end, int width, int height)
        {
            var d = end - start;
            float t = 1f;
            ClipAxis(start.X, d.X, width, ref t);
            ClipAxis(start.Y, d.Y, height, ref t);
            return start + d * t;
        }

        private static void ClipAxis(float p, float d, float max, ref float t)
        {
            if (d > 0f)
            {
                float tt = (max - p) / d;
                if (tt < t) t = tt;
            }
            else if (d < 0f)
            {
                float tt = (0f - p) / d;
                if (tt < t) t = tt;
            }
        }

        public static List<Cell> GetHitCells(Vec2 start, Vec2 end, int width, int height, float thickness, float tapThreshold)
        {
            var result = new List<Cell>();
            if (!IsInsideBoard(start, width, height)) return result;

            var startCell = new Cell((int)Math.Floor(start.X), (int)Math.Floor(start.Y));
            var clippedEnd = ClipEndToBoard(start, end, width, height);
            var d = clippedEnd - start;
            float length = d.Length;
            if (length <= tapThreshold)
            {
                result.Add(startCell);
                return result;
            }

            var u = d * (1f / length);
            var v = new Vec2(-u.Y, u.X);
            float hu = length * 0.5f;
            float hv = thickness * 0.5f;
            var m = start + d * 0.5f;

            for (int r = 0; r < height; r++)
            {
                for (int c = 0; c < width; c++)
                {
                    if (BandOverlapsCell(m, u, v, hu, hv, c, r)) result.Add(new Cell(c, r));
                }
            }

            // 始点のマスは必ず含める（帯の中心が通っているため通常は既に含まれる）。
            if (!result.Contains(startCell)) result.Add(startCell);
            return result;
        }

        /// <summary>分離軸判定：向きのある長方形（中心 m、軸 u/v、半径 hu/hv）と単位マスが面積をもって重なるか。</summary>
        private static bool BandOverlapsCell(Vec2 m, Vec2 u, Vec2 v, float hu, float hv, int col, int row)
        {
            var q = new Vec2(col + 0.5f, row + 0.5f);
            var diff = q - m;
            const float h = 0.5f;

            float rx = hu * Math.Abs(u.X) + hv * Math.Abs(v.X);
            if (Math.Abs(diff.X) >= h + rx - OverlapEpsilon) return false;

            float ry = hu * Math.Abs(u.Y) + hv * Math.Abs(v.Y);
            if (Math.Abs(diff.Y) >= h + ry - OverlapEpsilon) return false;

            float du = diff.X * u.X + diff.Y * u.Y;
            if (Math.Abs(du) >= hu + h * (Math.Abs(u.X) + Math.Abs(u.Y)) - OverlapEpsilon) return false;

            float dv = diff.X * v.X + diff.Y * v.Y;
            if (Math.Abs(dv) >= hv + h * (Math.Abs(v.X) + Math.Abs(v.Y)) - OverlapEpsilon) return false;

            return true;
        }
    }
}
