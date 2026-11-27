using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    /// <summary>Esc：タイトルで終了、プレイ中は「タイトル画面に戻りますか？」、ほかの画面は「戻る」と同じ。タイトルの「ESCでゲーム終了」。</summary>
    public class EscapeKeyTests : PlayModeTestBase
    {
        private int _quitCount;
        private Action _defaultQuit;

        [UnitySetUp]
        public IEnumerator SetUpQuit()
        {
            _quitCount = 0;
            _defaultQuit = _root.QuitGame;
            _root.QuitGame = () => _quitCount++;
            yield return null;
        }

        private IEnumerator PressEscape()
        {
            _root.EscapeKeyPressed = () => true;
            yield return null;
            _root.EscapeKeyPressed = () => false;
            yield return null;
        }

        private IEnumerator PressPauseKey()
        {
            _root.PauseKeyPressed = () => true;
            yield return null;
            _root.PauseKeyPressed = () => false;
            yield return null;
        }

        private static bool QuitHandlerEnabled()
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("GameQuitHandler", false))
                .First(t => t != null);
            var field = type.GetField("isEnabled", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(field, Is.Not.Null);
            return (bool)field.GetValue(null);
        }

        private GameObject ConfirmScreen => _root.Canvas.transform.Find("Stage/ReturnTitleConfirmScreen").gameObject;

        private void AssertConfirmOpen(string what)
        {
            Assert.That(_root.IsReturnTitleConfirmOpen, Is.True, what);
            Assert.That(ConfirmScreen.activeInHierarchy, Is.True, what);
            Assert.That(ConfirmScreen.transform.GetSiblingIndex(), Is.EqualTo(ConfirmScreen.transform.parent.childCount - 1), "一番手前 " + what);
            Assert.That(Time.timeScale, Is.EqualTo(0f), "時間ごと止める " + what);
            Assert.That(Play.AcceptsInput, Is.False, "線を受け付けない " + what);
            Assert.That(FindText("ReturnTitleConfirmText").text, Is.EqualTo("タイトル画面に戻りますか？"));
            Assert.That(_root.FindButton("Button_ReturnTitleYes").gameObject.activeInHierarchy, Is.True);
            Assert.That(_root.FindButton("Button_ReturnTitleNo").gameObject.activeInHierarchy, Is.True);
        }

        private void AssertConfirmClosed(string what)
        {
            Assert.That(_root.IsReturnTitleConfirmOpen, Is.False, what);
            Assert.That(ConfirmScreen.activeSelf, Is.False, what);
        }

        private IEnumerator StartPlay(ScreenId id)
        {
            if (id == ScreenId.Battle) yield return StartBattle(Difficulty.Normal);
            else if (id == ScreenId.ScoreAttack) yield return StartScoreAttack(Difficulty.Normal);
            else
            {
                yield return OpenConfirm(GameMode.ScoreAttack, Difficulty.Normal);
                yield return Click("Button_TutorialYes");
            }
            Assert.That(_root.Current, Is.EqualTo(id));
        }

        // ------------------------------------------------------------ タイトル

        [UnityTest]
        public IEnumerator Escape_on_title_quits_the_game()
        {
            Assert.That(_defaultQuit.Method.DeclaringType.Name, Is.EqualTo("GameQuitHandler"), "終了はサークル共通の GameQuitHandler.QuitGame");
            Assert.That(_defaultQuit.Method.Name, Is.EqualTo("QuitGame"));
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
            Assert.That(QuitHandlerEnabled(), Is.False, "GameQuitHandler 自身の Esc での終了は止めてある（画面ごとに振り分ける）");
            yield return PressEscape();
            Assert.That(_quitCount, Is.EqualTo(1), "タイトルで Esc → 終了");
        }

        // ------------------------------------------------------------ プレイ中以外の画面

        [UnityTest]
        public IEnumerator Escape_on_other_screens_goes_back_without_quitting()
        {
            yield return Click("Button_ScoreAttack");
            yield return PressEscape();
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title), "難易度選択 → タイトル");

            yield return Click("Button_Battle");
            yield return Click("Button_Normal");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.CharacterSelect));
            yield return PressEscape();
            Assert.That(_root.Current, Is.EqualTo(ScreenId.DifficultySelect), "キャラ選択 → 難易度選択");
            Assert.That(_root.SelectedMode, Is.EqualTo(GameMode.Battle));

            yield return Click("Button_Hard");
            yield return Click("Button_CharacterDecide");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.TutorialConfirm));
            yield return PressEscape();
            Assert.That(_root.Current, Is.EqualTo(ScreenId.CharacterSelect), "チュートリアルの確認 → キャラ選択");
            Assert.That(_root.LastDifficulty, Is.EqualTo(Difficulty.Hard));
            yield return PressEscape();
            yield return PressEscape();
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));

            yield return Click("Button_Credits");
            yield return PressEscape();
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title), "クレジット → タイトル");

            yield return Click("Button_Settings");
            yield return PressEscape();
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title), "設定 → タイトル");

            yield return StartScoreAttack(Difficulty.Normal);
            _root.ShowScoreResult(0);
            yield return null;
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            yield return PressEscape();
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title), "リザルト → タイトル");
            Assert.That(_root.IsReturnTitleConfirmOpen, Is.False);
            Assert.That(QuitHandlerEnabled(), Is.False, "タイトルに戻った直後も GameQuitHandler は同じ Esc で終了しない");

            Assert.That(_quitCount, Is.EqualTo(0), "タイトル以外では終了しない");
            yield return PressEscape();
            Assert.That(_quitCount, Is.EqualTo(1), "タイトルに戻ってからもう一度 Esc で終了");
        }

        [UnityTest]
        public IEnumerator Escape_on_tutorial_confirm_with_one_character_goes_back_to_difficulty_select()
        {
            var skin = Object.Instantiate(_root.Skin);
            _disposables.Add(skin);
            skin.characters = skin.characters.Take(1).ToArray();
            _root.Skin = skin;
            yield return OpenConfirm(GameMode.ScoreAttack, Difficulty.Easy);
            yield return PressEscape();
            Assert.That(_root.Current, Is.EqualTo(ScreenId.DifficultySelect), "キャラ選択が出ない時は難易度選択へ");
            Assert.That(_quitCount, Is.EqualTo(0));
        }

        // ------------------------------------------------------------ プレイ中

        [UnityTest]
        public IEnumerator Escape_during_play_asks_to_return_to_title(
            [Values(ScreenId.ScoreAttack, ScreenId.Battle, ScreenId.Tutorial)] ScreenId id)
        {
            yield return StartPlay(id);
            var play = Play;
            if (id != ScreenId.Tutorial)
            {
                yield return Tap(3, 3);
                Assert.That(play.TurnsPlayed, Is.EqualTo(1));
            }
            var shown = play.ShownBoard;

            yield return PressEscape();
            AssertConfirmOpen("Esc で確認が出る");
            Assert.That(_root.Current, Is.EqualTo(id), "画面はそのまま");
            Assert.That(_root.IsPaused, Is.False);

            yield return PressEscape();
            AssertConfirmClosed("もう一度 Esc で閉じる");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(Play, Is.SameAs(play), "同じプレイの続き");
            Assert.That(play.AcceptsInput, Is.True);
            Assert.That(play.ShownBoard, Is.EqualTo(shown));

            yield return PressEscape();
            yield return Click("Button_ReturnTitleNo");
            AssertConfirmClosed("「いいえ」で閉じる");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(Play, Is.SameAs(play));
            Assert.That(_root.Current, Is.EqualTo(id));
            if (id == ScreenId.Tutorial)
            {
                Assert.That(_root.TutorialGuide.Progress.Index, Is.EqualTo(0), "チュートリアルのステップもそのまま");
                yield return Tap(3, 3);
                Assert.That(_root.TutorialGuide.Progress.Index, Is.EqualTo(1), "続きから進められる");
            }
            else
            {
                yield return Tap(3, 3);
                Assert.That(play.TurnsPlayed, Is.EqualTo(2), "続きから線を引ける");
            }

            yield return PressEscape();
            yield return Click("Button_ReturnTitleYes");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title), "「はい」でタイトル");
            Assert.That(Play, Is.Null);
            AssertConfirmClosed("タイトルでは出ていない");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_root.HighScores.Get(Difficulty.Normal).HasValue, Is.False, "途中でやめたスコアは記録しない");
            Assert.That(_quitCount, Is.EqualTo(0), "プレイ中の Esc では終了しない");
        }

        [UnityTest]
        public IEnumerator Escape_during_animation_freezes_it_and_no_finishes_with_logic_result()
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

            yield return PressEscape();
            AssertConfirmOpen("演出中でも確認が出る");
            var frozen = Battle.ShownBoard;
            float until = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That(Battle.IsBusy, Is.True, "確認中は演出が進まない");
            Assert.That(Battle.ShownBoard, Is.EqualTo(frozen));

            yield return Click("Button_ReturnTitleNo");
            yield return WaitTurnEnd();
            Assert.That(Battle.ShownBoard, Is.EqualTo(Battle.Session.Board.Snapshot()), "「いいえ」で最後まで進み、表示はロジックの盤面と一致");
            Assert.That(Battle.ViewIsSettled, Is.True);
            Assert.That(Battle.EnemyHpLabel, Is.EqualTo($"HP {Battle.Session.State.EnemyHp} / 500"));
        }

        [UnityTest]
        public IEnumerator Yes_during_falling_blocks_returns_to_title_cleanly()
        {
            _config.SetAllAnimationTimes(0.15f);
            yield return StartScoreAttack(Difficulty.Normal);
            var p = S(0.5f, 2.5f);
            var target = PointerDown(p);
            PointerUp(target, p);
            yield return null;
            Assert.That(Play.IsBusy, Is.True, "演出中");
            yield return PressEscape();
            AssertConfirmOpen("ブロックが落ちている最中");
            yield return Click("Button_ReturnTitleYes");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            float until = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title), "止めた演出が後から画面を変えない");
            Assert.That(_root.HighScores.Get(Difficulty.Normal).HasValue, Is.False);

            yield return StartScoreAttack(Difficulty.Normal);
            yield return Tap(3, 3);
            Assert.That(Play.TurnsPlayed, Is.EqualTo(1), "もう一度遊べる");
        }

        [UnityTest]
        public IEnumerator Escape_cancels_a_line_being_drawn()
        {
            yield return StartScoreAttack(Difficulty.Normal);
            var target = PointerDown(S(0.5f, 0.5f));
            Drag(target, S(5.5f, 5.5f));
            Assert.That(Play.IsDragging, Is.True);
            yield return PressEscape();
            Assert.That(Play.IsDragging, Is.False, "引いている途中の線は取り消す");
            PointerUp(target, S(5.5f, 5.5f));
            yield return Click("Button_ReturnTitleNo");
            Assert.That(Play.TurnsPlayed, Is.EqualTo(0), "取り消した線でターンは進まない");
        }

        [UnityTest]
        public IEnumerator Escape_mashed_toggles_the_confirm_and_never_quits()
        {
            yield return StartScoreAttack(Difficulty.Normal);
            for (int i = 1; i <= 7; i++)
            {
                _root.EscapeKeyPressed = () => true;
                yield return null;
                Assert.That(_root.IsReturnTitleConfirmOpen, Is.EqualTo(i % 2 == 1), $"{i} 回目");
                Assert.That(Time.timeScale, Is.EqualTo(i % 2 == 1 ? 0f : 1f), $"{i} 回目");
            }
            _root.EscapeKeyPressed = () => false;
            yield return null;
            AssertConfirmOpen("奇数回で開いたまま");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.ScoreAttack));
            Assert.That(_quitCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator Pause_is_ignored_while_the_confirm_is_open()
        {
            yield return StartScoreAttack(Difficulty.Normal);
            yield return PressEscape();
            yield return PressPauseKey();
            Assert.That(_root.IsPaused, Is.False, "確認中は P で一時停止しない");
            _root.Pause();
            Assert.That(_root.IsPaused, Is.False, "ポーズのボタンでも");
            AssertConfirmOpen("確認は出たまま");
            yield return PressEscape();
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return PressPauseKey();
            Assert.That(_root.IsPaused, Is.True, "閉じれば P で一時停止できる");
        }

        [UnityTest]
        public IEnumerator Escape_while_paused_asks_over_the_pause_menu_and_no_returns_to_it()
        {
            yield return StartBattle(Difficulty.Normal);
            yield return Click("Button_Pause");
            Assert.That(_root.IsPaused, Is.True);

            yield return PressEscape();
            AssertConfirmOpen("一時停止中でも確認が出る");
            Assert.That(_root.IsPaused, Is.True);
            yield return PressPauseKey();
            Assert.That(_root.IsPaused, Is.True, "確認中は P で再開しない");

            yield return PressEscape();
            AssertConfirmClosed("もう一度 Esc で一時停止に戻る");
            Assert.That(_root.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f), "一時停止のまま");
            Assert.That(_root.FindButton("Button_PauseResume").gameObject.activeInHierarchy, Is.True);

            yield return PressEscape();
            yield return Click("Button_ReturnTitleNo");
            Assert.That(_root.IsPaused, Is.True, "「いいえ」でも一時停止に戻る");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            yield return Click("Button_PauseResume");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return Tap(3, 3);
            Assert.That(Battle.TurnsPlayed, Is.EqualTo(1));

            yield return Click("Button_Pause");
            yield return Click("Button_PauseSettings");
            yield return PressEscape();
            Assert.That(_root.IsPauseSettingsOpen, Is.False, "一時停止からの設定は Esc で一時停止に戻る（「戻る」と同じ）");
            Assert.That(_root.IsPaused, Is.True);
            Assert.That(_root.IsReturnTitleConfirmOpen, Is.False);

            yield return PressEscape();
            yield return Click("Button_ReturnTitleYes");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
            Assert.That(_root.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_quitCount, Is.EqualTo(0));
        }

        // ------------------------------------------------------------ タイトルの「ESCでゲーム終了」

        private static Rect StageRect(RectTransform rt) => new Rect(rt.anchoredPosition - rt.sizeDelta / 2, rt.sizeDelta);

        [UnityTest]
        public IEnumerator Title_shows_escape_hint_in_the_corner_clear_of_logo_and_buttons()
        {
            var hint = FindText("EscQuitHint");
            Assert.That(hint.text, Is.EqualTo("ESCでゲーム終了"));
            Assert.That(hint.gameObject.activeInHierarchy, Is.True);
            Assert.That(hint.font, Is.SameAs(_root.Skin.font), "ほかの文字と同じフォント");
            Assert.That(hint.GetComponent<UnityEngine.UI.Outline>(), Is.Not.Null, "縁取りあり");
            Canvas.ForceUpdateCanvases();
            var box = StageRect(hint.rectTransform);
            var ink = new Rect(box.xMax - hint.preferredWidth, box.yMin, hint.preferredWidth, hint.preferredHeight);
            Assert.That(ink.xMin, Is.GreaterThan(0f));
            Assert.That(ink.xMax, Is.LessThanOrEqualTo(GameRoot.StageWidth - 24f), "右端に余白");
            Assert.That(ink.yMin, Is.GreaterThanOrEqualTo(16f), "下端に余白");
            Assert.That(ink.yMax, Is.LessThan(GameRoot.StageHeight / 4f), "下の端（月は右上）");
            var title = _root.Canvas.transform.Find("Stage/TitleScreen");
            foreach (var name in new[] { "Logo", "Button_ScoreAttack", "Button_Battle", "Button_Credits", "Button_Settings" })
            {
                var other = StageRect((RectTransform)title.Find(name));
                Assert.That(ink.Overlaps(other), Is.False, $"{name} と重ならない（文字 {ink} / {name} {other}）");
            }
            yield return null;
            yield return Click("Button_Credits");
            Assert.That(hint.gameObject.activeInHierarchy, Is.False, "タイトル以外には出さない");
        }

        // ------------------------------------------------------------ キャプチャ

        [UnityTest]
        public IEnumerator Capture_return_title_confirm()
        {
            var cam = _root.UICamera;
            var dir = ScreenshotDir();
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            yield return null;
            yield return null;

            yield return StartScoreAttack(Difficulty.Normal);
            yield return Tap(3, 3);
            yield return PressEscape();
            yield return SaveCapture(cam, rt, Path.Combine(dir, "return_title_confirm.png"));
            yield return PressEscape();

            yield return Click("Button_Pause");
            yield return PressEscape();
            yield return SaveCapture(cam, rt, Path.Combine(dir, "return_title_confirm_from_pause.png"));
            yield return Click("Button_ReturnTitleYes");

            yield return OpenConfirm(GameMode.Battle, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            yield return PressEscape();
            yield return SaveCapture(cam, rt, Path.Combine(dir, "return_title_confirm_tutorial.png"));
            yield return Click("Button_ReturnTitleYes");

            cam.targetTexture = null;
            Object.Destroy(rt);
        }
    }
}
