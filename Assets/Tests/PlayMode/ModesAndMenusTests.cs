using System.Collections;
using System.IO;
using System.Linq;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    /// <summary>スコアアタック・チュートリアル・クレジット・設定と、その画面遷移。</summary>
    public class ModesAndMenusTests : PlayModeTestBase
    {
        private ScoreAttackScreen Score => _root.ScoreAttack;
        private TutorialGuide Guide => _root.TutorialGuide;

        // ------------------------------------------------------------ タイトルと戻る

        [UnityTest]
        public IEnumerator Title_has_four_entries_and_each_can_go_back()
        {
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
            foreach (var name in new[] { "Button_ScoreAttack", "Button_Battle", "Button_Credits", "Button_Settings" })
                Assert.That(_root.FindButton(name).gameObject.activeInHierarchy, Is.True, name);

            yield return Click("Button_ScoreAttack");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.DifficultySelect));
            Assert.That(_root.SelectedMode, Is.EqualTo(GameMode.ScoreAttack));
            yield return Click("Button_DifficultyBack");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));

            yield return Click("Button_Battle");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.DifficultySelect));
            Assert.That(_root.SelectedMode, Is.EqualTo(GameMode.Battle));
            yield return Click("Button_DifficultyBack");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));

            yield return Click("Button_Credits");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Credits));
            yield return Click("Button_CreditsBack");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));

            yield return Click("Button_Settings");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Settings));
            yield return Click("Button_SettingsBack");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
        }

        // ------------------------------------------------------------ チュートリアルの確認

        [UnityTest]
        public IEnumerator Tutorial_confirm_is_shown_every_time_a_mode_starts(
            [Values(GameMode.ScoreAttack, GameMode.Battle)] GameMode mode)
        {
            for (int i = 0; i < 3; i++)
            {
                yield return OpenConfirm(mode, Difficulty.Normal);
                Assert.That(_root.FindButton("Button_TutorialYes").gameObject.activeInHierarchy, Is.True);
                Assert.That(_root.FindButton("Button_TutorialNo").gameObject.activeInHierarchy, Is.True);
                yield return Click("Button_TutorialNo");
                Assert.That(_root.Current, Is.EqualTo(mode == GameMode.Battle ? ScreenId.Battle : ScreenId.ScoreAttack), "「しない」で直接本編");
                Assert.That(Play.IsTutorial, Is.False);
                _root.ShowTitle();
                yield return null;
            }

            // リザルトのリトライでも出る
            yield return OpenConfirm(mode, Difficulty.Easy);
            yield return Click("Button_TutorialNo");
            if (mode == GameMode.Battle) _root.ShowResult(false);
            else _root.ShowScoreResult(0);
            yield return null;
            yield return Click("Button_Retry");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.TutorialConfirm));
            Assert.That(_root.SelectedMode, Is.EqualTo(mode));
            Assert.That(_root.LastDifficulty, Is.EqualTo(Difficulty.Easy));
        }

        // ------------------------------------------------------------ チュートリアル

        [UnityTest]
        public IEnumerator Tutorial_walks_through_steps_by_playing_then_starts_main_mode(
            [Values(GameMode.ScoreAttack, GameMode.Battle)] GameMode mode)
        {
            yield return OpenConfirm(mode, Difficulty.Easy);
            yield return Click("Button_TutorialYes");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Tutorial));
            Assert.That(Play.IsTutorial, Is.True);
            Assert.That(Play is BattleScreen, Is.EqualTo(mode == GameMode.Battle), "そのモードの画面で練習する");
            var steps = _root.Tutorial.Steps(mode);

            // 1. 線を引く（練習用の決まった盤面）
            Assert.That(Guide.Progress.Index, Is.EqualTo(0));
            Assert.That(Guide.MessageLabel, Is.EqualTo(steps[0].message));
            Assert.That(Guide.NextButtonVisible, Is.False, "線を引くまで進めない");
            Assert.That(Play.PuzzleBoard.ToString(), Is.EqualTo(TutorialBoards.Practice(4).ToString()));
            var target = PointerDown(S(0.5f, 3.5f));
            Drag(target, S(6.5f, 3.5f));
            PointerUp(target, S(6.5f, 3.5f));
            yield return WaitTurnEnd();

            // 2. 「次へ」で進む説明（盤面は触れない）
            Assert.That(Guide.Progress.Index, Is.EqualTo(1));
            Assert.That(Guide.MessageLabel, Is.EqualTo(steps[1].message));
            Assert.That(Guide.NextButtonVisible, Is.True);
            Assert.That(Play.AcceptsInput, Is.False, "説明の間は線を引けない");
            yield return Click("Button_TutorialNext");

            // 3. 連鎖：光っているマスだけ受け付ける
            Assert.That(Guide.Progress.Index, Is.EqualTo(2));
            Assert.That(Play.PreviewedCells, Is.EqualTo(new[] { TutorialBoards.ChainTarget }), "押すマスが光っている");
            int turns = Play.TurnsPlayed;
            target = PointerDown(S(3.5f, 5.5f));
            Drag(target, S(6.5f, 5.5f));
            PointerUp(target, S(6.5f, 5.5f));
            yield return null;
            Assert.That(Play.TurnsPlayed, Is.EqualTo(turns), "ほかの線は取り消し（ターンは進まない）");
            Assert.That(Guide.Progress.Index, Is.EqualTo(2));
            yield return Tap(TutorialBoards.ChainTarget.Col, TutorialBoards.ChainTarget.Row);
            int chains = mode == GameMode.Battle ? Battle.LastOutcome.Puzzle.ChainCount : Score.LastOutcome.Puzzle.ChainCount;
            Assert.That(chains, Is.GreaterThanOrEqualTo(2), "決まった盤面なので必ず連鎖する");

            // 4. モードの目的 →「はじめる」で本編
            Assert.That(Guide.Progress.Index, Is.EqualTo(3));
            Assert.That(Guide.MessageLabel, Is.EqualTo(steps[3].message));
            Assert.That(((Image)_root.FindButton("Button_TutorialNext").targetGraphic).sprite, Is.SameAs(_root.Skin.tutorialStartButton.normal), "「はじめる」の画像");
            yield return Click("Button_TutorialNext");
            Assert.That(_root.Current, Is.EqualTo(mode == GameMode.Battle ? ScreenId.Battle : ScreenId.ScoreAttack));
            Assert.That(Play.IsTutorial, Is.False);
            Assert.That(Play.TurnsPlayed, Is.EqualTo(0), "本編は最初から");
            Assert.That(Play.Difficulty, Is.EqualTo(Difficulty.Easy));
            Assert.That(_root.TutorialGuide, Is.Null);
            if (mode == GameMode.ScoreAttack)
            {
                Assert.That(Score.TurnsLabel, Is.EqualTo($"残り {_config.scoreAttackTurns} 本"));
                Assert.That(_store.HasKey(HighScoreStore.Key(Difficulty.Easy)), Is.False, "チュートリアルのスコアは記録しない");
            }
            else
            {
                Assert.That(Battle.EnemyNameLabel, Is.EqualTo("ちょうちん"));
                Assert.That(Battle.PlayerHpLabel, Is.EqualTo($"HP {_config.playerMaxHp} / {_config.playerMaxHp}"));
            }
        }

        [UnityTest]
        public IEnumerator Skipping_tutorial_midway_starts_main_mode(
            [Values(GameMode.ScoreAttack, GameMode.Battle)] GameMode mode)
        {
            yield return OpenConfirm(mode, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            yield return Tap(3, 3); // 1ステップ目を終わらせて途中まで進める
            Assert.That(Guide.Progress.Index, Is.EqualTo(1));
            var guide = Guide;
            yield return Click("Button_TutorialSkip");
            Assert.That(guide.Progress.WasSkipped, Is.True);
            Assert.That(_root.Current, Is.EqualTo(mode == GameMode.Battle ? ScreenId.Battle : ScreenId.ScoreAttack));
            Assert.That(Play.IsTutorial, Is.False);
            Assert.That(Play.TurnsPlayed, Is.EqualTo(0));
            Assert.That(Play.AcceptsInput, Is.True);
        }

        [UnityTest]
        public IEnumerator Tutorial_text_edited_in_config_is_shown()
        {
            var cfg = ScriptableObject.CreateInstance<TutorialConfig>();
            _disposables.Add(cfg);
            cfg.scoreAttackSteps = new[] { new TutorialStep(TutorialAction.Next, "書き換えた案内文") };
            _root.Tutorial = cfg;
            yield return OpenConfirm(GameMode.ScoreAttack, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            Assert.That(Guide.MessageLabel, Is.EqualTo("書き換えた案内文"));
            yield return Click("Button_TutorialNext");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.ScoreAttack));
        }

        // ------------------------------------------------------------ スコアアタック

        private IEnumerator PlayScoreAttackToEnd()
        {
            for (int i = 0; i < _config.scoreAttackTurns; i++)
            {
                Assert.That(_root.Current, Is.EqualTo(ScreenId.ScoreAttack));
                yield return Tap(3, 3);
            }
        }

        [UnityTest]
        public IEnumerator Score_attack_full_play_saves_high_score_per_difficulty_and_shows_it_next_time()
        {
            _config.scoreAttackTurns = 3;
            yield return StartScoreAttack(Difficulty.Normal);
            Assert.That(Score.TurnsLabel, Is.EqualTo("残り 3 本"));
            Assert.That(Score.ScoreLabel, Is.EqualTo("スコア 0"));
            Assert.That(Score.HighScoreLabel, Is.EqualTo("ハイスコア ―"), "未記録の初回");
            Assert.That(FindImage("ScoreZoneBackground").sprite, Is.SameAs(_root.Skin.scoreZoneBackground));
            Assert.That(FindImage("ScoreZoneBackground").enabled, Is.EqualTo(_root.Skin.scoreZoneBackground != null), "背景は Skin が空なら描かない");
            Assert.That(_root.GetComponentsInChildren<Image>(true).Any(i => i.name == "Enemy"), Is.False, "敵は出さない");

            int sum = 0;
            for (int i = 0; i < 3; i++)
            {
                yield return Tap(3, 3);
                if (_root.Current == ScreenId.ScoreAttack)
                {
                    sum = Score.Session.Score;
                    Assert.That(Score.TurnsLabel, Is.EqualTo($"残り {2 - i} 本"));
                    Assert.That(Score.ScoreLabel, Is.EqualTo($"スコア {sum}"));
                }
            }
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result), "決められた本数を引いたらリザルト");
            var first = _root.LastScoreResult;
            Assert.That(first.Score, Is.GreaterThan(0));
            Assert.That(first.Score, Is.GreaterThanOrEqualTo(sum));
            Assert.That(first.IsNewRecord, Is.True, "初回は必ずハイスコア更新");
            Assert.That(FindText("ResultText").text, Is.EqualTo($"スコア {first.Score}"));
            AssertResultImage("ResultSubImage", "ResultSubText", _root.Skin.resultNewRecord);
            Assert.That(_store.GetInt(HighScoreStore.Key(Difficulty.Normal), -1), Is.EqualTo(first.Score));
            Assert.That(_store.HasKey(HighScoreStore.Key(Difficulty.Easy)), Is.False, "ほかの難易度には入れない");

            // 次回：同じ乱数・同じ操作なので同点 → 更新しない
            yield return Click("Button_Retry");
            yield return Click("Button_TutorialNo");
            Assert.That(Score.HighScoreLabel, Is.EqualTo($"ハイスコア {first.Score}"), "次回プレイ時に表示される");
            yield return PlayScoreAttackToEnd();
            Assert.That(_root.LastScoreResult.Score, Is.EqualTo(first.Score));
            Assert.That(_root.LastScoreResult.IsNewRecord, Is.False, "同点は更新しない");
            Assert.That(FindText("ResultSubText").text, Is.EqualTo($"ハイスコア {first.Score}"));

            // 別の難易度は別の記録（未記録から）
            yield return Click("Button_Title");
            yield return StartScoreAttack(Difficulty.Easy);
            Assert.That(Score.HighScoreLabel, Is.EqualTo("ハイスコア ―"));
            _root.ShowTitle();
            yield return null;

            // アプリを再起動しても残っている（同じ保存先でシーンを読み直す）
            yield return LoadMain();
            _config.scoreAttackTurns = 3;
            yield return StartScoreAttack(Difficulty.Normal);
            Assert.That(Score.HighScoreLabel, Is.EqualTo($"ハイスコア {first.Score}"));
        }

        [UnityTest]
        public IEnumerator Difficulty_select_has_three_difficulties_with_scores_beside_the_buttons(
            [Values(GameMode.ScoreAttack, GameMode.Battle)] GameMode mode)
        {
            yield return Click(mode == GameMode.Battle ? "Button_Battle" : "Button_ScoreAttack");
            var buttons = GameObject.Find("DifficultySelectScreen").GetComponentsInChildren<Button>();
            Assert.That(buttons.Select(b => b.name), Is.EqualTo(new[] { "Button_Easy", "Button_Normal", "Button_Hard", "Button_DifficultyBack" }));
            Assert.That(buttons.Select(b => ((Image)b.targetGraphic).sprite),
                Is.EqualTo(new[] { _root.Skin.easyButton.normal, _root.Skin.normalButton.normal, _root.Skin.hardButton.normal, _root.Skin.backButton.normal }));
            Assert.That(_root.Skin.hardButton.normal.name, Is.EqualTo("hard_normal"));
            Assert.That(_root.Skin.hardButton.pressed.name, Is.EqualTo("hard_pressed"));
            Assert.That(buttons.Select(b => b.transform.position.y), Is.Ordered.Descending, "上から かんたん・ふつう・むずかしい・戻る");
            foreach (var d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
            {
                var button = _root.FindButton(DifficultyButton(d)).transform.position;
                Assert.That(FindImage("HighScorePlate_" + d).transform.position.y, Is.EqualTo(button.y).Within(0.01f), d + " の札はボタンの横");
                Assert.That(FindText("HighScore_" + d).transform.position.y, Is.EqualTo(button.y).Within(0.01f), d + " のハイスコアはボタンの横");
            }
        }

        [UnityTest]
        public IEnumerator Every_difficulty_can_be_played_to_the_result(
            [Values(GameMode.ScoreAttack, GameMode.Battle)] GameMode mode,
            [Values(Difficulty.Easy, Difficulty.Normal, Difficulty.Hard)] Difficulty d)
        {
            if (mode == GameMode.Battle) yield return StartBattle(d);
            else yield return StartScoreAttack(d);
            var playing = _root.Current;
            int lines = 0;
            for (; _root.Current == playing && lines < 100; lines++)
            {
                var target = PointerDown(S(0.5f, lines % 7 + 0.5f));
                PointerUp(target, S(6.5f, (lines * 3 + 2) % 7 + 0.5f));
                yield return WaitTurnEnd();
            }
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(_root.LastDifficulty, Is.EqualTo(d));
            Assert.That(_root.LastStats.Turns, Is.EqualTo(lines));
            if (mode == GameMode.ScoreAttack)
            {
                Assert.That(lines, Is.EqualTo(_config.scoreAttackTurns));
                Assert.That(_store.GetInt(HighScoreStore.Key(d), -1), Is.EqualTo(_root.LastScoreResult.Score));
            }
            yield return Click("Button_Retry");
            yield return Click("Button_TutorialNo");
            Assert.That(_root.Current, Is.EqualTo(playing));
            Assert.That(Play.Difficulty, Is.EqualTo(d), "リトライは同じ難易度");
        }

        [UnityTest]
        public IEnumerator Saved_hard_high_score_from_before_is_shown_and_kept_separately()
        {
            _store.SetInt("HighScore.Easy", 111);
            _store.SetInt("HighScore.Normal", 222);
            _store.SetInt("HighScore.Hard", 333333);
            yield return LoadMain();
            _config.scoreAttackTurns = 1;

            yield return Click("Button_ScoreAttack");
            Assert.That(_root.DifficultyHighScoreLabel(Difficulty.Easy), Is.EqualTo("ハイスコア 111"));
            Assert.That(_root.DifficultyHighScoreLabel(Difficulty.Normal), Is.EqualTo("ハイスコア 222"));
            Assert.That(_root.DifficultyHighScoreLabel(Difficulty.Hard), Is.EqualTo("ハイスコア 333333"));
            yield return Click("Button_DifficultyBack");

            yield return StartScoreAttack(Difficulty.Hard);
            Assert.That(Score.HighScoreLabel, Is.EqualTo("ハイスコア 333333"));
            yield return Tap(3, 3);
            Assert.That(_root.LastScoreResult.IsNewRecord, Is.False);
            _root.ShowTitle();
            yield return null;

            _store.SetInt("HighScore.Hard", 0);
            yield return StartScoreAttack(Difficulty.Hard);
            yield return Tap(3, 3);
            Assert.That(_root.LastScoreResult.IsNewRecord, Is.True);
            Assert.That(_store.GetInt("HighScore.Hard", -1), Is.EqualTo(_root.LastScoreResult.Score));
            Assert.That(_store.GetInt("HighScore.Easy", -1), Is.EqualTo(111));
            Assert.That(_store.GetInt("HighScore.Normal", -1), Is.EqualTo(222));
            yield return Click("Button_Title");
            yield return Click("Button_ScoreAttack");
            Assert.That(_root.DifficultyHighScoreLabel(Difficulty.Hard), Is.EqualTo($"ハイスコア {_root.LastScoreResult.Score}"));
        }

        [UnityTest]
        public IEnumerator Hard_battle_uses_stronger_enemies_and_reaches_clear_and_game_over([Values(true, false)] bool win)
        {
            _config.enemies = new[] { new EnemyConfig("敵", win ? 1 : 500, 30, 1) };
            yield return StartBattle(Difficulty.Hard);
            var enemy = Battle.Session.Params.Enemies[0];
            Assert.That(enemy.MaxHp, Is.EqualTo(Mathf.RoundToInt((win ? 1 : 500) * _config.hardEnemyHpRate)));
            Assert.That(enemy.MaxHp, Is.GreaterThan(win ? 1 : 500));
            Assert.That(enemy.Attack, Is.EqualTo(Mathf.RoundToInt(30 * _config.hardEnemyAttackRate)));
            for (int lines = 0; _root.Current == ScreenId.Battle && lines < 3; lines++)
            {
                var target = PointerDown(S(0.5f, 3.5f));
                PointerUp(target, S(6.5f, 3.5f));
                yield return WaitTurnEnd();
            }
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(_root.LastDifficulty, Is.EqualTo(Difficulty.Hard));
            Assert.That(_root.LastStats.Turns, Is.EqualTo(win ? 1 : 2));
            AssertResultImage("ResultImage", "ResultText", win ? _root.Skin.resultClear : _root.Skin.resultGameOver);
            Assert.That(_store.HasKey(HighScoreStore.Key(Difficulty.Hard)), Is.False, "バトルはハイスコアに入れない");
            yield return Click("Button_Retry");
            yield return Click("Button_TutorialNo");
            Assert.That(Battle.Session.Params.ColorCount, Is.EqualTo(6), "リトライもむずかしい");
        }

        [UnityTest]
        public IEnumerator Score_attack_lower_score_keeps_previous_high_score()
        {
            _store.SetInt(HighScoreStore.Key(Difficulty.Easy), 999999);
            _config.scoreAttackTurns = 1;
            yield return StartScoreAttack(Difficulty.Easy);
            Assert.That(Score.HighScoreLabel, Is.EqualTo("ハイスコア 999999"));
            yield return Tap(0, 0);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(_root.LastScoreResult.IsNewRecord, Is.False);
            Assert.That(FindText("ResultSubText").text, Is.EqualTo("ハイスコア 999999"));
            Assert.That(_store.GetInt(HighScoreStore.Key(Difficulty.Easy), 0), Is.EqualTo(999999));
        }

        [UnityTest]
        public IEnumerator New_record_image_in_skin_replaces_text()
        {
            var tex = new Texture2D(4, 4);
            var sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            var skin = Object.Instantiate(_root.Skin);
            _disposables.AddRange(new Object[] { tex, sprite, skin });
            skin.resultNewRecord = sprite;
            _root.Skin = skin;
            // 結果画面は起動時に作るので、画像は ShowScoreResult の時に Skin から読む
            yield return StartScoreAttack(Difficulty.Normal);
            _root.ShowScoreResult(10);
            yield return null;
            var img = FindImage("ResultSubImage");
            Assert.That(img.enabled, Is.True);
            Assert.That(img.sprite, Is.SameAs(sprite));
            Assert.That(FindText("ResultSubText").text, Is.EqualTo(""));
        }

        // ------------------------------------------------------------ クレジット

        [UnityTest]
        public IEnumerator Credits_show_text_from_config_and_reflect_edits()
        {
            yield return Click("Button_Credits");
            Assert.That(_root.CreditsLabel, Is.EqualTo(_root.Credits.text), "Credits.asset の文章");
            yield return Click("Button_CreditsBack");

            var cfg = ScriptableObject.CreateInstance<CreditsConfig>();
            _disposables.Add(cfg);
            cfg.text = "企画　だれか\nプログラム　だれか\n" + string.Join("\n", Enumerable.Range(1, 60).Select(i => $"行 {i}"));
            _root.Credits = cfg;
            yield return Click("Button_Credits");
            Assert.That(_root.CreditsLabel, Is.EqualTo(cfg.text));

            // 長い文章はスクロールできる
            Canvas.ForceUpdateCanvases();
            yield return null;
            var scroll = _root.GetComponentsInChildren<ScrollRect>(true).Single();
            Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
            Assert.That(scroll.verticalNormalizedPosition, Is.EqualTo(1f).Within(1e-3), "先頭から表示");

            // 同じアセットの文章を書き換えると、次に開いた時に反映される
            yield return Click("Button_CreditsBack");
            cfg.text = "書き換えた";
            yield return Click("Button_Credits");
            Assert.That(_root.CreditsLabel, Is.EqualTo("書き換えた"));
        }

        // ------------------------------------------------------------ 設定

        [UnityTest]
        public IEnumerator Settings_are_saved_and_restored_after_reload()
        {
            yield return Click("Button_Settings");
            Assert.That(_root.CursorToggle.isOn, Is.True, "ゲーム内カーソルの既定は ON");
            Assert.That(_root.Settings.UseGameCursor, Is.True);
            Assert.That(_root.BgmSlider.value, Is.EqualTo(_config.defaultBgmVolume).Within(1e-4));
            Assert.That(_root.SeSlider.value, Is.EqualTo(_config.defaultSeVolume).Within(1e-4));
            Assert.That(FindText("BgmValue").text, Is.EqualTo("80"));

            _root.BgmSlider.value = 0.3f;
            _root.SeSlider.value = 0.55f;
            _root.CursorToggle.isOn = false;
            yield return null;
            Assert.That(FindText("BgmValue").text, Is.EqualTo("30"));
            Assert.That(FindText("SeValue").text, Is.EqualTo("55"));
            Assert.That(_root.Sound.BgmSource.volume, Is.EqualTo(0.3f).Within(1e-4), "BGM の音量に反映");
            Assert.That(_root.Sound.SeSource.volume, Is.EqualTo(0.55f).Within(1e-4), "SE の音量に反映");
            Assert.That(_root.Settings.UseGameCursor, Is.False);
            Assert.That(_store.GetFloat(GameSettings.BgmKey, -1f), Is.EqualTo(0.3f).Within(1e-4), "保存されている");
            Assert.That(_store.GetInt(GameSettings.CursorKey, -1), Is.EqualTo(0));

            // 再起動（同じ保存先でシーンを読み直す）しても残る
            yield return LoadMain();
            Assert.That(_root.Settings.BgmVolume, Is.EqualTo(0.3f).Within(1e-4));
            Assert.That(_root.Settings.SeVolume, Is.EqualTo(0.55f).Within(1e-4));
            Assert.That(_root.Settings.UseGameCursor, Is.False);
            Assert.That(_root.Sound.BgmSource.volume, Is.EqualTo(0.3f).Within(1e-4));
            yield return Click("Button_Settings");
            Assert.That(_root.BgmSlider.value, Is.EqualTo(0.3f).Within(1e-4));
            Assert.That(_root.SeSlider.value, Is.EqualTo(0.55f).Within(1e-4));
            Assert.That(_root.CursorToggle.isOn, Is.False);
        }

        // ------------------------------------------------------------ キャプチャ

        /// <summary>新しい画面を 1920x1080 で保存する（LBP_SCREENSHOT_DIR があればそこへ、無ければ Temp/）。</summary>
        [UnityTest]
        public IEnumerator Capture_new_screens()
        {
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            yield return null;
            yield return null;
            var dir = ScreenshotDir();
            _config.scoreAttackTurns = 3;

            yield return Click("Button_Credits");
            yield return SaveCapture(cam, rt, Path.Combine(dir, "credits.png"));
            yield return Click("Button_CreditsBack");
            yield return Click("Button_Settings");
            yield return SaveCapture(cam, rt, Path.Combine(dir, "settings.png"));
            yield return Click("Button_SettingsBack");

            yield return OpenConfirm(GameMode.ScoreAttack, Difficulty.Normal);
            yield return SaveCapture(cam, rt, Path.Combine(dir, "tutorial_confirm.png"));
            yield return Click("Button_TutorialYes");
            yield return SaveCapture(cam, rt, Path.Combine(dir, "tutorial_step1_draw_line.png"));
            yield return Tap(3, 3);
            yield return SaveCapture(cam, rt, Path.Combine(dir, "tutorial_step2_next.png"));
            yield return Click("Button_TutorialNext");
            yield return SaveCapture(cam, rt, Path.Combine(dir, "tutorial_step3_chain.png"));
            yield return Tap(0, 2);
            yield return SaveCapture(cam, rt, Path.Combine(dir, "tutorial_step4_goal.png"));
            yield return Click("Button_TutorialNext");

            Assert.That(_root.Current, Is.EqualTo(ScreenId.ScoreAttack));
            yield return Tap(3, 3);
            var target = PointerDown(S(0.4f, 1.3f));
            Drag(target, S(5.6f, 5.2f));
            yield return null;
            yield return SaveCapture(cam, rt, Path.Combine(dir, "score_attack_drawing_line.png"));
            PointerUp(target, S(5.6f, 5.2f));
            yield return WaitTurnEnd();
            yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            yield return SaveCapture(cam, rt, Path.Combine(dir, "score_attack_result_new_record.png"));

            yield return Click("Button_Retry");
            yield return Click("Button_TutorialNo");
            yield return SaveCapture(cam, rt, Path.Combine(dir, "score_attack_with_high_score.png"));
            _root.ShowScoreResult(0);
            yield return null;
            yield return SaveCapture(cam, rt, Path.Combine(dir, "score_attack_result.png"));

            _root.ShowTitle();
            yield return null;
            yield return OpenConfirm(GameMode.Battle, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            yield return SaveCapture(cam, rt, Path.Combine(dir, "battle_tutorial_step1.png"));

            cam.targetTexture = null;
            Object.Destroy(rt);
        }
    }
}
