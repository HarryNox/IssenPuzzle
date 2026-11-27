using System;

namespace LineBattle.Core
{
    /// <summary>
    /// 1回のプレイの記録（リザルトに出す数字）。ルールには関わらず、ターンの結果を数えるだけ。
    /// </summary>
    public sealed class PlayStats
    {
        /// <summary>引いた線の本数。</summary>
        public int Turns { get; private set; }

        /// <summary>消したブロックの数（線で消した数＋連鎖で消した数の合計）。</summary>
        public int TotalCleared { get; private set; }

        /// <summary>1本の線で起きた連鎖数の最大。</summary>
        public int MaxChain { get; private set; }

        public void Add(TurnReport report)
        {
            if (report == null) return;
            Turns++;
            TotalCleared += report.TotalCleared;
            MaxChain = Math.Max(MaxChain, report.ChainCount);
        }

        public void AddSpecial(TurnReport report)
        {
            if (report == null) return;
            TotalCleared += report.TotalCleared;
            MaxChain = Math.Max(MaxChain, report.ChainCount);
        }
    }
}
