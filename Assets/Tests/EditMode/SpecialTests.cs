using System.Collections.Generic;
using System.Linq;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LineBattle.Tests
{
    public class SpecialGaugeTests
    {
        private static TurnReport Cleared(int line, int chain) => new TurnReport { LineCleared = line, ChainCleared = chain };

        [Test]
        public void Gauge_fills_with_line_and_chain_blocks_and_stops_at_max()
        {
            var st = new SpecialState(new SpecialParams { Kind = SpecialKind.MettaSlash, GaugeMax = 20 });
            var board = new Board(7, 7, 5);
            st.AfterTurn(board, Cleared(5, 3));
            Assert.That(st.Gauge, Is.EqualTo(8));
            Assert.That(st.IsReady, Is.False);
            st.AfterTurn(board, Cleared(10, 10));
            Assert.That(st.Gauge, Is.EqualTo(20), "満タンで止まる");
            Assert.That(st.GaugeRatio, Is.EqualTo(1f));
            Assert.That(st.IsReady, Is.True);
        }

        [Test]
        public void Character_without_special_never_fills()
        {
            var st = new SpecialState(new SpecialParams { Kind = SpecialKind.None, GaugeMax = 1 });
            st.AfterTurn(new Board(7, 7, 5), Cleared(30, 0));
            Assert.That(st.Gauge, Is.EqualTo(0));
            Assert.That(st.IsReady, Is.False);
            Assert.That(st.Activate(new Board(7, 7, 5), new GameRandom(1), new DamageRule(), 1f / 3f), Is.Null);
        }

        [Test]
        public void Activate_needs_a_full_gauge_and_empties_it()
        {
            var session = new ScoreAttackSession(new ScoreAttackParams { ColorCount = 5, Special = new SpecialParams { Kind = SpecialKind.MettaSlash, GaugeMax = 10 } }, 3);
            Assert.That(session.PlaySpecial(), Is.Null, "空のゲージでは出ない");
            session.Special.SetGauge(10);
            var sp = session.PlaySpecial();
            Assert.That(sp, Is.Not.Null);
            Assert.That(session.Special.Gauge, Is.EqualTo(0));
            Assert.That(session.Special.Activations, Is.EqualTo(1));
            Assert.That(session.PlaySpecial(), Is.Null, "一度出したら空");
        }

        [Test]
        public void Refill_without_ban_uses_the_same_random_sequence_as_before()
        {
            var a = new Board(7, 7, 5);
            var b = new Board(7, 7, 5);
            var ra = new GameRandom(77);
            var rb = new GameRandom(77);
            BoardFiller.Refill(a, ra);
            for (int c = 0; c < 7; c++)
                for (int r = 0; r < 7; r++)
                    b[c, r] = rb.Next(5);
            Assert.That(a.Snapshot(), Is.EqualTo(b.Snapshot()));
        }

        [Test]
        public void Refill_color_skips_the_banned_color()
        {
            var board = new Board(7, 7, 4) { BannedColor = 1 };
            Assert.That(board.RefillColorCount, Is.EqualTo(3));
            Assert.That(Enumerable.Range(0, 3).Select(board.RefillColor), Is.EqualTo(new[] { 0, 2, 3 }));
            board.BannedColor = Board.Empty;
            Assert.That(board.RefillColorCount, Is.EqualTo(4));
            Assert.That(board.Clone().BannedColor, Is.EqualTo(Board.Empty));
            board.BannedColor = 3;
            Assert.That(board.Clone().BannedColor, Is.EqualTo(3), "複製しても禁止の色を引き継ぐ");
        }
    }

    public class SakuraSpecialTests
    {
        private static SpecialParams Sakura(int cells) => new SpecialParams { Kind = SpecialKind.MettaSlash, GaugeMax = 10, SlashCells = cells };

        [TestCase(10, 5)]
        [TestCase(24, 6)]
        [TestCase(49, 4)]
        public void Metta_slash_cuts_at_least_the_set_number_of_cells_with_many_slashes(int cells, int colors)
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var session = new ScoreAttackSession(new ScoreAttackParams { ColorCount = colors, Special = Sakura(cells) }, seed);
                var before = session.Board.Snapshot();
                session.Special.SetGauge(10);
                var sp = session.PlaySpecial().Special;
                Assert.That(sp.Kind, Is.EqualTo(SpecialKind.MettaSlash));
                Assert.That(sp.Puzzle.LineCleared, Is.GreaterThanOrEqualTo(cells));
                Assert.That(sp.Slashes.Count, Is.GreaterThanOrEqualTo(Mathf.Min(3, cells / 4)), "何本も斬る");
                Assert.That(sp.Puzzle.Steps[0].BoardBefore, Is.EqualTo(before));
                Assert.That(sp.Puzzle.Steps[0].Cleared.Count, Is.EqualTo(sp.Puzzle.LineCleared));
                foreach (var l in sp.Slashes)
                {
                    Assert.That(l.A.X, Is.InRange(0f, 7f));
                    Assert.That(l.A.Y, Is.InRange(0f, 7f));
                    Assert.That(l.B.X, Is.InRange(0f, 7f));
                    Assert.That(l.B.Y, Is.InRange(0f, 7f));
                }
                Assert.That(session.Board.IsFull, Is.True, "落下・補充される");
                Assert.That(MatchFinder.FindGroups(session.Board), Is.Empty, "連鎖は止まるまで進む");
                var rule = new DamageRule();
                Assert.That(sp.Gained, Is.EqualTo(rule.Damage(sp.Puzzle.LineCleared, sp.Puzzle.ChainCleared, sp.Puzzle.ChainCount)), "通常の消去と同じ式");
            }
        }

        [Test]
        public void Whole_board_when_set_to_49()
        {
            var session = new ScoreAttackSession(new ScoreAttackParams { ColorCount = 4, Special = Sakura(49) }, 5);
            session.Special.SetGauge(10);
            Assert.That(session.PlaySpecial().Special.Puzzle.LineCleared, Is.EqualTo(49));
        }

        [Test]
        public void Score_attack_adds_the_gain_without_using_a_line()
        {
            var session = new ScoreAttackSession(new ScoreAttackParams { TurnLimit = 5, ColorCount = 5, Special = Sakura(20) }, 9);
            session.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(6.5f, 0.5f));
            int score = session.Score;
            session.Special.SetGauge(10);
            var sp = session.PlaySpecial();
            Assert.That(sp.Gained, Is.GreaterThanOrEqualTo(20));
            Assert.That(sp.ScoreAfter, Is.EqualTo(score + sp.Gained));
            Assert.That(session.Score, Is.EqualTo(sp.ScoreAfter));
            Assert.That(session.TurnsLeft, Is.EqualTo(4), "本数は減らない");
        }

        [Test]
        public void Gauge_fills_on_a_line_and_the_outcome_says_it_is_ready()
        {
            var session = new ScoreAttackSession(new ScoreAttackParams { TurnLimit = 5, ColorCount = 5, Special = new SpecialParams { Kind = SpecialKind.MettaSlash, GaugeMax = 3 } }, 9);
            var t = session.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(6.5f, 0.5f));
            Assert.That(session.Special.Gauge, Is.EqualTo(3));
            Assert.That(t.SpecialReady, Is.True);
        }

        [Test]
        public void Last_line_does_not_fire_the_special()
        {
            var session = new ScoreAttackSession(new ScoreAttackParams { TurnLimit = 1, ColorCount = 5, Special = new SpecialParams { Kind = SpecialKind.MettaSlash, GaugeMax = 3 } }, 9);
            var t = session.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(6.5f, 0.5f));
            Assert.That(t.Finished, Is.True);
            Assert.That(t.SpecialReady, Is.False);
            Assert.That(session.PlaySpecial(), Is.Null);
        }

        private static BattleParams Battle(params EnemyParams[] enemies)
        {
            var p = new BattleParams { PlayerMaxHp = 100, ColorCount = 5, Special = Sakura(30) };
            p.Special.GaugeMax = 3;
            p.Enemies.AddRange(enemies);
            return p;
        }

        [Test]
        public void Battle_special_damages_the_enemy_without_an_enemy_turn()
        {
            var s = new BattleSession(Battle(new EnemyParams("硬い", 9999, 5, 2), new EnemyParams("ボス", 10, 1, 3)), 4);
            var t = s.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(6.5f, 0.5f));
            Assert.That(t.SpecialReady, Is.True);
            int hp = s.State.EnemyHp, count = s.State.Countdown, playerHp = s.State.PlayerHp;
            var sp = s.PlaySpecial();
            Assert.That(sp.PlayerAttack.Damage, Is.EqualTo(sp.Special.Gained));
            Assert.That(s.State.EnemyHp, Is.EqualTo(hp - sp.Special.Gained));
            Assert.That(s.State.Countdown, Is.EqualTo(count), "敵の手番は無い");
            Assert.That(s.State.PlayerHp, Is.EqualTo(playerHp));
        }

        [Test]
        public void Battle_special_can_defeat_the_enemy_and_bring_the_next()
        {
            var s = new BattleSession(Battle(new EnemyParams("弱い", 40, 1, 9), new EnemyParams("ボス", 9999, 1, 9)), 4);
            s.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(0.5f, 0.5f));
            s.Special.SetGauge(s.Special.GaugeMax);
            var sp = s.PlaySpecial();
            Assert.That(sp.PlayerAttack.EnemyDefeated, Is.True);
            Assert.That(sp.PlayerAttack.NextEnemyIndex, Is.EqualTo(1));
            Assert.That(s.State.Countdown, Is.EqualTo(9), "次の敵は「あと（間隔）」で出る");
            Assert.That(sp.OutcomeAfter, Is.EqualTo(BattleOutcome.Ongoing));
        }

        [Test]
        public void Battle_special_can_win_the_battle()
        {
            var s = new BattleSession(Battle(new EnemyParams("ボス", 40, 1, 9)), 4);
            s.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(0.5f, 0.5f));
            s.Special.SetGauge(s.Special.GaugeMax);
            var sp = s.PlaySpecial();
            Assert.That(sp.OutcomeAfter, Is.EqualTo(BattleOutcome.Victory));
            Assert.That(s.PlaySpecial(), Is.Null);
            Assert.That(s.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(0.5f, 0.5f)), Is.Null);
        }

        [Test]
        public void No_special_when_the_line_ends_the_battle()
        {
            var win = new BattleSession(Battle(new EnemyParams("ボス", 1, 1, 9)), 4);
            var t = win.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(6.5f, 0.5f));
            Assert.That(t.OutcomeAfter, Is.EqualTo(BattleOutcome.Victory));
            Assert.That(t.SpecialReady, Is.False);
            Assert.That(win.PlaySpecial(), Is.Null);

            var lose = new BattleSession(Battle(new EnemyParams("強い", 9999, 999, 1)), 4);
            t = lose.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(6.5f, 0.5f));
            Assert.That(t.OutcomeAfter, Is.EqualTo(BattleOutcome.Defeat));
            Assert.That(t.SpecialReady, Is.False);
            Assert.That(lose.PlaySpecial(), Is.Null);
        }

        [Test]
        public void Special_ready_on_the_turn_an_enemy_falls_hits_the_next_enemy()
        {
            var s = new BattleSession(Battle(new EnemyParams("弱い", 1, 1, 9), new EnemyParams("ボス", 9999, 1, 9)), 4);
            var t = s.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(6.5f, 0.5f));
            Assert.That(t.PlayerAttack.EnemyDefeated, Is.True);
            Assert.That(t.SpecialReady, Is.True);
            var sp = s.PlaySpecial();
            Assert.That(sp.PlayerAttack.EnemyIndex, Is.EqualTo(1));
        }
    }

    public class WakabaSpecialTests
    {
        private static SpecialParams Wakaba(int turns) => new SpecialParams { Kind = SpecialKind.ColorBan, GaugeMax = 10, BanTurns = turns };

        private static bool HasColor(int[] cells, int color) => cells.Contains(color);

        [TestCase(4, 1)]
        [TestCase(5, 2)]
        [TestCase(6, 6)]
        public void Banned_color_is_gone_from_board_and_refill_for_n_lines_then_returns(int colors, int turns)
        {
            for (int seed = 1; seed <= 15; seed++)
            {
                var session = new ScoreAttackSession(new ScoreAttackParams { TurnLimit = 99, ColorCount = colors, Special = Wakaba(turns) }, seed);
                session.Special.SetGauge(10);
                var sp = session.PlaySpecial().Special;
                int color = sp.BannedColor;
                Assert.That(color, Is.InRange(0, colors - 1));
                Assert.That(HasColor(sp.BoardBeforeRecolor, color), Is.True);
                Assert.That(HasColor(sp.BoardAfterRecolor, color), Is.False, "盤面のその色を他の色に変える");
                Assert.That(sp.Recolored.Count, Is.EqualTo(sp.BoardBeforeRecolor.Count(v => v == color)));
                foreach (var step in sp.Puzzle.Steps) Assert.That(HasColor(step.BoardAfter, color), Is.False);
                Assert.That(HasColor(session.Board.Snapshot(), color), Is.False);
                Assert.That(session.Special.BanTurnsLeft, Is.EqualTo(turns));
                Assert.That(session.Board.BannedColor, Is.EqualTo(color));

                var rng = new GameRandom(seed * 31);
                for (int i = 0; i < turns; i++)
                {
                    var t = PlayRandomLine(session, rng);
                    foreach (var step in t.Puzzle.Steps)
                    {
                        Assert.That(step.Spawns.Select(x => x.Color), Has.No.Member(color), "補充にも出ない");
                        Assert.That(HasColor(step.BoardAfter, color), Is.False, "連鎖の途中も出ない");
                    }
                    Assert.That(session.Special.BanTurnsLeft, Is.EqualTo(turns - 1 - i));
                }
                Assert.That(session.Board.BannedColor, Is.EqualTo(Board.Empty), "N 手で元の色数に戻る");
                Assert.That(session.Special.IsBanActive, Is.False);

                bool back = false;
                for (int i = 0; i < 30 && !back; i++)
                {
                    var t = PlayRandomLine(session, rng);
                    back = t.Puzzle.Steps.Any(st => st.Spawns.Any(x => x.Color == color));
                }
                Assert.That(back, Is.True, "戻った後は補充に出る");
            }
        }

        private static ScoreTurnOutcome PlayRandomLine(ScoreAttackSession s, GameRandom rng)
        {
            var a = new Vec2(rng.Next(7) + 0.5f, 0.01f);
            var b = new Vec2(rng.Next(7) + 0.5f, 6.99f);
            return s.PlayLine(a, b);
        }

        [Test]
        public void Recolor_can_avoid_making_matches()
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                var p = Wakaba(1);
                p.RecolorMakesChains = false;
                var session = new ScoreAttackSession(new ScoreAttackParams { ColorCount = 6, Special = p }, seed);
                session.Special.SetGauge(10);
                var sp = session.PlaySpecial().Special;
                var after = new Board(7, 7, 6);
                for (int i = 0; i < 49; i++) after[i % 7, i / 7] = sp.BoardAfterRecolor[i];
                Assert.That(MatchFinder.FindGroups(after), Is.Empty, "そろわない色に変える");
                Assert.That(sp.Puzzle.Steps, Is.Empty);
                Assert.That(sp.Gained, Is.EqualTo(0));
            }
        }

        [Test]
        public void Bans_the_most_common_color()
        {
            var session = new ScoreAttackSession(new ScoreAttackParams { ColorCount = 5, Special = Wakaba(2) }, 3);
            var counts = Enumerable.Range(0, 5).Select(c => session.Board.Snapshot().Count(v => v == c)).ToList();
            session.Special.SetGauge(10);
            var sp = session.PlaySpecial().Special;
            Assert.That(sp.BannedColor, Is.EqualTo(counts.IndexOf(counts.Max())));
        }

        [Test]
        public void Firing_again_during_the_ban_keeps_the_color_and_restarts_the_count()
        {
            var session = new ScoreAttackSession(new ScoreAttackParams { TurnLimit = 99, ColorCount = 5, Special = Wakaba(3) }, 8);
            session.Special.SetGauge(10);
            int color = session.PlaySpecial().Special.BannedColor;
            session.PlayLine(new Vec2(0.5f, 0.01f), new Vec2(0.5f, 6.99f));
            Assert.That(session.Special.BanTurnsLeft, Is.EqualTo(2));
            session.Special.SetGauge(10);
            var again = session.PlaySpecial().Special;
            Assert.That(again.BannedColor, Is.EqualTo(color));
            Assert.That(again.Recolored, Is.Empty, "もう盤面に無い");
            Assert.That(session.Special.BanTurnsLeft, Is.EqualTo(3), "手数は足さずに数え直す");
            Assert.That(session.Board.BannedColor, Is.EqualTo(color));
        }

        [Test]
        public void Chains_made_by_recoloring_are_resolved_and_scored()
        {
            var board = Board.FromRows(4,
                "0102030",
                "1210302",
                "0102030",
                "1210302",
                "0102030",
                "1210302",
                "2121212");
            var st = new SpecialState(new SpecialParams { Kind = SpecialKind.ColorBan, GaugeMax = 1, BanTurns = 1 });
            st.SetGauge(1);
            var sp = st.Activate(board, new GameRandom(5), new DamageRule(), 1f / 3f);
            Assert.That(sp.Puzzle.LineCleared, Is.EqualTo(0));
            Assert.That(sp.Puzzle.Steps.All(s => s.ChainIndex >= 1), Is.True);
            Assert.That(sp.Gained, Is.EqualTo(new DamageRule().Damage(0, sp.Puzzle.ChainCleared, sp.Puzzle.ChainCount)));
            Assert.That(MatchFinder.FindGroups(board), Is.Empty);
            Assert.That(board.Snapshot(), Has.No.Member(sp.BannedColor));
        }

        [Test]
        public void Chains_still_work_with_one_color_fewer()
        {
            var board = Board.FromRows(4,
                "1231231",
                "2312312",
                "3123123",
                "1231231",
                "2312312",
                "3123123",
                "0012312");
            board.BannedColor = 0;
            var report = TurnResolver.Resolve(board, new List<Cell> { new Cell(2, 0) }, new GameRandom(3), new DamageRule());
            Assert.That(report.Steps.SelectMany(s => s.Spawns).Select(s => s.Color), Has.No.Member(0));
            Assert.That(board.IsFull, Is.True);
            Assert.That(MatchFinder.FindGroups(board), Is.Empty);
        }

        [Test]
        public void Battle_ban_counts_down_per_line_and_lifts()
        {
            var p = new BattleParams { PlayerMaxHp = 100, ColorCount = 5, Special = Wakaba(2) };
            p.Enemies.Add(new EnemyParams("硬い", 99999, 1, 9));
            var s = new BattleSession(p, 6);
            s.Special.SetGauge(10);
            var sp = s.PlaySpecial();
            Assert.That(sp.Special.BannedColor, Is.Not.EqualTo(Board.Empty));
            s.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(0.5f, 0.5f));
            Assert.That(s.Special.BanTurnsLeft, Is.EqualTo(1));
            Assert.That(s.Board.BannedColor, Is.EqualTo(sp.Special.BannedColor));
            s.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(0.5f, 0.5f));
            Assert.That(s.Special.BanTurnsLeft, Is.EqualTo(0));
            Assert.That(s.Board.BannedColor, Is.EqualTo(Board.Empty));
        }
    }

    public class SpecialConfigTests
    {
        private static GameConfig Config => AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Settings/GameConfig.asset");

        [Test]
        public void Characters_have_their_specials_in_skin_order()
        {
            var skin = AssetDatabase.LoadAssetAtPath<SkinConfig>("Assets/Settings/Skin.asset");
            Assert.That(skin.characters.Select(c => c.displayName), Is.EqualTo(new[] { "サクラ", "ワカバ" }));
            Assert.That(Config.specials.Select(s => s.kind), Is.EqualTo(new[] { SpecialKind.MettaSlash, SpecialKind.ColorBan }));
            Assert.That(Config.specials.Select(s => s.displayName), Is.EqualTo(new[] { "桜花乱れ斬り", "若葉染め" }));
            Assert.That(Config.Special(1).kind, Is.EqualTo(SpecialKind.ColorBan));
            Assert.That(Config.Special(9).kind, Is.EqualTo(SpecialKind.MettaSlash), "一覧に無い番号は先頭");
        }

        [Test]
        public void Asset_values_match_a_new_config()
        {
            var fresh = ScriptableObject.CreateInstance<GameConfig>();
            var c = Config;
            Assert.That((c.specialGaugeMax, c.hardBattleSpecialGaugeRate), Is.EqualTo((fresh.specialGaugeMax, fresh.hardBattleSpecialGaugeRate)));
            foreach (var d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
            {
                var a = c.SpecialTuning(d);
                var b = fresh.SpecialTuning(d);
                Assert.That((a.sakuraSlashCells, a.wakabaBanTurns, a.wakabaRecolorMakesChains),
                    Is.EqualTo((b.sakuraSlashCells, b.wakabaBanTurns, b.wakabaRecolorMakesChains)), d.ToString());
            }
            Assert.That((c.specialReadyPause, c.cutInTime, c.specialSlashInterval, c.recolorTime),
                Is.EqualTo((fresh.specialReadyPause, fresh.cutInTime, fresh.specialSlashInterval, fresh.recolorTime)));
            Assert.That(c.specials.Select(s => (s.kind, s.displayName)), Is.EqualTo(fresh.specials.Select(s => (s.kind, s.displayName))));
            Object.DestroyImmediate(fresh);
        }

        [Test]
        public void Params_use_the_difficulty_values_and_the_hard_battle_gauge_rate()
        {
            var c = ScriptableObject.CreateInstance<GameConfig>();
            c.specialGaugeMax = 100;
            c.hardBattleSpecialGaugeRate = 4f;
            c.easySpecial = new SpecialTuning(49, 1, false);
            c.normalSpecial = new SpecialTuning(10, 2, true);
            c.hardSpecial = new SpecialTuning(11, 6, true);
            Assert.That(c.ToBattleParams(Difficulty.Hard, SpecialKind.MettaSlash).Special.GaugeMax, Is.EqualTo(400));
            Assert.That(c.ToBattleParams(Difficulty.Normal, SpecialKind.MettaSlash).Special.GaugeMax, Is.EqualTo(100));
            Assert.That(c.ToScoreAttackParams(Difficulty.Hard, SpecialKind.ColorBan).Special.GaugeMax, Is.EqualTo(100), "スコアアタックには掛けない");
            Assert.That(c.ToScoreAttackParams(Difficulty.Easy, SpecialKind.MettaSlash).Special.SlashCells, Is.EqualTo(49));
            Assert.That(c.ToBattleParams(Difficulty.Normal, SpecialKind.MettaSlash).Special.SlashCells, Is.EqualTo(10));
            Assert.That(c.ToBattleParams(Difficulty.Hard, SpecialKind.MettaSlash).Special.SlashCells, Is.EqualTo(11));
            Assert.That(c.ToBattleParams(Difficulty.Easy, SpecialKind.ColorBan).Special.BanTurns, Is.EqualTo(1));
            Assert.That(c.ToScoreAttackParams(Difficulty.Normal, SpecialKind.ColorBan).Special.BanTurns, Is.EqualTo(2));
            Assert.That(c.ToScoreAttackParams(Difficulty.Hard, SpecialKind.ColorBan).Special.BanTurns, Is.EqualTo(6));
            Assert.That(c.ToScoreAttackParams(Difficulty.Easy, SpecialKind.ColorBan).Special.RecolorMakesChains, Is.False);
            Assert.That(c.ToBattleParams(Difficulty.Normal, SpecialKind.ColorBan).Special.RecolorMakesChains, Is.True);
            Assert.That(c.ToBattleParams(Difficulty.Normal).Special.Kind, Is.EqualTo(SpecialKind.None));
            Object.DestroyImmediate(c);
        }
    }
}
