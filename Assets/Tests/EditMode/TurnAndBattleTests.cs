using System;
using System.Collections.Generic;
using System.Linq;
using LineBattle.Core;
using NUnit.Framework;

namespace LineBattle.Tests
{
    internal static class RefillChains
    {
        public static int Count(TurnReport report)
        {
            int n = 0;
            for (int i = 1; i < report.Steps.Count; i++)
            {
                var spawned = new HashSet<Cell>(report.Steps[i - 1].Spawns.Select(s => new Cell(s.Col, s.ToRow)));
                if (report.Steps[i].Groups.Any(g => g.Any(spawned.Contains))) n++;
            }
            return n;
        }
    }

    public class DamageRuleTests
    {
        [TestCase(0, 1.0f)]
        [TestCase(1, 1.0f)]
        [TestCase(2, 1.5f)]
        [TestCase(3, 2.0f)]
        [TestCase(5, 3.0f)]
        public void Chain_multiplier_starts_at_1_and_adds_half_per_chain(int chains, float expected)
        {
            Assert.That(new DamageRule().Multiplier(chains), Is.EqualTo(expected).Within(1e-6));
        }

        [Test]
        public void Damage_is_cleared_count_times_multiplier()
        {
            var rule = new DamageRule();
            Assert.That(rule.Damage(5, 0, 0), Is.EqualTo(5));
            Assert.That(rule.Damage(4, 3, 1), Is.EqualTo(7));
            Assert.That(rule.Damage(4, 3, 2), Is.EqualTo(10)); // 7 × 1.5 = 10.5 → 切り捨て
            Assert.That(rule.Damage(3, 6, 3), Is.EqualTo(18)); // 9 × 2.0
        }

        [Test]
        public void Multiplier_values_are_adjustable()
        {
            var rule = new DamageRule(2.0f, 1.0f);
            Assert.That(rule.Multiplier(3), Is.EqualTo(4.0f).Within(1e-6));
            Assert.That(rule.Damage(5, 5, 3), Is.EqualTo(40));
        }
    }

    public class TurnResolverTests
    {
        /// <summary>
        /// 列0を下から A,A,X,A,B,C,D。X を消すと A が3つ縦にそろい（1連鎖目）、
        /// それが消えると B が行0に落ちて B,B,B が横にそろう（2連鎖目）。他は市松模様で並ばない。
        /// </summary>
        private static Board MultiChainBoard()
        {
            var b = new Board(7, 7, 5);
            int[] col0 = { 0, 0, 4, 0, 1, 2, 3 };
            for (int r = 0; r < 7; r++) b[0, r] = col0[r];
            for (int c = 1; c < 7; c++)
                for (int r = 0; r < 7; r++)
                    b[c, r] = (c + r) % 2 == 0 ? 2 : 3;
            b[1, 0] = 1;
            b[2, 0] = 1;
            return b;
        }

        [Test]
        public void Multi_level_chain_is_resolved_until_it_stops()
        {
            var board = MultiChainBoard();
            Assert.That(MatchFinder.FindGroups(board), Is.Empty, "開始時点では並んでいない");

            var rule = new DamageRule();
            var report = TurnResolver.Resolve(board, new[] { new Cell(0, 2) }, new GameRandom(3), rule);

            Assert.That(report.LineCleared, Is.EqualTo(1));
            Assert.That(report.ChainCount, Is.GreaterThanOrEqualTo(2));
            Assert.That(new HashSet<Cell>(report.Steps[1].Cleared).SetEquals(new[] { new Cell(0, 0), new Cell(0, 1), new Cell(0, 2) }));
            Assert.That(report.Steps[2].Cleared, Has.Member(new Cell(0, 0)).And.Member(new Cell(1, 0)).And.Member(new Cell(2, 0)));
            Assert.That(report.ChainCleared, Is.EqualTo(report.Steps.Skip(1).Sum(s => s.Cleared.Count)));
            Assert.That(report.Multiplier, Is.EqualTo(rule.Multiplier(report.ChainCount)));
            Assert.That(report.Damage, Is.EqualTo(rule.Damage(1, report.ChainCleared, report.ChainCount)));
            Assert.That(report.Damage, Is.GreaterThanOrEqualTo((int)((1 + 3 + 3) * 1.5f)));

            Assert.That(board.IsFull, Is.True, "連鎖の後も盤面は満タン");
            Assert.That(MatchFinder.FindGroups(board), Is.Empty, "連鎖が止まるまで繰り返している");
        }

        [Test]
        public void Line_without_chain_deals_cleared_count_damage()
        {
            var board = BoardFiller.CreateInitial(7, 7, 6, new GameRandom(11));
            var cells = LineHitTest.GetHitCells(new Vec2(0.5f, 0.5f), new Vec2(0.5f, 0.5f), 7, 7, 1f / 3f, 0.1f);
            var report = TurnResolver.Resolve(board, cells, new GameRandom(5), new DamageRule());
            Assert.That(report.LineCleared, Is.EqualTo(1));
            Assert.That(report.Damage, Is.EqualTo(new DamageRule().Damage(1, report.ChainCleared, report.ChainCount)));
            Assert.That(board.IsFull, Is.True);
        }

        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void Matches_made_by_refill_are_cleared_as_chains_until_the_board_settles(int colorCount)
        {
            var rng = new GameRandom(colorCount);
            var board = BoardFiller.CreateInitial(7, 7, colorCount, rng);
            int refillChains = 0, maxChain = 0;
            for (int turn = 0; turn < 500; turn++)
            {
                float y = rng.Next(7) + 0.5f;
                var cells = LineHitTest.GetHitCells(new Vec2(0.01f, y), new Vec2(6.99f, 7f - y), 7, 7, 1f / 3f, 0.1f);
                var report = TurnResolver.Resolve(board, cells, rng, new DamageRule());
                Assert.That(board.IsFull, Is.True);
                Assert.That(MatchFinder.FindGroups(board), Is.Empty, "連鎖が止まるまで消している");
                Assert.That(report.Steps, Has.Count.EqualTo(report.ChainCount + 1));
                Assert.That(report.Damage, Is.EqualTo(new DamageRule().Damage(report.LineCleared, report.ChainCleared, report.ChainCount)));
                refillChains += RefillChains.Count(report);
                maxChain = Math.Max(maxChain, report.ChainCount);
            }
            Assert.That(refillChains, Is.GreaterThan(0), "補充で3つ並んだブロックが連鎖として消える");
            Assert.That(maxChain, Is.GreaterThanOrEqualTo(4), "長い連鎖も最後まで処理される");
        }

        [Test]
        public void Steps_record_board_before_and_after_each_clear()
        {
            var board = MultiChainBoard();
            var before = board.Snapshot();
            var report = TurnResolver.Resolve(board, new[] { new Cell(0, 2) }, new GameRandom(3), new DamageRule());
            Assert.That(report.Steps[0].BoardBefore, Is.EqualTo(before));
            for (int i = 1; i < report.Steps.Count; i++)
                Assert.That(report.Steps[i].BoardBefore, Is.EqualTo(report.Steps[i - 1].BoardAfter));
            Assert.That(report.Steps.Last().BoardAfter, Is.EqualTo(board.Snapshot()));
            foreach (var step in report.Steps)
                Assert.That(step.Spawns.Count, Is.EqualTo(step.Cleared.Count), "消えた数だけ補充される");
        }
    }

    public class BattleTests
    {
        private static BattleParams Params(int playerHp = 30)
        {
            var p = new BattleParams { PlayerMaxHp = playerHp, ColorCount = 4 };
            p.Enemies.Add(new EnemyParams("A", 10, 5, 2));
            p.Enemies.Add(new EnemyParams("B", 20, 7, 3));
            p.Enemies.Add(new EnemyParams("Boss", 30, 12, 1));
            return p;
        }

        [Test]
        public void Enemy_counts_down_and_attacks_at_zero_then_resets()
        {
            var s = new BattleState(Params());
            Assert.That(s.Countdown, Is.EqualTo(2));
            var t1 = s.EnemyTurn();
            Assert.That(t1.Attacked, Is.False);
            Assert.That(s.Countdown, Is.EqualTo(1));
            var t2 = s.EnemyTurn();
            Assert.That(t2.Attacked, Is.True);
            Assert.That(t2.Damage, Is.EqualTo(5));
            Assert.That(s.PlayerHp, Is.EqualTo(25));
            Assert.That(s.Countdown, Is.EqualTo(2));
        }

        [Test]
        public void Defeating_enemies_in_order_leads_to_victory_and_player_hp_carries_over()
        {
            var s = new BattleState(Params());
            s.EnemyTurn();
            s.EnemyTurn(); // 5 ダメージ
            var r1 = s.PlayerAttack(999);
            Assert.That(r1.EnemyDefeated, Is.True);
            Assert.That(r1.NextEnemyIndex, Is.EqualTo(1));
            Assert.That(s.CurrentEnemy.Name, Is.EqualTo("B"));
            Assert.That(s.EnemyHp, Is.EqualTo(20));
            Assert.That(s.Countdown, Is.EqualTo(3), "敵が変わるとカウントはその敵の間隔から");
            Assert.That(s.PlayerHp, Is.EqualTo(25), "自機 HP は回復しない");

            s.PlayerAttack(19);
            Assert.That(s.EnemyHp, Is.EqualTo(1));
            s.PlayerAttack(1);
            Assert.That(s.CurrentEnemy.Name, Is.EqualTo("Boss"));
            var r3 = s.PlayerAttack(30);
            Assert.That(r3.EnemyDefeated, Is.True);
            Assert.That(s.Outcome, Is.EqualTo(BattleOutcome.Victory));
        }

        [Test]
        public void Player_hp_zero_is_defeat()
        {
            var s = new BattleState(Params(playerHp: 6));
            s.EnemyTurn();
            s.EnemyTurn();
            Assert.That(s.Outcome, Is.EqualTo(BattleOutcome.Ongoing));
            s.EnemyTurn();
            s.EnemyTurn();
            Assert.That(s.PlayerHp, Is.EqualTo(0));
            Assert.That(s.Outcome, Is.EqualTo(BattleOutcome.Defeat));
        }

        [Test]
        public void Session_turn_applies_damage_then_enemy_turn()
        {
            var p = Params();
            p.Enemies[0] = new EnemyParams("A", 500, 5, 2);
            var session = new BattleSession(p, 9);
            var outcome = session.PlayLine(new Vec2(0.5f, 3.5f), new Vec2(6.5f, 3.5f));
            Assert.That(outcome.Puzzle.LineCleared, Is.EqualTo(7));
            Assert.That(session.State.EnemyHp, Is.EqualTo(500 - outcome.Puzzle.Damage));
            Assert.That(outcome.EnemyTurn, Is.Not.Null);
            Assert.That(session.State.Countdown, Is.EqualTo(1));
            Assert.That(session.Board.IsFull, Is.True);
        }

        [Test]
        public void Session_ignores_line_started_outside_board()
        {
            var session = new BattleSession(Params(), 9);
            var before = session.Board.ToString();
            Assert.That(session.PlayLine(new Vec2(-1f, 3f), new Vec2(3f, 3f)), Is.Null);
            Assert.That(session.Board.ToString(), Is.EqualTo(before));
            Assert.That(session.State.Countdown, Is.EqualTo(2));
        }

        [Test]
        public void Killing_blow_skips_enemy_turn()
        {
            var p = Params();
            p.Enemies[0] = new EnemyParams("A", 1, 5, 1);
            var session = new BattleSession(p, 9);
            var outcome = session.PlayLine(new Vec2(2.5f, 2.5f), new Vec2(2.5f, 2.5f));
            Assert.That(outcome.PlayerAttack.EnemyDefeated, Is.True);
            Assert.That(outcome.EnemyTurn, Is.Null);
            Assert.That(session.State.PlayerHp, Is.EqualTo(30));
        }

        [Test]
        public void Boss_defeated_by_a_refill_chain_ends_in_victory_without_enemy_turn()
        {
            for (int seed = 1; seed <= 300; seed++)
            {
                var p = new BattleParams { PlayerMaxHp = 30, ColorCount = 4 };
                p.Enemies.Add(new EnemyParams("Boss", 8, 5, 1));
                var session = new BattleSession(p, seed);
                var outcome = session.PlayLine(new Vec2(0.01f, 0.5f), new Vec2(6.99f, 0.5f));
                Assert.That(outcome.Puzzle.LineCleared, Is.EqualTo(7));
                if (outcome.Puzzle.ChainCount == 0)
                {
                    Assert.That(outcome.OutcomeAfter, Is.EqualTo(BattleOutcome.Ongoing));
                    continue;
                }
                if (RefillChains.Count(outcome.Puzzle) == 0) continue;
                Assert.That(outcome.OutcomeAfter, Is.EqualTo(BattleOutcome.Victory));
                Assert.That(outcome.EnemyTurn, Is.Null);
                Assert.That(session.State.PlayerHp, Is.EqualTo(30));
                Assert.That(MatchFinder.FindGroups(session.Board), Is.Empty);
                Assert.That(session.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(0.5f, 0.5f)), Is.Null, "終わったら線を引けない");
                return;
            }
            Assert.Fail("補充で連鎖が起きる種が見つからない");
        }
    }
}
