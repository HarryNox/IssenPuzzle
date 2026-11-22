using System;

namespace LineBattle.Core
{
    /// <summary>状態を複製できる小さな乱数（xorshift32）。同じ種なら同じ盤面になる。</summary>
    public sealed class GameRandom
    {
        private uint _state;

        public GameRandom(int seed)
        {
            _state = (uint)seed;
            if (_state == 0) _state = 0x9E3779B9u;
        }

        private GameRandom(uint state, bool _)
        {
            _state = state;
        }

        public GameRandom Clone() => new GameRandom(_state, true);

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>0 以上 maxExclusive 未満。</summary>
        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            return (int)(NextUInt() % (uint)maxExclusive);
        }
    }
}
