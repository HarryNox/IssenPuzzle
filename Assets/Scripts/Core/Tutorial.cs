using System;

namespace LineBattle.Core
{
    /// <summary>チュートリアルの1ステップで、先へ進むために何をすればよいか。</summary>
    public enum TutorialAction
    {
        /// <summary>「次へ」を押すと進む（盤面は触れない）。</summary>
        Next,
        /// <summary>練習用の決まった盤面に、線を1本引くと進む（どんな線でもよい）。</summary>
        DrawLine,
        /// <summary>連鎖が起きる決まった盤面で、示したマスを押してすぐ離すと進む（ほかの線は受け付けない）。</summary>
        TapForChain,
    }

    /// <summary>チュートリアルで使う決まった盤面。色は 0〜2 だけなので、どの難易度（3色以上）でも使える。</summary>
    public static class TutorialBoards
    {
        /// <summary>TapForChain で押してもらうマス。</summary>
        public static readonly Cell ChainTarget = new Cell(0, 2);

        /// <summary>DrawLine 用。同色が3つ並ばない練習盤面（上の行から）。</summary>
        public static Board Practice(int colorCount) => Board.FromRows(colorCount,
            "0120120",
            "1201201",
            "2012012",
            "0120120",
            "1201201",
            "2012012",
            "0120120");

        /// <summary>
        /// TapForChain 用。列0は下から 0,0,1,0,2,2,1。(0,2) の 1 を消すと 0 が縦に3つそろい（1連鎖目）、
        /// それが消えると 2 が行0に落ちて (0,0)(1,0)(2,0) の 2 が横にそろう（2連鎖目）。
        /// 押すマス (0,2) は青（1）にしてあり、黄色の予告枠を重ねても見分けられる。
        /// </summary>
        public static Board Chain(int colorCount)
        {
            var b = new Board(Board.DefaultSize, Board.DefaultSize, Math.Max(3, colorCount));
            int[] col0 = { 0, 0, 1, 0, 2, 2, 1 };
            for (int r = 0; r < b.Height; r++) b[0, r] = col0[r];
            for (int c = 1; c < b.Width; c++)
                for (int r = 0; r < b.Height; r++)
                    b[c, r] = (c + r) % 2 == 0 ? 0 : 1;
            b[1, 0] = 2;
            b[2, 0] = 2;
            return b;
        }

        /// <summary>盤面の中身を dst に書き写す（大きさは同じ前提）。</summary>
        public static void CopyInto(Board src, Board dst)
        {
            for (int r = 0; r < dst.Height; r++)
                for (int c = 0; c < dst.Width; c++)
                    dst[c, r] = src[c, r];
        }
    }

    /// <summary>チュートリアルの進み具合（何ステップ目か・終わったか）。</summary>
    public sealed class TutorialProgress
    {
        public int StepCount { get; }
        public int Index { get; private set; }
        public bool IsDone { get; private set; }
        public bool WasSkipped { get; private set; }

        public TutorialProgress(int stepCount)
        {
            StepCount = Math.Max(0, stepCount);
            IsDone = StepCount == 0;
        }

        public bool IsLastStep => !IsDone && Index == StepCount - 1;

        /// <summary>次のステップへ。最後のステップなら終わる。</summary>
        public void Advance()
        {
            if (IsDone) return;
            if (Index + 1 >= StepCount) IsDone = true;
            else Index++;
        }

        public void Skip()
        {
            if (IsDone) return;
            WasSkipped = true;
            IsDone = true;
        }
    }
}
