using System.Collections.Generic;
using System.Linq;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;

namespace LineBattle.Tests
{
    public class ScoreAttackSessionTests
    {
        private static ScoreAttackSession NewSession(int turns = 3, int seed = 42) =>
            new ScoreAttackSession(new ScoreAttackParams { TurnLimit = turns, ColorCount = 5 }, seed);

        [Test]
        public void Score_is_damage_formula_summed_over_turns_and_ends_after_turn_limit()
        {
            var s = NewSession(3);
            Assert.That(s.TurnsLeft, Is.EqualTo(3));
            int expected = 0;
            for (int i = 0; i < 3; i++)
            {
                // ロジックだけで同じ盤面・乱数の期待値を出す（ダメージと同じ式）
                var cells = s.PreviewCells(new Vec2(0.5f, 3.5f), new Vec2(6.5f, 3.5f));
                var report = TurnResolver.Resolve(s.Board.Clone(), cells, s.Random.Clone(), s.Params.ScoreRule);
                var o = s.PlayLine(new Vec2(0.5f, 3.5f), new Vec2(6.5f, 3.5f));
                Assert.That(o.Gained, Is.EqualTo(report.Damage));
                Assert.That(o.Gained, Is.EqualTo(s.Params.ScoreRule.Damage(o.Puzzle.LineCleared, o.Puzzle.ChainCleared, o.Puzzle.ChainCount)));
                expected += o.Gained;
                Assert.That(o.ScoreAfter, Is.EqualTo(expected));
                Assert.That(o.TurnsLeftAfter, Is.EqualTo(2 - i));
                Assert.That(o.Finished, Is.EqualTo(i == 2));
                Assert.That(s.Board.IsFull, Is.True);
            }
            Assert.That(s.IsFinished, Is.True);
            Assert.That(s.PlayLine(new Vec2(0.5f, 0.5f), new Vec2(0.5f, 0.5f)), Is.Null, "終わったら線を引けない");
            Assert.That(s.Score, Is.EqualTo(expected));
        }

        [Test]
        public void Line_starting_outside_board_does_not_use_a_turn()
        {
            var s = NewSession(3);
            Assert.That(s.CanStartLineAt(new Vec2(-0.5f, 3f)), Is.False);
            Assert.That(s.PlayLine(new Vec2(-5f, -5f), new Vec2(-6f, -6f)), Is.Null);
            Assert.That(s.TurnsLeft, Is.EqualTo(3));
        }

        [Test]
        public void Same_seed_and_same_lines_give_same_score()
        {
            var a = NewSession(5, 7);
            var b = NewSession(5, 7);
            for (int i = 0; i < 5; i++)
            {
                a.PlayLine(new Vec2(i + 0.5f, 0.5f), new Vec2(i + 0.5f, 6.5f));
                b.PlayLine(new Vec2(i + 0.5f, 0.5f), new Vec2(i + 0.5f, 6.5f));
            }
            Assert.That(a.Score, Is.EqualTo(b.Score));
        }

        [Test]
        public void Refill_chain_on_the_last_turn_is_scored_before_the_game_ends()
        {
            for (int seed = 1; seed <= 300; seed++)
            {
                var s = new ScoreAttackSession(new ScoreAttackParams { TurnLimit = 1, ColorCount = 4 }, seed);
                var o = s.PlayLine(new Vec2(0.01f, 0.5f), new Vec2(6.99f, 0.5f));
                if (RefillChains.Count(o.Puzzle) == 0) continue;
                Assert.That(o.Finished, Is.True);
                Assert.That(s.IsFinished, Is.True);
                Assert.That(o.Puzzle.ChainCleared, Is.GreaterThanOrEqualTo(3));
                Assert.That(s.Score, Is.EqualTo(s.Params.ScoreRule.Damage(7, o.Puzzle.ChainCleared, o.Puzzle.ChainCount)));
                Assert.That(MatchFinder.FindGroups(s.Board), Is.Empty);
                Assert.That(s.Board.IsFull, Is.True);
                return;
            }
            Assert.Fail("補充で連鎖が起きる種が見つからない");
        }
    }

    public class HighScoreTests
    {
        [Test]
        public void First_record_is_always_new_even_zero()
        {
            Assert.That(HighScoreRule.IsNewRecord(null, 0), Is.True);
            Assert.That(HighScoreRule.IsNewRecord(null, 50), Is.True);
        }

        [Test]
        public void Tie_is_not_new_higher_is_new_lower_is_not()
        {
            Assert.That(HighScoreRule.IsNewRecord(100, 100), Is.False, "同点は更新しない");
            Assert.That(HighScoreRule.IsNewRecord(100, 101), Is.True);
            Assert.That(HighScoreRule.IsNewRecord(100, 99), Is.False);
        }

        [Test]
        public void Store_keeps_high_score_per_difficulty()
        {
            var mem = new MemoryStore();
            var hs = new HighScoreStore(mem);
            Assert.That(hs.Get(Difficulty.Normal), Is.Null, "未記録");

            var r1 = hs.Submit(Difficulty.Normal, 80);
            Assert.That(r1.IsNewRecord, Is.True);
            Assert.That(r1.Previous, Is.Null);
            Assert.That(r1.Best, Is.EqualTo(80));

            var tie = hs.Submit(Difficulty.Normal, 80);
            Assert.That(tie.IsNewRecord, Is.False);
            Assert.That(tie.Best, Is.EqualTo(80));

            var lower = hs.Submit(Difficulty.Normal, 30);
            Assert.That(lower.IsNewRecord, Is.False);
            Assert.That(lower.Best, Is.EqualTo(80));

            var higher = hs.Submit(Difficulty.Normal, 120);
            Assert.That(higher.IsNewRecord, Is.True);
            Assert.That(higher.Previous, Is.EqualTo(80));

            Assert.That(hs.Get(Difficulty.Easy), Is.Null, "難易度ごとに別");
            Assert.That(new HighScoreStore(mem).Get(Difficulty.Normal), Is.EqualTo(120), "読み直しても残る");
        }
    }

    public class DifficultyTests
    {
        [Test]
        public void Three_difficulties_with_unchanged_numbers_keys_and_color_counts()
        {
            Assert.That(System.Enum.GetValues(typeof(Difficulty)), Is.EqualTo(new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard }));
            Assert.That((int)Difficulty.Easy, Is.EqualTo(0));
            Assert.That((int)Difficulty.Normal, Is.EqualTo(1));
            Assert.That((int)Difficulty.Hard, Is.EqualTo(2));
            Assert.That(HighScoreStore.Key(Difficulty.Easy), Is.EqualTo("HighScore.Easy"));
            Assert.That(HighScoreStore.Key(Difficulty.Normal), Is.EqualTo("HighScore.Normal"));
            Assert.That(HighScoreStore.Key(Difficulty.Hard), Is.EqualTo("HighScore.Hard"));

            var config = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Settings/GameConfig.asset");
            Assert.That(config.ToScoreAttackParams(Difficulty.Easy).ColorCount, Is.EqualTo(4));
            Assert.That(config.ToScoreAttackParams(Difficulty.Normal).ColorCount, Is.EqualTo(5));
            Assert.That(config.ToScoreAttackParams(Difficulty.Hard).ColorCount, Is.EqualTo(6));
            Assert.That(config.ToBattleParams(Difficulty.Easy).ColorCount, Is.EqualTo(4));
            Assert.That(config.ToBattleParams(Difficulty.Normal).ColorCount, Is.EqualTo(5));
            Assert.That(config.ToBattleParams(Difficulty.Hard).ColorCount, Is.EqualTo(6));
        }

        [Test]
        public void Only_hard_multiplies_enemy_hp_and_attack()
        {
            var config = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Settings/GameConfig.asset");
            string Enemies(Difficulty d) =>
                string.Join(" ", config.ToBattleParams(d).Enemies.Select(e => $"{e.Name}:{e.MaxHp}/{e.Attack}/{e.AttackInterval}"));
            const string baseEnemies = "ちょうちん:20/3/3 しずく:25/4/3 ひとだま:32/5/3 かべくん:42/6/3 おに:55/7/3 うらおに:80/9/3";
            Assert.That(Enemies(Difficulty.Easy), Is.EqualTo(baseEnemies));
            Assert.That(Enemies(Difficulty.Normal), Is.EqualTo(baseEnemies));
            Assert.That(Enemies(Difficulty.Hard), Is.EqualTo("ちょうちん:38/6/3 しずく:48/8/3 ひとだま:61/10/3 かべくん:80/12/3 おに:104/14/3 うらおに:152/18/3"));
            foreach (Difficulty d in System.Enum.GetValues(typeof(Difficulty)))
                Assert.That(config.ToBattleParams(d).PlayerMaxHp, Is.EqualTo(100));

            var tiny = ScriptableObject.CreateInstance<GameConfig>();
            tiny.enemies = new[] { new EnemyConfig("弱い敵", 1, 0, 1) };
            tiny.hardEnemyHpRate = 0.1f;
            var hard = tiny.ToBattleParams(Difficulty.Hard).Enemies[0];
            Assert.That(hard.MaxHp, Is.EqualTo(1), "HP は 1 より下げない");
            Assert.That(hard.Attack, Is.EqualTo(0));
            Object.DestroyImmediate(tiny);
        }
    }

    public class GameSettingsTests
    {
        [Test]
        public void Defaults_are_config_volumes_and_cursor_on()
        {
            var s = new GameSettings(new MemoryStore(), 0.8f, 0.6f);
            Assert.That(s.BgmVolume, Is.EqualTo(0.8f).Within(1e-6));
            Assert.That(s.SeVolume, Is.EqualTo(0.6f).Within(1e-6));
            Assert.That(s.UseGameCursor, Is.True, "ゲーム内カーソルの既定は ON");
        }

        [Test]
        public void Values_are_saved_and_restored_by_a_new_instance()
        {
            var mem = new MemoryStore();
            var s = new GameSettings(mem);
            int changed = 0;
            s.Changed += () => changed++;
            s.SetBgmVolume(0.25f);
            s.SetSeVolume(1.5f); // 範囲外は 0〜1 に収める
            s.SetUseGameCursor(false);
            Assert.That(changed, Is.EqualTo(3));
            Assert.That(mem.SaveCount, Is.EqualTo(3), "変えるたびに保存する");

            var reloaded = new GameSettings(mem);
            Assert.That(reloaded.BgmVolume, Is.EqualTo(0.25f).Within(1e-6));
            Assert.That(reloaded.SeVolume, Is.EqualTo(1f).Within(1e-6));
            Assert.That(reloaded.UseGameCursor, Is.False);
        }

        [Test]
        public void Cursor_color_defaults_to_first_and_is_saved()
        {
            var mem = new MemoryStore();
            var s = new GameSettings(mem);
            Assert.That(s.CursorColorIndex, Is.EqualTo(GameSettings.DefaultCursorColorIndex).And.EqualTo(0), "既定は候補の先頭（白）");
            int changed = 0;
            s.Changed += () => changed++;
            s.SetCursorColorIndex(3);
            Assert.That(changed, Is.EqualTo(1), "変えたら知らせる（カーソルにすぐ反映するため）");
            Assert.That(mem.SaveCount, Is.EqualTo(1));
            Assert.That(mem.GetInt(GameSettings.CursorColorKey, -1), Is.EqualTo(3));
            Assert.That(new GameSettings(mem).CursorColorIndex, Is.EqualTo(3), "読み直しても残る");
            s.SetCursorColorIndex(-5);
            Assert.That(s.CursorColorIndex, Is.EqualTo(0), "負の値は 0");
        }

        [Test]
        public void Cursor_color_candidates_are_white_red_cyan_yellow()
        {
            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                var expected = new[]
                {
                    new Color32(245, 245, 245, 255), new Color32(233, 72, 63, 255),
                    new Color32(79, 208, 232, 255), new Color32(247, 220, 110, 255),
                };
                Assert.That(cfg.cursorColors.Length, Is.EqualTo(expected.Length));
                for (int i = 0; i < expected.Length; i++)
                    Assert.That((Color32)cfg.CursorColor(i), Is.EqualTo(expected[i]), $"{i} 番目");
                Assert.That(cfg.CursorColor(99), Is.EqualTo(cfg.cursorColors[0]), "範囲外は先頭（白）");
                cfg.cursorColors = new Color[0];
                Assert.That(cfg.CursorColor(0), Is.EqualTo(Color.white), "候補が空なら白");
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void Cursor_style_defaults_to_arrow_and_is_saved()
        {
            var mem = new MemoryStore();
            var s = new GameSettings(mem);
            Assert.That(s.CursorStyleIndex, Is.EqualTo(GameSettings.DefaultCursorStyleIndex).And.EqualTo(1), "既定は 2 番目（矢印）");
            s.SetCursorStyleIndex(0);
            Assert.That(new GameSettings(mem).CursorStyleIndex, Is.EqualTo(0), "読み直しても残る");

            var skin = ScriptableObject.CreateInstance<SkinConfig>();
            try
            {
                Assert.That(skin.cursorStyles.Length, Is.EqualTo(2));
                Assert.That(skin.CursorStyle(0).displayName, Is.EqualTo("刀"));
                Assert.That(skin.CursorStyle(1).displayName, Is.EqualTo("矢印"));
                Assert.That(skin.CursorStyle(0).size, Is.EqualTo(new Vector2(40, 40)), "刀は 20x20 の 2 倍");
                Assert.That(skin.CursorStyle(1).size, Is.EqualTo(new Vector2(32, 32)), "矢印は 16x16 の 2 倍");
                Assert.That(skin.CursorStyle(5), Is.SameAs(skin.cursorStyles[0]), "範囲外は先頭");
                skin.cursorStyles = new CursorStyle[0];
                Assert.That(skin.CursorStyle(0), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(skin);
            }
        }

        [Test]
        public void Cursor_scale_defaults_to_max_is_saved_and_bad_values_are_safe()
        {
            var mem = new MemoryStore();
            mem.SetInt(GameSettings.CursorStyleKey, 0);
            mem.SetInt(GameSettings.CursorColorKey, 2);
            mem.SetInt(GameSettings.CursorKey, 0);
            var s = new GameSettings(mem);
            Assert.That(s.CursorScale, Is.EqualTo(GameSettings.DefaultCursorScale).And.EqualTo(0), "保存されていなければ既定（最大）");
            Assert.That(mem.HasKey(GameSettings.CursorScaleKey), Is.False, "読んだだけでは保存しない");
            int changed = 0;
            s.Changed += () => changed++;
            s.SetCursorScale(4);
            Assert.That(changed, Is.EqualTo(1), "変えたら知らせる（カーソルにすぐ反映するため）");
            Assert.That(mem.SaveCount, Is.EqualTo(1));
            Assert.That(mem.GetInt(GameSettings.CursorScaleKey, -1), Is.EqualTo(4));
            var reloaded = new GameSettings(mem);
            Assert.That(reloaded.CursorScale, Is.EqualTo(4), "読み直しても残る");
            Assert.That(reloaded.CursorStyleIndex, Is.EqualTo(0), "ほかの設定はそのまま");
            Assert.That(reloaded.CursorColorIndex, Is.EqualTo(2));
            Assert.That(reloaded.UseGameCursor, Is.False);
            s.SetCursorScale(-5);
            Assert.That(s.CursorScale, Is.EqualTo(0), "負の値は既定");
            mem.SetInt(GameSettings.CursorScaleKey, int.MinValue);
            Assert.That(new GameSettings(mem).CursorScale, Is.EqualTo(0), "保存値が負でも既定");
            mem.SetFloat(GameSettings.CursorScaleKey, 2.5f);
            Assert.That(new GameSettings(mem).CursorScale, Is.EqualTo(0), "型が違う保存値は既定");
            mem.SetInt(GameSettings.CursorScaleKey, 99);
            Assert.That(new GameSettings(mem).CursorScale, Is.EqualTo(99), "大きすぎる値は GameConfig が最大に収める");
        }

        [Test]
        public void Legacy_cursor_size_choice_is_read_as_pixel_scale()
        {
            for (int legacy = 0; legacy < 4; legacy++)
            {
                var mem = new MemoryStore();
                mem.SetInt(GameSettings.LegacyCursorSizeKey, legacy);
                Assert.That(new GameSettings(mem).CursorScale, Is.EqualTo(legacy + 1), $"小・標準・大・特大の {legacy} 番目は {legacy + 1} 倍");
            }
            foreach (int bad in new[] { -1, 4, 99, int.MinValue })
            {
                var mem = new MemoryStore();
                mem.SetInt(GameSettings.LegacyCursorSizeKey, bad);
                Assert.That(new GameSettings(mem).CursorScale, Is.EqualTo(0), $"以前の番号 {bad} は既定");
            }
            var both = new MemoryStore();
            both.SetInt(GameSettings.LegacyCursorSizeKey, 3);
            both.SetInt(GameSettings.CursorScaleKey, 5);
            Assert.That(new GameSettings(both).CursorScale, Is.EqualTo(5), "新しい保存値があればそちら");
            var s = new GameSettings(both);
            s.SetCursorScale(6);
            Assert.That(both.HasKey(GameSettings.LegacyCursorSizeKey), Is.False, "保存し直したら以前の値は消す");
        }

        [Test]
        public void Cursor_scale_range_is_2_to_7_and_is_clamped()
        {
            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                Assert.That(cfg.CursorMinPixelScale, Is.EqualTo(2), "最小は以前の標準");
                Assert.That(cfg.CursorMaxPixelScale, Is.EqualTo(7));
                Assert.That(cfg.CursorPixelScale(0), Is.EqualTo(7), "既定は最大");
                Assert.That(cfg.CursorSizeFactor(0), Is.EqualTo(3.5f));
                for (int scale = 2; scale <= 7; scale++)
                    Assert.That(cfg.CursorSizeFactor(scale), Is.EqualTo(scale / 2f), $"{scale} 倍");
                foreach (int bad in new[] { -1, int.MinValue })
                    Assert.That(cfg.CursorPixelScale(bad), Is.EqualTo(7), $"{bad} は最大");
                Assert.That(cfg.CursorPixelScale(1), Is.EqualTo(2), "小さすぎる値は最小");
                Assert.That(cfg.CursorPixelScale(99), Is.EqualTo(7), "大きすぎる値は最大");
                Assert.That(cfg.CursorPixelScale(int.MaxValue), Is.EqualTo(7));
                cfg.cursorMinPixelScale = 9;
                Assert.That(cfg.CursorMinPixelScale, Is.EqualTo(9), "最小が最大より大きければ最小だけ");
                Assert.That(cfg.CursorMaxPixelScale, Is.EqualTo(9));
                cfg.cursorMinPixelScale = cfg.cursorMaxPixelScale = 0;
                Assert.That(cfg.CursorPixelScale(0), Is.EqualTo(1), "0 以下の範囲は 1 倍");
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void PlayerPrefs_store_round_trip()
        {
            // 本物の PlayerPrefs。テスト専用の頭文字を付け、最後に消す
            var prefix = "LineBattle.Test." + System.Guid.NewGuid().ToString("N") + ".";
            var store = new PlayerPrefsStore(prefix);
            try
            {
                var s = new GameSettings(store);
                s.SetBgmVolume(0.3f);
                s.SetSeVolume(0.7f);
                s.SetUseGameCursor(false);
                s.SetCursorColorIndex(2);
                s.SetCursorStyleIndex(1);
                s.SetCursorScale(5);
                var reloaded = new GameSettings(new PlayerPrefsStore(prefix));
                Assert.That(reloaded.CursorColorIndex, Is.EqualTo(2));
                Assert.That(reloaded.CursorStyleIndex, Is.EqualTo(1));
                Assert.That(reloaded.CursorScale, Is.EqualTo(5));
                Assert.That(reloaded.BgmVolume, Is.EqualTo(0.3f).Within(1e-6));
                Assert.That(reloaded.SeVolume, Is.EqualTo(0.7f).Within(1e-6));
                Assert.That(reloaded.UseGameCursor, Is.False);
                Assert.That(PlayerPrefs.HasKey(prefix + GameSettings.BgmKey), Is.True);
            }
            finally
            {
                foreach (var k in new[] { GameSettings.BgmKey, GameSettings.SeKey, GameSettings.CursorKey, GameSettings.CursorColorKey, GameSettings.CursorStyleKey, GameSettings.CursorScaleKey }) store.DeleteKey(k);
                PlayerPrefs.Save();
            }
            Assert.That(PlayerPrefs.HasKey(prefix + GameSettings.BgmKey), Is.False, "後片付け");
        }
    }

    public class TutorialLogicTests
    {
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(6)]
        public void Tutorial_boards_have_no_initial_match_and_chain_board_chains_twice(int colors)
        {
            Assert.That(MatchFinder.FindGroups(TutorialBoards.Practice(colors)), Is.Empty);
            var b = TutorialBoards.Chain(colors);
            Assert.That(MatchFinder.FindGroups(b), Is.Empty);
            var report = TurnResolver.Resolve(b, new[] { TutorialBoards.ChainTarget }, new GameRandom(1), new DamageRule());
            Assert.That(report.LineCleared, Is.EqualTo(1));
            Assert.That(report.ChainCount, Is.GreaterThanOrEqualTo(2), "2連鎖以上になる");
            Assert.That(b.IsFull, Is.True);
        }

        [Test]
        public void Progress_advances_to_done_and_skip_ends_immediately()
        {
            var p = new TutorialProgress(3);
            Assert.That(p.Index, Is.EqualTo(0));
            Assert.That(p.IsLastStep, Is.False);
            p.Advance();
            p.Advance();
            Assert.That(p.IsLastStep, Is.True);
            p.Advance();
            Assert.That(p.IsDone, Is.True);
            Assert.That(p.WasSkipped, Is.False);

            var q = new TutorialProgress(4);
            q.Advance();
            q.Skip();
            Assert.That(q.IsDone, Is.True);
            Assert.That(q.WasSkipped, Is.True);
            Assert.That(new TutorialProgress(0).IsDone, Is.True, "ステップが空なら最初から終わり");
        }

        [Test]
        public void Tutorial_config_has_steps_for_both_modes_with_line_and_chain_steps()
        {
            var cfg = ScriptableObject.CreateInstance<TutorialConfig>();
            foreach (var mode in new[] { GameMode.ScoreAttack, GameMode.Battle })
            {
                var steps = cfg.Steps(mode);
                Assert.That(steps.Select(s => s.action), Is.EqualTo(new[]
                    { TutorialAction.DrawLine, TutorialAction.Next, TutorialAction.TapForChain, TutorialAction.Next }));
                Assert.That(steps.All(s => !string.IsNullOrEmpty(s.message)), Is.True);
            }
            Assert.That(cfg.Steps(GameMode.Battle)[3].message, Does.Contain("敵"));
            Assert.That(cfg.Steps(GameMode.ScoreAttack)[3].message, Does.Contain("スコア"));
            Object.DestroyImmediate(cfg);
        }
    }
}
