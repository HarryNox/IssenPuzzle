using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    /// <summary>ゲーム内カーソル・Esc 終了・一時停止・音の鳴らし所・演出中の入力・リザルト・ハイスコア・表示モード。</summary>
    public class CompletionTests : PlayModeTestBase
    {
        private ScoreAttackScreen Score => _root.ScoreAttack;

        private Sprite NewSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            _disposables.Add(tex);
            _disposables.Add(sprite);
            return sprite;
        }

        private SkinConfig CloneSkin()
        {
            var skin = Object.Instantiate(_root.Skin);
            _disposables.Add(skin);
            return skin;
        }

        // ------------------------------------------------------------ ゲーム内カーソル

        [UnityTest]
        public IEnumerator Game_cursor_hides_os_cursor_and_draws_image_at_mouse_with_hotspot_and_pressed_image()
        {
            var gc = _root.GameCursor;
            Assert.That(gc.Enabled, Is.True, "設定の既定は ON");
            var blank = CloneSkin();
            blank.cursorStyles = new[] { new CursorStyle() };
            _root.Skin = blank;
            Assert.That(gc.IsApplied, Is.False, "種類の画像が空なら OS のカーソルのまま");
            Assert.That(gc.Image.gameObject.activeSelf, Is.False);

            var normal = NewSprite(32, 32);
            var pressed = NewSprite(32, 32);
            var skin = CloneSkin();
            var style = new CursorStyle { outline = normal, outlinePressed = pressed, hotspot = new Vector2(8, 4) };
            skin.cursorStyles = new[] { style };
            var mouse = new Vector2(300, 200);
            bool down = false;
            gc.PointerPosition = () => mouse;
            gc.PointerPressed = () => down;
            _root.Skin = skin;

            Assert.That(gc.IsApplied, Is.True, "ON で画像があれば使う（差し替えたらすぐ）");
            Assert.That(Cursor.visible, Is.False, "OS のカーソルを隠す");
            yield return null;
            Assert.That(gc.Image.gameObject.activeInHierarchy, Is.True);
            Assert.That(gc.Image.sprite, Is.SameAs(normal));
            Assert.That(gc.Canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay), "最前面の Overlay キャンバス");
            Assert.That(gc.Canvas.sortingOrder, Is.EqualTo(GameCursor.SortingOrder));
            Assert.That(gc.Canvas.sortingOrder, Is.GreaterThan(_root.Canvas.sortingOrder));
            Assert.That(gc.Image.raycastTarget, Is.False, "カーソルがクリックを奪わない");
            Assert.That(gc.Canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(gc.Image.rectTransform.anchorMin, Is.EqualTo(Vector2.zero), "キャンバスの左下（= 画面の左下）基準");
            var hot = gc.HotspotScreenPosition;
            Assert.That(Vector2.Distance(hot, mouse), Is.LessThan(0.5f), $"ホットスポットがマウスの位置 {hot} vs {mouse}");

            // マウスを動かすと付いてくる
            mouse = new Vector2(700, 450);
            yield return null;
            Assert.That(Vector2.Distance(gc.HotspotScreenPosition, mouse), Is.LessThan(0.5f));

            // 押している間は押下中の画像
            down = true;
            yield return null;
            Assert.That(gc.Image.sprite, Is.SameAs(pressed));
            Assert.That(gc.ShowingPressed, Is.True);
            down = false;
            yield return null;
            Assert.That(gc.Image.sprite, Is.SameAs(normal));

            // 表示の大きさを変えても、ホットスポットはマウスの位置のまま
            style.size = new Vector2(64, 64);
            yield return null;
            Assert.That(Vector2.Distance(gc.HotspotScreenPosition, mouse), Is.LessThan(0.5f));

            // 押下中の画像が空なら、押しても通常の画像
            style.outlinePressed = null;
            down = true;
            yield return null;
            Assert.That(gc.Image.sprite, Is.SameAs(normal));
            down = false;

            // 設定を OFF にするとすぐ OS のカーソルに戻る（フレームを待たない）
            yield return Click("Button_Settings");
            _root.CursorToggle.isOn = false;
            Assert.That(gc.IsApplied, Is.False);
            Assert.That(Cursor.visible, Is.True, "OS のカーソルを戻す");
            Assert.That(gc.Image.gameObject.activeSelf, Is.False);
            _root.CursorToggle.isOn = true;
            Assert.That(gc.IsApplied, Is.True, "ON に戻すとすぐ使う");
            Assert.That(Cursor.visible, Is.False);

            // どの画面でも出ている（プレイ中・一時停止中）
            yield return Click("Button_SettingsBack");
            yield return StartScoreAttack(Difficulty.Normal);
            yield return null;
            Assert.That(gc.Image.gameObject.activeInHierarchy, Is.True);
            yield return Click("Button_Pause");
            yield return null;
            Assert.That(gc.Image.gameObject.activeInHierarchy, Is.True);
            _root.ShowTitle();

            // スロットが空になれば OS のカーソル
            var empty = CloneSkin();
            empty.cursorStyles = new[] { new CursorStyle() };
            _root.Skin = empty;
            Assert.That(gc.IsApplied, Is.False);
            Assert.That(Cursor.visible, Is.True);
            yield return null;
        }

        // ------------------------------------------------------------ サークル共通の GameQuitHandler（Esc の振り分けは EscapeKeyTests）

        [UnityTest]
        public IEnumerator Game_quit_handler_is_installed()
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("GameQuitHandler", false))
                .FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, "GameQuitHandler がプロジェクトに入っている");
            Assert.That(Object.FindAnyObjectByType(type), Is.Not.Null, "シーンに置かなくても起動時に作られている");
            Assert.That(type.GetMethod("QuitGame", BindingFlags.Public | BindingFlags.Static), Is.Not.Null);
            yield return null;
        }

        // ------------------------------------------------------------ 一時停止

        [UnityTest]
        public IEnumerator Pause_resume_retry_title_and_settings_from_play([Values(GameMode.ScoreAttack, GameMode.Battle)] GameMode mode)
        {
            if (mode == GameMode.Battle) yield return StartBattle(Difficulty.Normal);
            else yield return StartScoreAttack(Difficulty.Normal);
            var play = Play;
            var playScreen = _root.Current;
            Assert.That(_root.FindButton("Button_Pause").gameObject.activeInHierarchy, Is.True, "プレイ中はポーズのボタンがある");

            // ボタンで一時停止 → 再開
            yield return Click("Button_Pause");
            Assert.That(_root.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f), "時間ごと止める");
            Assert.That(play.AcceptsInput, Is.False, "一時停止中は線を引けない");
            Assert.That(play.GetComponent<CanvasGroup>().alpha, Is.EqualTo(0f), "盤面は隠す");
            foreach (var n in new[] { "Button_PauseResume", "Button_PauseRetry", "Button_PauseSettings", "Button_PauseTitle" })
                Assert.That(_root.FindButton(n).gameObject.activeInHierarchy, Is.True, n);
            Assert.That(FindImage("PauseBackground").sprite, Is.SameAs(_root.Skin.pauseBackground));
            Assert.That(FindImage("PauseBackground").enabled, Is.EqualTo(_root.Skin.pauseBackground != null), "背景は Skin が空なら描かない");
            Assert.That(FindImage("PausePanel").sprite, Is.SameAs(_root.Skin.pausePanel));
            Assert.That(FindImage("PausePanel").enabled, Is.EqualTo(_root.Skin.pausePanel != null), "パネルも Skin が空なら描かない");
            yield return Click("Button_PauseResume");
            Assert.That(_root.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(play.AcceptsInput, Is.True);
            Assert.That(play.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));

            // P キーで一時停止 → もう一度で再開
            yield return PressPauseKey();
            Assert.That(_root.IsPaused, Is.True, "P キーで一時停止");
            yield return PressPauseKey();
            Assert.That(_root.IsPaused, Is.False, "もう一度 P で再開");

            // 一時停止から設定 → 戻ると一時停止に戻る（プレイはそのまま）
            yield return Click("Button_Pause");
            yield return Click("Button_PauseSettings");
            Assert.That(_root.IsPauseSettingsOpen, Is.True);
            Assert.That(_root.BgmSlider.gameObject.activeInHierarchy, Is.True, "設定が開く");
            _root.BgmSlider.value = 0.25f;
            Assert.That(_store.GetFloat(GameSettings.BgmKey, -1f), Is.EqualTo(0.25f).Within(1e-4), "変えた値は保存される");
            yield return PressPauseKey();
            Assert.That(_root.IsPauseSettingsOpen, Is.True, "設定を開いている間は P で閉じない");
            yield return Click("Button_SettingsBack");
            Assert.That(_root.IsPaused, Is.True, "一時停止に戻る");
            Assert.That(_root.IsPauseSettingsOpen, Is.False);
            Assert.That(_root.Current, Is.EqualTo(playScreen));
            Assert.That(Play, Is.SameAs(play), "プレイは続いている");
            Assert.That(_root.FindButton("Button_PauseResume").gameObject.activeInHierarchy, Is.True);
            yield return Click("Button_PauseResume");

            // 再開後もそのまま遊べる
            yield return Tap(3, 3);
            Assert.That(play.TurnsPlayed, Is.EqualTo(1));

            // 一時停止からリトライ → 同じモード・難易度でチュートリアルの確認から
            yield return Click("Button_Pause");
            yield return Click("Button_PauseRetry");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.TutorialConfirm));
            Assert.That(_root.SelectedMode, Is.EqualTo(mode));
            Assert.That(_root.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return Click("Button_TutorialNo");
            Assert.That(_root.Current, Is.EqualTo(playScreen));
            Assert.That(Play.TurnsPlayed, Is.EqualTo(0), "最初から");

            // 一時停止からタイトルへ
            yield return Click("Button_Pause");
            yield return Click("Button_PauseTitle");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
            Assert.That(_root.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(Play, Is.Null);

            // プレイ中以外では一時停止しない
            yield return PressPauseKey();
            Assert.That(_root.IsPaused, Is.False);
        }

        [UnityTest]
        public IEnumerator Pause_works_in_tutorial()
        {
            yield return OpenConfirm(GameMode.ScoreAttack, Difficulty.Easy);
            yield return Click("Button_TutorialYes");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Tutorial));
            yield return Click("Button_Pause");
            Assert.That(_root.IsPaused, Is.True);
            Assert.That(Play.AcceptsInput, Is.False);
            yield return Click("Button_PauseResume");
            Assert.That(Play.AcceptsInput, Is.True, "チュートリアルの線を引くステップに戻る");
            Assert.That(_root.TutorialGuide.Progress.Index, Is.EqualTo(0));
            yield return Click("Button_Pause");
            yield return Click("Button_PauseTitle");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
        }

        [UnityTest]
        public IEnumerator Pause_during_animation_freezes_it_and_resume_finishes_with_logic_result()
        {
            _config.SetAllAnimationTimes(0.15f);
            _config.enemies[0].maxHp = 500;
            yield return StartBattle(Difficulty.Normal);
            LoadMultiChainBoard();
            var p = S(0.5f, 2.5f);
            var target = PointerDown(p);
            PointerUp(target, p);
            yield return null;
            yield return null;
            Assert.That(Battle.IsBusy, Is.True, "演出中");

            yield return Click("Button_Pause");
            var frozen = Battle.ShownBoard;
            var cell = Battle.BoardRect.Find("Cells/Cell_0_2");
            var scale = cell.localScale;
            float until = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That(Battle.IsBusy, Is.True, "一時停止中は演出が進まない");
            Assert.That(Battle.ShownBoard, Is.EqualTo(frozen));
            Assert.That(cell.localScale, Is.EqualTo(scale));

            yield return Click("Button_PauseResume");
            yield return WaitTurnEnd();
            Assert.That(Battle.ShownBoard, Is.EqualTo(Battle.Session.Board.Snapshot()), "再開すると最後まで進み、表示はロジックの盤面と一致");
            Assert.That(Battle.ViewIsSettled, Is.True);
            Assert.That(Battle.EnemyHpLabel, Is.EqualTo($"HP {Battle.Session.State.EnemyHp} / 500"));
        }

        private IEnumerator PressPauseKey()
        {
            _root.PauseKeyPressed = () => true;
            yield return null;
            _root.PauseKeyPressed = () => false;
            yield return null;
        }

        // ------------------------------------------------------------ 演出中の入力と、演出後の表示

        [UnityTest]
        public IEnumerator Input_is_ignored_during_battle_animation_and_view_matches_logic_after()
        {
            _config.SetAllAnimationTimes(0.08f);
            _config.enemies[0].maxHp = 500;
            _config.enemies[0].attackInterval = 1;
            yield return StartBattle(Difficulty.Normal);
            LoadMultiChainBoard();

            var p = S(0.5f, 2.5f);
            var target = PointerDown(p);
            PointerUp(target, p);
            Assert.That(Battle.IsBusy, Is.True);
            var state = Battle.Session.State;
            int enemyHpAfterLogic = state.EnemyHp;
            int playerHpAfterLogic = state.PlayerHp;
            var boardAfterLogic = Battle.Session.Board.Snapshot();

            bool sawChain = false, sawMovingBlocks = false;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Battle.IsBusy && Time.realtimeSinceStartup < deadline)
            {
                // 演出中に線を引こうとしても受け付けない
                var t2 = PointerDown(S(3.5f, 3.5f));
                Drag(t2, S(6.5f, 3.5f));
                Assert.That(Battle.IsDragging, Is.False, "演出中は線を引き始めない");
                PointerUp(t2, S(6.5f, 3.5f));
                Assert.That(Battle.TurnsPlayed, Is.EqualTo(1), "演出中はターンが進まない");
                if (Battle.ChainLabel.Contains("連鎖")) sawChain = true;
                if (!Battle.ViewIsSettled) sawMovingBlocks = true;
                yield return null;
            }
            Assert.That(Battle.IsBusy, Is.False);
            Assert.That(sawChain, Is.True, "連鎖数を表示した");
            Assert.That(sawMovingBlocks, Is.True, "消える・落ちる演出があった");

            Assert.That(Battle.Session.Board.Snapshot(), Is.EqualTo(boardAfterLogic), "演出中の入力でロジックは変わっていない");
            Assert.That(Battle.ShownBoard, Is.EqualTo(boardAfterLogic), "表示の盤面 = ロジックの盤面");
            Assert.That(Battle.ViewIsSettled, Is.True, "全ブロックが自分のマスに元の大きさで");
            Assert.That(Battle.EnemyHpLabel, Is.EqualTo($"HP {enemyHpAfterLogic} / 500"));
            Assert.That(Battle.PlayerHpLabel, Is.EqualTo($"HP {playerHpAfterLogic} / {state.PlayerMaxHp}"));
            Assert.That(playerHpAfterLogic, Is.LessThan(state.PlayerMaxHp), "敵の攻撃も演出の中で済んでいる");
            Assert.That(Battle.AcceptsInput, Is.True, "演出が終われば受け付ける");
        }

        [UnityTest]
        public IEnumerator Input_is_ignored_during_score_attack_animation_and_score_matches_logic_after()
        {
            _config.SetAllAnimationTimes(0.08f);
            _config.scoreAttackTurns = 5;
            yield return StartScoreAttack(Difficulty.Normal);
            Play.LoadBoard(TutorialBoards.Chain(Play.PuzzleBoard.ColorCount));
            var c = TutorialBoards.ChainTarget;
            var p = S(c.Col + 0.5f, c.Row + 0.5f);
            var target = PointerDown(p);
            PointerUp(target, p);
            Assert.That(Score.IsBusy, Is.True);
            int scoreLogic = Score.Session.Score;
            bool sawGain = false;
            while (Score.IsBusy)
            {
                var t2 = PointerDown(S(3.5f, 3.5f));
                PointerUp(t2, S(3.5f, 3.5f));
                Assert.That(Score.Session.TurnsPlayed, Is.EqualTo(1), "演出中は次の線を受け付けない");
                if (FindText("GainText").text == $"+{Score.LastOutcome.Gained}") sawGain = true;
                yield return null;
            }
            Assert.That(sawGain, Is.True, "獲得スコアを表示した");
            Assert.That(Score.LastOutcome.Puzzle.ChainCount, Is.GreaterThanOrEqualTo(2));
            Assert.That(Score.ShownBoard, Is.EqualTo(Score.Session.Board.Snapshot()));
            Assert.That(Score.ViewIsSettled, Is.True);
            Assert.That(Score.ScoreLabel, Is.EqualTo($"スコア {scoreLogic}"));
            Assert.That(Score.TurnsLabel, Is.EqualTo("残り 4 本"));
        }

        // ------------------------------------------------------------ 音の鳴らし所

        private static readonly Dictionary<SoundCue, string> SeFields = new Dictionary<SoundCue, string>
        {
            { SoundCue.Button, "buttonSe" }, { SoundCue.LineClear, "lineClearSe" }, { SoundCue.Chain, "chainSe" },
            { SoundCue.LineStart, "lineStartSe" }, { SoundCue.PlayerAttack, "playerAttackSe" }, { SoundCue.EnemyHit, "enemyHitSe" },
            { SoundCue.EnemyAttack, "enemyAttackSe" }, { SoundCue.PlayerDamaged, "playerDamagedSe" },
            { SoundCue.EnemyDefeated, "enemyDefeatedSe" }, { SoundCue.Clear, "clearSe" }, { SoundCue.GameOver, "gameOverSe" },
            { SoundCue.ScoreGain, "scoreGainSe" }, { SoundCue.TurnsLow, "turnsLowSe" }, { SoundCue.HpLow, "hpLowSe" },
            { SoundCue.ScoreFinish, "scoreFinishSe" }, { SoundCue.NewRecord, "newRecordSe" },
            { SoundCue.Pause, "pauseSe" }, { SoundCue.Resume, "resumeSe" }, { SoundCue.Special, "specialSe" },
        };

        private static readonly Dictionary<BgmCue, string> BgmFields = new Dictionary<BgmCue, string>
        {
            { BgmCue.Title, "titleBgm" }, { BgmCue.Battle, "battleBgm" }, { BgmCue.ScoreAttack, "scoreAttackBgm" },
            { BgmCue.Result, "resultBgm" }, { BgmCue.Tutorial, "tutorialBgm" }, { BgmCue.Credits, "creditsBgm" },
            { BgmCue.ResultClear, "resultClearBgm" }, { BgmCue.ResultGameOver, "resultGameOverBgm" },
            { BgmCue.ScoreResult, "scoreResultBgm" }, { BgmCue.BattleBoss, "battleBossBgm" },
            { BgmCue.ScoreAttackFinale, "scoreAttackFinaleBgm" },
        };

        /// <summary>全スロットに別々のダミー音源を入れた SoundConfig。</summary>
        private SoundConfig DummySounds()
        {
            var cfg = ScriptableObject.CreateInstance<SoundConfig>();
            _disposables.Add(cfg);
            foreach (var f in typeof(SoundConfig).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.FieldType != typeof(AudioClip)) continue;
                var clip = AudioClip.Create(f.Name, 441, 1, 44100, false);
                _disposables.Add(clip);
                f.SetValue(cfg, clip);
            }
            return cfg;
        }

        private static AudioClip Field(SoundConfig cfg, string name) =>
            (AudioClip)typeof(SoundConfig).GetField(name).GetValue(cfg);

        [UnityTest]
        public IEnumerator Every_sound_slot_is_mapped_to_a_cue()
        {
            yield return null;
            var clipFields = typeof(SoundConfig).GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Where(f => f.FieldType == typeof(AudioClip)).Select(f => f.Name).ToList();
            Assert.That(SeFields.Values.Concat(BgmFields.Values), Is.EquivalentTo(clipFields), "Sound.asset のスロットはすべてどこかで鳴る");
            Assert.That(SeFields.Keys, Is.EquivalentTo(Enum.GetValues(typeof(SoundCue)).Cast<SoundCue>()));
            Assert.That(BgmFields.Keys, Is.EquivalentTo(Enum.GetValues(typeof(BgmCue)).Cast<BgmCue>().Where(c => c != BgmCue.None)));
        }

        [UnityTest]
        public IEnumerator Every_se_and_bgm_slot_is_requested_at_its_moment()
        {
            var cfg = DummySounds();
            _root.SoundConfig = cfg;
            var se = new List<(SoundCue cue, AudioClip clip)>();
            var bgm = new List<(BgmCue cue, AudioClip clip)>();
            _root.Sound.SeRequested += (c, a) => se.Add((c, a));
            _root.Sound.BgmRequested += (c, a) => bgm.Add((c, a));

            void ExpectSe(SoundCue cue, string when)
            {
                Assert.That(se.Any(x => x.cue == cue), Is.True, $"{cue} が鳴る：{when}");
                Assert.That(se.Last(x => x.cue == cue).clip, Is.SameAs(Field(cfg, SeFields[cue])), $"{cue} はそのスロットの音源");
            }
            void ExpectBgm(BgmCue cue, string when)
            {
                Assert.That(bgm.Count, Is.GreaterThan(0));
                Assert.That(bgm.Last().cue, Is.EqualTo(cue), when);
                Assert.That(bgm.Last().clip, Is.SameAs(Field(cfg, BgmFields[cue])), $"{cue} はそのスロットの音源");
                Assert.That(_root.Sound.BgmSource.clip, Is.SameAs(Field(cfg, BgmFields[cue])), "BGM の AudioSource に入る");
            }

            // タイトル・クレジット
            yield return Click("Button_Credits");
            ExpectSe(SoundCue.Button, "ボタン");
            ExpectBgm(BgmCue.Credits, "クレジット");
            yield return Click("Button_CreditsBack");
            ExpectBgm(BgmCue.Title, "タイトル");

            // チュートリアル
            yield return OpenConfirm(GameMode.ScoreAttack, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            ExpectBgm(BgmCue.Tutorial, "チュートリアル");
            _root.ShowTitle();
            yield return null;

            // スコアアタック：線を引き始める・消える・連鎖・スコア・残りわずか・最後の線・ハイスコア更新・一時停止
            _config.scoreAttackTurns = 3;
            _config.fewTurnsWarning = 2;
            _config.finaleBgmTurns = 2;
            yield return StartScoreAttack(Difficulty.Normal);
            ExpectBgm(BgmCue.ScoreAttack, "スコアアタック");
            se.Clear();
            Play.LoadBoard(TutorialBoards.Chain(Play.PuzzleBoard.ColorCount));
            var target = PointerDown(S(TutorialBoards.ChainTarget.Col + 0.5f, TutorialBoards.ChainTarget.Row + 0.5f));
            ExpectSe(SoundCue.LineStart, "盤面を押した時");
            PointerUp(target, S(TutorialBoards.ChainTarget.Col + 0.5f, TutorialBoards.ChainTarget.Row + 0.5f));
            yield return WaitTurnEnd();
            ExpectSe(SoundCue.LineClear, "線で消えた");
            ExpectSe(SoundCue.Chain, "連鎖");
            ExpectSe(SoundCue.TurnsLow, "残り 2 本");
            ExpectBgm(BgmCue.ScoreAttackFinale, "残り 2 本");
            ExpectSe(SoundCue.ScoreGain, "スコアが入った");
            Assert.That(se.FindIndex(x => x.cue == SoundCue.LineClear), Is.LessThan(se.FindIndex(x => x.cue == SoundCue.Chain)), "線で消えた後に連鎖");
            Assert.That(se.FindIndex(x => x.cue == SoundCue.Chain), Is.LessThan(se.FindIndex(x => x.cue == SoundCue.ScoreGain)), "消え終わってからスコア");
            yield return Click("Button_Pause");
            ExpectSe(SoundCue.Pause, "一時停止");
            yield return PressPauseKey();
            ExpectSe(SoundCue.Resume, "再開");
            yield return Tap(3, 3);
            Assert.That(se.Count(x => x.cue == SoundCue.ScoreFinish), Is.EqualTo(0), "まだ最後ではない");
            yield return Tap(3, 3);
            ExpectSe(SoundCue.ScoreFinish, "最後の線");
            Assert.That(se.Any(x => x.cue == SoundCue.Special), Is.False, "ゲージが満タンでない間は鳴らない");
            ExpectSe(SoundCue.NewRecord, "初回はハイスコア更新");
            ExpectBgm(BgmCue.ScoreResult, "スコアアタックのリザルト");
            yield return Click("Button_Title");

            // バトル（負け）：攻撃・ヒット・敵の攻撃・被ダメージ・HP わずか・ゲームオーバー
            _config.playerMaxHp = 100;
            _config.lowHpRatio = 0.3f;
            _config.enemies = new[] { new EnemyConfig("硬い敵", 99999, 40, 1), new EnemyConfig("ボス", 99999, 40, 1) };
            yield return StartBattle(Difficulty.Normal);
            ExpectBgm(BgmCue.Battle, "バトル");
            se.Clear();
            yield return Tap(3, 3);
            ExpectSe(SoundCue.PlayerAttack, "自機の攻撃");
            ExpectSe(SoundCue.EnemyHit, "攻撃が当たった");
            ExpectSe(SoundCue.EnemyAttack, "敵の攻撃");
            ExpectSe(SoundCue.PlayerDamaged, "被ダメージ");
            Assert.That(se.Any(x => x.cue == SoundCue.HpLow), Is.False, "HP 60 ではまだ鳴らない");
            yield return Tap(3, 3);
            ExpectSe(SoundCue.HpLow, "HP 20（3 割以下に下がった）");
            Assert.That(se.Count(x => x.cue == SoundCue.HpLow), Is.EqualTo(1));
            yield return Tap(3, 3);
            ExpectSe(SoundCue.GameOver, "ゲームオーバー");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            ExpectBgm(BgmCue.ResultGameOver, "ゲームオーバーのリザルト");
            yield return Click("Button_Title");

            // バトル（勝ち）：敵撃破・クリア（1 体だけなので最初からラスボス）
            _config.enemies = new[] { new EnemyConfig("弱い敵", 1, 1, 9) };
            yield return StartBattle(Difficulty.Normal);
            ExpectBgm(BgmCue.BattleBoss, "最後の敵");
            se.Clear();
            yield return Tap(3, 3);
            ExpectSe(SoundCue.EnemyDefeated, "敵を倒した");
            ExpectSe(SoundCue.Clear, "クリア");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            ExpectBgm(BgmCue.ResultClear, "クリアのリザルト");
            yield return Click("Button_Title");
            _config.specialGaugeMax = 1;
            _config.enemies = new[] { new EnemyConfig("硬い敵", 99999, 0, 9), new EnemyConfig("ボス", 99999, 0, 9) };
            yield return StartBattle(Difficulty.Normal);
            se.Clear();
            yield return Tap(3, 3);
            ExpectSe(SoundCue.Special, "必殺技のカットイン");

            // 「リザルト」スロットは、場面ごとのスロットが空の時の代わり
            cfg.resultClearBgm = null;
            _root.ShowResult(true);
            yield return null;
            Assert.That(_root.Sound.BgmSource.clip, Is.SameAs(cfg.resultBgm), "クリアの BGM が空ならリザルトの BGM");
            _root.ShowTitle();
            yield return null;
        }

        // ------------------------------------------------------------ スコアアタックのリザルトとハイスコア

        [UnityTest]
        public IEnumerator Score_attack_result_shows_score_max_chain_cleared_and_record()
        {
            _config.scoreAttackTurns = 3;
            yield return StartScoreAttack(Difficulty.Normal);
            var screen = Score;
            int cleared = 0, maxChain = 0;

            Play.LoadBoard(TutorialBoards.Chain(Play.PuzzleBoard.ColorCount));
            yield return Tap(TutorialBoards.ChainTarget.Col, TutorialBoards.ChainTarget.Row);
            for (int i = 0; i < 2; i++)
            {
                var o = screen.LastOutcome.Puzzle;
                cleared += o.TotalCleared;
                maxChain = Math.Max(maxChain, o.ChainCount);
                var target = PointerDown(S(0.5f, 0.5f + i));
                PointerUp(target, S(6.5f, 0.5f + i));
                yield return WaitTurnEnd();
            }
            var last = screen.LastOutcome.Puzzle;
            cleared += last.TotalCleared;
            maxChain = Math.Max(maxChain, last.ChainCount);

            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(maxChain, Is.GreaterThanOrEqualTo(2));
            var r = _root.LastScoreResult;
            Assert.That(FindText("ResultText").text, Is.EqualTo($"スコア {r.Score}"));
            Assert.That(_root.LastStats.MaxChain, Is.EqualTo(maxChain));
            Assert.That(_root.LastStats.TotalCleared, Is.EqualTo(cleared));
            Assert.That(_root.ResultStatsLabel, Is.EqualTo($"最大連鎖 {maxChain}　消したブロック {cleared}"));
            Assert.That(FindText("ResultStatsText").gameObject.activeInHierarchy, Is.True);
            AssertResultImage("ResultSubImage", "ResultSubText", _root.Skin.resultNewRecord);
            Assert.That(FindImage("ResultPanel").enabled, Is.EqualTo(_root.Skin.resultPanel != null), "パネルは Skin が空なら描かない");

            // 難易度選択でハイスコアを確認できる（スコアアタックの時だけ、難易度ごと）
            yield return Click("Button_Title");
            yield return Click("Button_ScoreAttack");
            Assert.That(_root.DifficultyHighScoreLabel(Difficulty.Normal), Is.EqualTo($"ハイスコア {r.Score}"));
            Assert.That(_root.DifficultyHighScoreLabel(Difficulty.Easy), Is.EqualTo("ハイスコア ―"));
            foreach (Difficulty d in Enum.GetValues(typeof(Difficulty)))
                Assert.That(_root.DifficultyHighScoreVisible(d), Is.True, d.ToString());
            yield return Click("Button_DifficultyBack");
            yield return Click("Button_Battle");
            foreach (Difficulty d in Enum.GetValues(typeof(Difficulty)))
                Assert.That(_root.DifficultyHighScoreVisible(d), Is.False, "バトルではハイスコアを出さない");
            yield return Click("Button_DifficultyBack");

            // 更新しなかった時は今のハイスコア
            _store.SetInt(HighScoreStore.Key(Difficulty.Easy), 999999);
            _config.scoreAttackTurns = 1;
            yield return StartScoreAttack(Difficulty.Easy);
            yield return Tap(0, 0);
            Assert.That(FindText("ResultSubText").text, Is.EqualTo("ハイスコア 999999"));
            Assert.That(_root.ResultStatsLabel, Is.EqualTo($"最大連鎖 {_root.LastStats.MaxChain}　消したブロック {_root.LastStats.TotalCleared}"));
            Assert.That(_root.LastStats.Turns, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Battle_result_also_shows_stats()
        {
            _config.enemies = new[] { new EnemyConfig("弱い敵", 1, 1, 9) };
            yield return StartBattle(Difficulty.Normal);
            yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            AssertResultImage("ResultImage", "ResultText", _root.Skin.resultClear);
            Assert.That(_root.LastStats.TotalCleared, Is.GreaterThanOrEqualTo(1));
            Assert.That(_root.ResultStatsLabel, Is.EqualTo($"最大連鎖 {_root.LastStats.MaxChain}　消したブロック {_root.LastStats.TotalCleared}"));
        }

        // ------------------------------------------------------------ 表示モード

        [UnityTest]
        public IEnumerator Fullscreen_setting_is_applied_and_saved()
        {
            Assert.That(_root.Settings.Fullscreen, Is.True, "既定はフルスクリーン（展示用）");
            Assert.That(_root.DisplayMode.RequestedMode, Is.EqualTo(FullScreenMode.FullScreenWindow));
            yield return Click("Button_Settings");
            Assert.That(_root.FullscreenToggle.isOn, Is.True);
            _root.FullscreenToggle.isOn = false;
            Assert.That(_root.DisplayMode.RequestedMode, Is.EqualTo(FullScreenMode.Windowed), "すぐ切り替える");
            var size = _root.DisplayMode.RequestedSize;
            Assert.That(size.x * 9, Is.EqualTo(size.y * 16), "ウィンドウは 16:9");
            Assert.That(_store.GetInt(GameSettings.FullscreenKey, -1), Is.EqualTo(0), "保存される");

            // 音量を変えても表示モードは触らない
            _root.BgmSlider.value = 0.1f;
            Assert.That(_root.DisplayMode.RequestedMode, Is.EqualTo(FullScreenMode.Windowed));

            yield return LoadMain();
            Assert.That(_root.Settings.Fullscreen, Is.False, "再起動しても残る");
            Assert.That(_root.DisplayMode.RequestedMode, Is.EqualTo(FullScreenMode.Windowed), "起動時に保存した表示モードを使う");
            yield return Click("Button_Settings");
            Assert.That(_root.FullscreenToggle.isOn, Is.False);
            _root.FullscreenToggle.isOn = true;
            Assert.That(_root.DisplayMode.RequestedMode, Is.EqualTo(FullScreenMode.FullScreenWindow));
        }
    }
}
