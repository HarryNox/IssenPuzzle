using System.Collections;
using System.Collections.Generic;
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
    /// <summary>
    /// キャラ選択：画面の流れ（難易度 → キャラ選択 → チュートリアル確認）、選択と保存、1 人の時に画面を飛ばす、
    /// 両モードの左ゾーンのキャラ、攻撃・被弾のポーズ、リザルトのクリア／ゲームオーバーのポーズ、整数倍の表示。
    /// </summary>
    public class CharacterSelectTests : PlayModeTestBase
    {
        private SkinConfig _skin;

        private Sprite MakeSprite(string name, int w = 112, int h = 96)
        {
            var tex = new Texture2D(w, h) { filterMode = FilterMode.Point };
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            s.name = name;
            _disposables.Add(tex);
            _disposables.Add(s);
            return s;
        }

        private CharacterSprites MakeCharacter(string name, bool ball = true) => new CharacterSprites
        {
            displayName = name,
            idle = MakeSprite(name + "_idle"),
            attack = MakeSprite(name + "_attack"),
            damaged = MakeSprite(name + "_damaged"),
            clear = MakeSprite(name + "_clear"),
            gameOver = MakeSprite(name + "_gameOver"),
            ball = ball ? MakeSprite(name + "_ball") : null,
        };

        /// <summary>キャラの一覧を差し替えた Skin の写しを使う（Skin.asset には触らない）。</summary>
        private void UseCharacters(params CharacterSprites[] characters)
        {
            _skin = Object.Instantiate(_root.Skin);
            _disposables.Add(_skin);
            _skin.characters = characters;
            _root.Skin = _skin;
        }

        private IEnumerator OpenCharacterSelect(GameMode mode, Difficulty d = Difficulty.Normal)
        {
            yield return Click(mode == GameMode.Battle ? "Button_Battle" : "Button_ScoreAttack");
            yield return Click(DifficultyButton(d));
            Assert.That(_root.Current, Is.EqualTo(ScreenId.CharacterSelect), "難易度の次はキャラ選択");
        }

        private IEnumerator ChooseAndStart(GameMode mode, int index)
        {
            yield return OpenCharacterSelect(mode);
            _root.CharacterToggles[index].isOn = true;
            yield return Click("Button_CharacterDecide");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.TutorialConfirm), "決定の次はチュートリアルの確認");
            yield return Click("Button_TutorialNo");
        }

        private static IEnumerable<int> OnIndices(GameRoot root) =>
            root.CharacterToggles.Select((t, i) => (t, i)).Where(x => x.t.isOn).Select(x => x.i);

        [Test]
        public void Skin_lists_sakura_and_konoha()
        {
            Assert.That(_root.Skin.characters.Select(c => c.displayName), Is.EqualTo(new[] { "サクラ", "コノハ" }));
        }

        [UnityTest]
        public IEnumerator Select_screen_lists_characters_and_back_returns_to_difficulty(
            [Values(GameMode.ScoreAttack, GameMode.Battle)] GameMode mode)
        {
            var chars = new[] { MakeCharacter("あ"), MakeCharacter("い"), MakeCharacter("う") };
            UseCharacters(chars);
            yield return OpenCharacterSelect(mode, Difficulty.Hard);
            Assert.That(_root.CharacterToggles.Length, Is.EqualTo(3), "一覧に足せば選択肢が増える");
            Assert.That(_root.CharacterToggles.Select(t => t.GetComponentInChildren<Text>().text), Is.EqualTo(new[] { "あ", "い", "う" }));
            for (int i = 0; i < 3; i++)
                Assert.That(_root.CharacterViews[i].Body.sprite, Is.SameAs(chars[i].idle));
            Assert.That(OnIndices(_root), Is.EqualTo(new[] { 0 }), "はじめは先頭だけが選ばれている");

            _root.CharacterToggles[2].isOn = true;
            Assert.That(OnIndices(_root), Is.EqualTo(new[] { 2 }), "選べるのは 1 つだけ");
            yield return Click("Button_CharacterBack");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.DifficultySelect));
            Assert.That(_root.SelectedMode, Is.EqualTo(mode));
            Assert.That(_root.Settings.CharacterIndex, Is.EqualTo(0), "決定せずに戻ったら保存しない");

            yield return Click(DifficultyButton(Difficulty.Hard));
            Assert.That(OnIndices(_root), Is.EqualTo(new[] { 0 }));
            yield return Click("Button_CharacterDecide");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.TutorialConfirm));
            Assert.That(_root.LastDifficulty, Is.EqualTo(Difficulty.Hard));
        }

        [UnityTest]
        public IEnumerator Clicking_the_picture_selects_the_character()
        {
            UseCharacters(MakeCharacter("あ"), MakeCharacter("い"));
            yield return OpenCharacterSelect(GameMode.ScoreAttack);
            Canvas.ForceUpdateCanvases();
            var screen = RectTransformUtility.WorldToScreenPoint(_root.UICamera, _root.CharacterViews[1].Body.transform.position);
            var ev = NewEvent(screen);
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(ev, hits);
            Assert.That(hits, Is.Not.Empty);
            UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, ev,
                UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            Assert.That(OnIndices(_root), Is.EqualTo(new[] { 1 }));
        }

        [UnityTest]
        public IEnumerator Chosen_character_is_saved_and_preselected_after_restart()
        {
            yield return ChooseAndStart(GameMode.ScoreAttack, 1);
            Assert.That(_store.GetInt(GameSettings.CharacterKey, -1), Is.EqualTo(1));

            yield return LoadMain(); // 同じ保存先で起動し直す
            Assert.That(_root.Settings.CharacterIndex, Is.EqualTo(1));
            yield return OpenCharacterSelect(GameMode.Battle);
            Assert.That(OnIndices(_root), Is.EqualTo(new[] { 1 }), "最後に選んだキャラが初期選択");
        }

        [UnityTest]
        public IEnumerator Saved_index_beyond_the_list_falls_back_to_the_first()
        {
            _root.Settings.SetCharacterIndex(9);
            UseCharacters(MakeCharacter("あ"), MakeCharacter("い"));
            Assert.That(_root.SelectedCharacter.displayName, Is.EqualTo("あ"));
            yield return OpenCharacterSelect(GameMode.Battle);
            Assert.That(OnIndices(_root), Is.EqualTo(new[] { 0 }));
        }

        [UnityTest]
        public IEnumerator One_or_no_character_skips_the_select_screen([Values(0, 1)] int count)
        {
            UseCharacters(Enumerable.Range(0, count).Select(i => MakeCharacter("あ")).ToArray());
            var seen = new List<ScreenId>();
            _root.ScreenChanged += seen.Add;
            yield return Click("Button_Battle");
            yield return Click("Button_Normal");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.TutorialConfirm));
            Assert.That(seen, Has.No.Member(ScreenId.CharacterSelect));
            yield return Click("Button_TutorialNo");
            Assert.That(Battle.PlayerView.Body.sprite, Is.SameAs(count == 1 ? _skin.characters[0].idle : null));
        }

        [UnityTest]
        public IEnumerator Retry_keeps_the_character_without_asking_again()
        {
            var b = MakeCharacter("い");
            UseCharacters(MakeCharacter("あ"), b);
            yield return ChooseAndStart(GameMode.Battle, 1);
            _root.ShowResult(false);
            yield return null;
            yield return Click("Button_Retry");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.TutorialConfirm));
            yield return Click("Button_TutorialNo");
            Assert.That(Battle.PlayerView.Body.sprite, Is.SameAs(b.idle));
        }

        private IEnumerator RecordPoses(CharacterView view, List<Sprite> seen)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Play != null && Play.IsBusy && Time.realtimeSinceStartup < deadline)
            {
                if (seen.Count == 0 || seen[seen.Count - 1] != view.Body.sprite) seen.Add(view.Body.sprite);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Battle_switches_attack_and_damaged_poses_and_returns_to_idle()
        {
            var a = MakeCharacter("あ");
            UseCharacters(MakeCharacter("他"), a);
            _config.enemies[0].maxHp = 500;
            _config.enemies[0].attackInterval = 1;
            _config.playerAttackTime = _config.enemyAttackTime = 0.3f;
            yield return ChooseAndStart(GameMode.Battle, 1);
            var view = Battle.PlayerView;
            Assert.That(view.Body.sprite, Is.SameAs(a.idle));
            Assert.That(view.Ball.enabled && view.Ball.sprite == a.ball, Is.True, "ボールも出る");
            Assert.That(view.Ball.transform.GetSiblingIndex(), Is.LessThan(view.Body.transform.GetSiblingIndex()), "ボールは後ろ");

            var p = S(3.5f, 3.5f);
            PointerUp(PointerDown(p), p);
            var seen = new List<Sprite>();
            yield return RecordPoses(view, seen);
            while (seen.Count > 0 && seen[0] == a.idle) seen.RemoveAt(0);
            while (seen.Count > 0 && seen[seen.Count - 1] == a.idle) seen.RemoveAt(seen.Count - 1);
            Assert.That(seen, Is.EqualTo(new[] { a.attack, a.idle, a.damaged }), "攻撃 → 待機 → 被弾の順");
            Assert.That(view.Body.sprite, Is.SameAs(a.idle), "終わったら待機に戻る");
            Assert.That(view.Body.rectTransform.anchoredPosition, Is.EqualTo(view.Ball.rectTransform.anchoredPosition), "揺れた後も重なっている");
        }

        [UnityTest]
        public IEnumerator Score_attack_shows_the_character_and_attack_pose()
        {
            var a = MakeCharacter("あ");
            UseCharacters(MakeCharacter("他"), a);
            _config.playerAttackTime = 0.3f;
            yield return ChooseAndStart(GameMode.ScoreAttack, 1);
            var view = _root.ScoreAttack.PlayerView;
            Assert.That(view.Body.sprite, Is.SameAs(a.idle));
            var p = S(3.5f, 3.5f);
            PointerUp(PointerDown(p), p);
            var seen = new List<Sprite>();
            yield return RecordPoses(view, seen);
            Assert.That(seen, Does.Contain(a.attack), "スコアが入る時に攻撃のポーズ");
            Assert.That(view.Body.sprite, Is.SameAs(a.idle));
        }

        [UnityTest]
        public IEnumerator Result_shows_clear_or_game_over_pose()
        {
            var a = MakeCharacter("あ");
            UseCharacters(MakeCharacter("他"), a);
            yield return ChooseAndStart(GameMode.Battle, 1);
            _root.ShowResult(true);
            yield return null;
            var view = _root.ResultCharacter;
            Assert.That(view.Body.isActiveAndEnabled, Is.True);
            Assert.That(view.Body.sprite, Is.SameAs(a.clear), "クリア");
            Assert.That(view.Ball.sprite, Is.SameAs(a.ball));
            _root.ShowResult(false);
            yield return null;
            Assert.That(view.Body.sprite, Is.SameAs(a.gameOver), "ゲームオーバー");
            _root.ShowScoreResult(5);
            yield return null;
            Assert.That(view.Body.sprite, Is.SameAs(a.clear), "スコアアタックの終了");
        }

        [UnityTest]
        public IEnumerator Real_play_reaches_the_pose_on_the_result_screen()
        {
            var a = MakeCharacter("あ");
            UseCharacters(a);
            _config.playerMaxHp = 1;
            _config.enemies[0].maxHp = 500;
            _config.enemies[0].attackInterval = 1;
            yield return StartBattle(Difficulty.Normal);
            yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(_root.ResultCharacter.Body.sprite, Is.SameAs(a.gameOver));

            _config.scoreAttackTurns = 1;
            yield return Click("Button_Title");
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(_root.ResultCharacter.Body.sprite, Is.SameAs(a.clear));
        }

        [UnityTest]
        public IEnumerator Missing_poses_fall_back_to_idle_and_missing_images_draw_nothing_extra()
        {
            var idleOnly = new CharacterSprites { displayName = "あ", idle = MakeSprite("idle") };
            var empty = new CharacterSprites { displayName = "い" };
            UseCharacters(idleOnly, empty);
            foreach (CharacterPose pose in System.Enum.GetValues(typeof(CharacterPose)))
                Assert.That(idleOnly.PoseSprite(pose), Is.SameAs(idleOnly.idle), pose.ToString());

            yield return ChooseAndStart(GameMode.Battle, 1);
            Assert.That(Battle.PlayerView.Ball.enabled, Is.False);
            Assert.That(Battle.PlayerView.Body.enabled, Is.True, "バトルは位置がわかる白い四角（今まで通り）");
            Assert.That(Battle.PlayerView.Body.color, Is.EqualTo(Color.white));
            _root.ShowResult(true);
            yield return null;
            Assert.That(_root.ResultCharacter.Body.enabled, Is.False);
            yield return Click("Button_Title");
            yield return ChooseAndStart(GameMode.ScoreAttack, 1);
            Assert.That(_root.ScoreAttack.PlayerView.Body.enabled, Is.False);
        }

        [Test]
        public void Pixel_size_is_the_largest_integer_multiple_that_fits()
        {
            Assert.That(CharacterView.PixelSize(MakeSprite("a", 112, 96), PuzzleScreen.CharacterBox), Is.EqualTo(new Vector2(336, 288)), "112x96 は 3 倍");
            Assert.That(CharacterView.PixelSize(MakeSprite("b", 100, 112), PuzzleScreen.CharacterBox), Is.EqualTo(new Vector2(200, 224)), "2 倍");
            Assert.That(CharacterView.PixelSize(MakeSprite("c", 512, 512), PuzzleScreen.CharacterBox), Is.EqualTo(new Vector2(300, 300)), "大きい画像は縮める");
        }

        [UnityTest]
        public IEnumerator Real_skin_images_are_shown_at_integer_scale_inside_the_left_zone()
        {
            // Skin.asset に入っている画像（入っている物だけ）で、キャンバスの大きさがそろい、左ゾーンに収まる
            foreach (var c in _root.Skin.characters)
            {
                var sprites = new[] { c.idle, c.attack, c.damaged, c.clear, c.gameOver, c.ball }.Where(s => s != null).ToList();
                if (sprites.Count == 0) continue;
                Assert.That(sprites.Select(s => s.rect.size).Distinct().Count(), Is.EqualTo(1), c.displayName + " の全ポーズが同じキャンバス");
                Assert.That(sprites.All(s => s.texture.filterMode == FilterMode.Point), Is.True, c.displayName);
                var size = CharacterView.PixelSize(sprites[0], PuzzleScreen.CharacterBox);
                float scale = size.x / sprites[0].rect.width;
                Assert.That(scale, Is.EqualTo(Mathf.Round(scale)).And.GreaterThanOrEqualTo(2f), c.displayName + " は 2 倍以上の整数倍");
            }
            for (int i = 0; i < _root.Skin.characters.Length; i++)
            {
                yield return ChooseAndStart(i % 2 == 0 ? GameMode.Battle : GameMode.ScoreAttack, i);
                var view = i % 2 == 0 ? Battle.PlayerView : _root.ScoreAttack.PlayerView;
                var rt = view.Body.rectTransform;
                Assert.That(rt.anchoredPosition.x - rt.sizeDelta.x / 2, Is.GreaterThanOrEqualTo(0));
                Assert.That(rt.anchoredPosition.x + rt.sizeDelta.x / 2, Is.LessThanOrEqualTo(PuzzleScreen.BattleZoneWidth));
                Assert.That(rt.anchoredPosition.y - rt.sizeDelta.y / 2, Is.GreaterThanOrEqualTo(0));
                Assert.That(view.Body.sprite, Is.SameAs(_root.Skin.characters[i].idle));
                _root.ShowTitle();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Capture_character_screens()
        {
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            var dir = Path.Combine(ScreenshotDir(), "characters");
            Directory.CreateDirectory(dir);
            yield return OpenCharacterSelect(GameMode.ScoreAttack);
            yield return SaveCapture(cam, rt, Path.Combine(dir, "character_select.png"));
            _root.ShowTitle();
            yield return null;
            string[] names = { "sakura", "konoha" };
            for (int i = 0; i < _root.Skin.characters.Length && i < names.Length; i++)
            {
                foreach (var mode in new[] { GameMode.Battle, GameMode.ScoreAttack })
                {
                    yield return ChooseAndStart(mode, i);
                    var view = mode == GameMode.Battle ? Battle.PlayerView : _root.ScoreAttack.PlayerView;
                    string prefix = $"{names[i]}_{(mode == GameMode.Battle ? "battle" : "score_attack")}_";
                    foreach (var pose in mode == GameMode.Battle
                        ? new[] { CharacterPose.Idle, CharacterPose.Attack, CharacterPose.Damaged }
                        : new[] { CharacterPose.Idle, CharacterPose.Attack })
                    {
                        view.SetPose(pose);
                        yield return SaveCapture(cam, rt, Path.Combine(dir, prefix + pose.ToString().ToLowerInvariant() + ".png"));
                    }
                    if (mode == GameMode.Battle)
                    {
                        _root.ShowResult(true);
                        yield return SaveCapture(cam, rt, Path.Combine(dir, prefix + "result_clear.png"));
                        _root.ShowResult(false);
                        yield return SaveCapture(cam, rt, Path.Combine(dir, prefix + "result_gameover.png"));
                    }
                    else
                    {
                        _root.ShowScoreResult(123);
                        yield return SaveCapture(cam, rt, Path.Combine(dir, prefix + "result.png"));
                    }
                    _root.ShowTitle();
                    yield return null;
                }
            }
            cam.targetTexture = null;
            Object.Destroy(rt);
        }
    }
}
