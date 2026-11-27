using System;
using System.Collections.Generic;

namespace LineBattle.Core
{
    public sealed class ScoreAttackParams
    {
        /// <summary>引ける線の本数（ターン数）。</summary>
        public int TurnLimit = 20;
        public int BoardWidth = Board.DefaultSize;
        public int BoardHeight = Board.DefaultSize;
        public int ColorCount = 5;
        public float LineThickness = 1f / 3f;
        public float TapThreshold = 0.1f;
        /// <summary>スコアはバトルのダメージと同じ式（（線で消した数＋連鎖で消した数）× 連鎖倍率）。</summary>
        public DamageRule ScoreRule = new DamageRule();
        public SpecialParams Special = new SpecialParams();
    }

    /// <summary>1ターン分の結果（線 → 消去・落下・連鎖 → スコア加算）。</summary>
    public sealed class ScoreTurnOutcome
    {
        public TurnReport Puzzle;
        public int Gained;
        public int ScoreAfter;
        public int TurnsLeftAfter;
        public bool Finished;
        public bool SpecialReady;
    }

    public sealed class ScoreSpecialOutcome
    {
        public SpecialReport Special;
        public int Gained;
        public int ScoreAfter;
    }

    /// <summary>
    /// ハイスコアを狙うモードの1回分のロジック。敵は出さず、決められた本数の線でスコアを稼ぐ。
    /// 盤面の処理（線の判定・落下・補充・連鎖）はバトルと同じ TurnResolver を使う。
    /// </summary>
    public sealed class ScoreAttackSession
    {
        public ScoreAttackParams Params { get; }
        public Board Board { get; }
        public GameRandom Random { get; }
        public SpecialState Special { get; }
        public int Score { get; private set; }
        public int TurnsPlayed { get; private set; }
        public int TurnsLeft => Math.Max(0, Params.TurnLimit - TurnsPlayed);
        public bool IsFinished => TurnsLeft == 0;

        public ScoreAttackSession(ScoreAttackParams p, int seed)
        {
            Params = p;
            Random = new GameRandom(seed);
            Board = BoardFiller.CreateInitial(p.BoardWidth, p.BoardHeight, p.ColorCount, Random);
            Special = new SpecialState(p.Special);
        }

        public List<Cell> PreviewCells(Vec2 start, Vec2 end) =>
            LineHitTest.GetHitCells(start, end, Board.Width, Board.Height, Params.LineThickness, Params.TapThreshold);

        public bool CanStartLineAt(Vec2 p) => LineHitTest.IsInsideBoard(p, Board.Width, Board.Height);

        /// <summary>線を1本引いてターンを進める。終わっている・始点が盤面外なら何もせず null。</summary>
        public ScoreTurnOutcome PlayLine(Vec2 start, Vec2 end)
        {
            if (IsFinished) return null;
            var cells = PreviewCells(start, end);
            if (cells.Count == 0) return null;

            var report = TurnResolver.Resolve(Board, cells, Random, Params.ScoreRule);
            Special.AfterTurn(Board, report);
            TurnsPlayed++;
            Score += report.Damage;
            return new ScoreTurnOutcome
            {
                Puzzle = report,
                Gained = report.Damage,
                ScoreAfter = Score,
                TurnsLeftAfter = TurnsLeft,
                Finished = IsFinished,
                SpecialReady = !IsFinished && Special.IsReady,
            };
        }

        public ScoreSpecialOutcome PlaySpecial()
        {
            if (IsFinished || !Special.IsReady) return null;
            var special = Special.Activate(Board, Random, Params.ScoreRule, Params.LineThickness);
            Score += special.Gained;
            return new ScoreSpecialOutcome { Special = special, Gained = special.Gained, ScoreAfter = Score };
        }
    }

    /// <summary>ハイスコアの更新判定。</summary>
    public static class HighScoreRule
    {
        /// <summary>
        /// 記録が無い（初回）ならどのスコアでも更新。記録があるときは上回った時だけ更新（同点は更新しない）。
        /// </summary>
        public static bool IsNewRecord(int? previous, int score) => !previous.HasValue || score > previous.Value;
    }
}
