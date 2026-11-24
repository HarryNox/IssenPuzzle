using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;

namespace LineBattle.Tests
{
    public class PlayStatsTests
    {
        [Test]
        public void Stats_sum_cleared_blocks_and_keep_max_chain_without_touching_rules()
        {
            var session = new ScoreAttackSession(new ScoreAttackParams { TurnLimit = 5, ColorCount = 4 }, 7);
            TutorialBoards.CopyInto(TutorialBoards.Chain(4), session.Board);
            var stats = new PlayStats();
            int cleared = 0, maxChain = 0, score = 0;

            var first = session.PlayLine(new Vec2(0.5f, 2.5f), new Vec2(0.5f, 2.5f));
            stats.Add(first.Puzzle);
            cleared += first.Puzzle.TotalCleared;
            maxChain = Mathf.Max(maxChain, first.Puzzle.ChainCount);
            score += first.Gained;
            Assert.That(first.Puzzle.ChainCount, Is.GreaterThanOrEqualTo(2), "チュートリアルの連鎖盤面");

            var second = session.PlayLine(new Vec2(0f, 5.5f), new Vec2(7f, 5.5f));
            stats.Add(second.Puzzle);
            cleared += second.Puzzle.TotalCleared;
            maxChain = Mathf.Max(maxChain, second.Puzzle.ChainCount);
            score += second.Gained;

            Assert.That(stats.Turns, Is.EqualTo(2));
            Assert.That(stats.TotalCleared, Is.EqualTo(cleared));
            Assert.That(stats.MaxChain, Is.EqualTo(maxChain));
            Assert.That(session.Score, Is.EqualTo(score), "記録はスコアに影響しない");

            stats.Add(null);
            Assert.That(stats.Turns, Is.EqualTo(2), "null は数えない");
        }
    }
}
