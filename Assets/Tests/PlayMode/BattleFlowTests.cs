using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    public class BattleFlowTests : PlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Screens_flow_title_difficulty_battle_result_title()
        {
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
            yield return StartBattle(Difficulty.Easy);
            Assert.That(Battle.Session.Board.ColorCount, Is.EqualTo(4));
            _root.ShowResult(true);
            yield return null;
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            yield return Click("Button_Retry");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.TutorialConfirm), "リトライでもチュートリアルの確認を出す");
            yield return Click("Button_TutorialNo");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Battle));
            Assert.That(Battle.Difficulty, Is.EqualTo(Difficulty.Easy), "リトライは同じ難易度");
            _root.ShowResult(false);
            yield return null;
            yield return Click("Button_Title");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
        }

        [UnityTest]
        public IEnumerator Difficulty_sets_color_count([Values(Difficulty.Easy, Difficulty.Normal, Difficulty.Hard)] Difficulty d)
        {
            yield return StartBattle(d);
            int expected = d == Difficulty.Easy ? 4 : d == Difficulty.Normal ? 5 : 6;
            var board = Battle.Session.Board;
            Assert.That(board.ColorCount, Is.EqualTo(expected));
            Assert.That(MatchFinder.FindGroups(board), Is.Empty);
        }

        [UnityTest]
        public IEnumerator One_line_clears_falls_chains_damages_enemy_and_counts_down()
        {
            _config.SetAllAnimationTimes(0.05f);
            _config.enemies[0].maxHp = 500;
            _config.enemies[0].attackInterval = 3;
            yield return StartBattle(Difficulty.Normal);
            LoadMultiChainBoard();

            var session = Battle.Session;
            int hpBefore = session.State.EnemyHp;
            Assert.That(Battle.CountdownLabel, Is.EqualTo("あと3"));
            string hpLabelBefore = Battle.EnemyHpLabel;

            // 同じ盤面・同じ乱数で、ロジックだけで期待値を出しておく
            var expected = TurnResolver.Resolve(session.Board.Clone(), new[] { new Cell(0, 2) },
                session.Random.Clone(), session.Params.DamageRule);
            Assert.That(expected.ChainCount, Is.GreaterThanOrEqualTo(2));

            // (0,2) のマスを押してすぐ離す
            var p = S(0.5f, 2.5f);
            var target = PointerDown(p);
            Assert.That(target.GetComponent<BoardInput>(), Is.Not.Null, "盤面の入力が受け取る");
            PointerUp(target, p);
            Assert.That(Battle.IsBusy, Is.True);

            // 演出の順番を記録：消える → 敵HP → カウント
            int frame = 0, clearFrame = -1, hpFrame = -1, countFrame = -1;
            var cell = Battle.BoardRect.Find("Cells/Cell_0_2");
            float deadline = Time.realtimeSinceStartup + 10f;
            while (true)
            {
                frame++;
                if (clearFrame < 0 && cell.localScale.x < 0.99f) clearFrame = frame;
                if (hpFrame < 0 && Battle.EnemyHpLabel != hpLabelBefore) hpFrame = frame;
                if (countFrame < 0 && Battle.CountdownLabel != "あと3") countFrame = frame;
                if (!Battle.IsBusy || Time.realtimeSinceStartup > deadline) break;
                yield return null;
            }
            Assert.That(Battle.IsBusy, Is.False);
            Assert.That(clearFrame, Is.GreaterThan(0), "ブロックが消える演出");
            Assert.That(hpFrame, Is.GreaterThan(clearFrame), "消えた後に敵 HP が減る");
            Assert.That(countFrame, Is.GreaterThan(hpFrame), "攻撃の後に敵の手番でカウントが減る");

            var outcome = Battle.LastOutcome;
            Assert.That(outcome.Puzzle.LineCleared, Is.EqualTo(1), "押してすぐ離すと始点の1マスだけ");
            Assert.That(outcome.Puzzle.ChainCount, Is.EqualTo(expected.ChainCount));
            Assert.That(outcome.Puzzle.Damage, Is.EqualTo(expected.Damage));
            Assert.That(outcome.Puzzle.Damage, Is.EqualTo(
                (int)Math.Floor((outcome.Puzzle.LineCleared + outcome.Puzzle.ChainCleared) * (1.0 + 0.5 * (outcome.Puzzle.ChainCount - 1)) + 1e-6)));
            Assert.That(session.State.EnemyHp, Is.EqualTo(hpBefore - expected.Damage));
            Assert.That(Battle.EnemyHpLabel, Is.EqualTo($"HP {hpBefore - expected.Damage} / 500"));
            Assert.That(Battle.CountdownLabel, Is.EqualTo("あと2"));
            Assert.That(session.Board.IsFull, Is.True);
            Assert.That(MatchFinder.FindGroups(session.Board), Is.Empty);

            // 表示も落下後の盤面と一致している
            for (int r = 0; r < 7; r++)
                for (int c = 0; c < 7; c++)
                {
                    var img = Battle.BoardRect.Find($"Cells/Cell_{c}_{r}").GetComponent<Image>();
                    var sprite = _root.Skin.Block(session.Board[c, r]);
                    Assert.That(img.sprite, Is.EqualTo(sprite), $"cell {c},{r}");
                    if (sprite == null)
                        Assert.That(img.color, Is.EqualTo(BattleScreen.FallbackBlockColor(session.Board[c, r])), $"cell {c},{r} の色");
                }
        }

        [UnityTest]
        public IEnumerator Dragging_shows_preview_and_release_outside_cuts_at_board_edge()
        {
            _config.enemies[0].maxHp = 500;
            yield return StartBattle(Difficulty.Normal);
            var target = PointerDown(S(0.5f, 3.5f));
            Drag(target, S(6.5f, 3.5f));
            yield return null;
            var preview = Battle.PreviewedCells;
            Assert.That(preview.Count, Is.EqualTo(7));
            Assert.That(preview.All(c => c.Row == 3), Is.True);

            // 盤面の右外まで引っぱっても、予告は盤面の端まで
            var outside = S(12f, 3.5f);
            Drag(target, outside);
            yield return null;
            Assert.That(Battle.PreviewedCells.Count, Is.EqualTo(7));

            PointerUp(target, outside);
            Assert.That(Battle.PreviewedCells, Is.Empty, "離したら予告は消える");
            yield return WaitTurnEnd();
            Assert.That(Battle.LastOutcome.Puzzle.LineCleared, Is.EqualTo(7));
            Assert.That(Battle.Session.Board.IsFull, Is.True);
        }

        [UnityTest]
        public IEnumerator Diagonal_line_grazing_corners_clears_band_cells()
        {
            _config.enemies[0].maxHp = 500;
            yield return StartBattle(Difficulty.Normal);
            var target = PointerDown(S(0.1f, 1.8f));
            Drag(target, S(1.8f, 0.1f));
            yield return null;
            var set = new HashSet<Cell>(Battle.PreviewedCells);
            Assert.That(set.SetEquals(new[] { new Cell(0, 0), new Cell(0, 1), new Cell(1, 0), new Cell(1, 1) }), Is.True,
                string.Join(",", set));
            PointerUp(target, S(1.8f, 0.1f));
            yield return WaitTurnEnd();
            Assert.That(Battle.LastOutcome.Puzzle.LineCleared, Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator Pressing_outside_board_does_nothing()
        {
            yield return StartBattle(Difficulty.Normal);
            var before = Battle.Session.Board.ToString();
            // 盤面の左外（パズルゾーン内）を押して盤面内で離す
            var target = PointerDown(S(-0.4f, 3.5f));
            PointerUp(target, S(3.5f, 3.5f));
            yield return null;
            Assert.That(Battle.IsBusy, Is.False);
            Assert.That(Battle.TurnsPlayed, Is.EqualTo(0));
            Assert.That(Battle.Session.Board.ToString(), Is.EqualTo(before));
        }

        [UnityTest]
        public IEnumerator Defeating_six_enemies_in_order_shows_clear()
        {
            foreach (var e in _config.enemies) e.maxHp = 1;
            yield return StartBattle(Difficulty.Easy);
            var names = new List<string>();
            for (int i = 0; i < 6; i++)
            {
                Assert.That(_root.Current, Is.EqualTo(ScreenId.Battle), $"{i + 1} 体目（まだクリアにならない）");
                Assert.That(Battle.EnemyImage.sprite, Is.SameAs(_root.Skin.enemies[i].idle), $"{i + 1} 体目の画像");
                names.Add(Battle.EnemyNameLabel);
                var target = PointerDown(S(3.5f, 3.5f));
                PointerUp(target, S(3.5f, 3.5f));
                yield return WaitTurnEnd();
            }
            Assert.That(names, Is.EqualTo(new[] { "ちょうちん", "しずく", "ひとだま", "かべくん", "おに", "うらおに" }));
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(_root.LastResultWasClear, Is.True);
            yield return Click("Button_Title");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
        }

        [UnityTest]
        public IEnumerator Player_hp_zero_shows_game_over_and_hp_carries_over_between_enemies()
        {
            _config.playerMaxHp = 30;
            _config.enemies[0] = new EnemyConfig("ちょうちん", 1, 10, 1);
            _config.enemies[1] = new EnemyConfig("しずく", 9999, 10, 1);
            yield return StartBattle(Difficulty.Normal);

            // 1体目を一撃で倒す（敵の手番は無い）→ 自機 HP は満タンのまま
            var t = PointerDown(S(3.5f, 3.5f));
            PointerUp(t, S(3.5f, 3.5f));
            yield return WaitTurnEnd();
            Assert.That(Battle.EnemyNameLabel, Is.EqualTo("しずく"));
            Assert.That(Battle.PlayerHpLabel, Is.EqualTo("HP 30 / 30"));

            // 2体目は毎ターン 10 ダメージ → 3ターンで HP 0
            for (int i = 0; i < 3; i++)
            {
                Assert.That(_root.Current, Is.EqualTo(ScreenId.Battle));
                t = PointerDown(S(3.5f, 3.5f));
                PointerUp(t, S(3.5f, 3.5f));
                yield return WaitTurnEnd();
                if (i < 2) Assert.That(Battle.PlayerHpLabel, Is.EqualTo($"HP {30 - 10 * (i + 1)} / 30"), "HP は引き継がれて減る");
            }
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(_root.LastResultWasClear, Is.False);
            yield return Click("Button_Retry");
            yield return Click("Button_TutorialNo");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Battle));
            Assert.That(Battle.PlayerHpLabel, Is.EqualTo("HP 30 / 30"), "リトライで最初から");
        }

        [UnityTest]
        public IEnumerator Empty_skin_draws_no_backgrounds_decorations_or_logo_text()
        {
            GameRoot.SkinOverride = SkinWithoutUI();
            yield return LoadMain();
            Assert.That(_root.Skin.buttonNormal, Is.Null, "UI の画像が空の Skin");
            Assert.That(_root.UICamera.clearFlags, Is.EqualTo(CameraClearFlags.Skybox), "カメラの背景は Unity の既定のまま");

            // 各画面（タイトル・難易度選択・キャラ選択・確認・リザルト・クレジット・設定）の背景、ロゴ、パネル、リザルト画像は描かない
            var screenBgs = FindImages("Background").Where(bg => bg.transform.parent.name.EndsWith("Screen")).ToList();
            Assert.That(screenBgs.Count, Is.EqualTo(7));
            Assert.That(FindImage("PauseBackground").enabled, Is.False, "一時停止の背景も描かない");
            Assert.That(FindImage("ResultPanel").enabled, Is.False);
            foreach (var bg in screenBgs) Assert.That(bg.enabled, Is.False, bg.transform.parent.name + " の背景");
            Assert.That(FindImage("Logo").enabled, Is.False);
            Assert.That(FindImage("TutorialConfirmPanel").enabled, Is.False);
            Assert.That(FindImage("ReturnTitleConfirmPanel").enabled, Is.False);
            Assert.That(FindImage("CreditsScroll").enabled, Is.False, "Scroll View 標準の下地も描かない");
            var texts = _root.GetComponentsInChildren<Text>(true).Select(t => t.text).Where(t => !string.IsNullOrEmpty(t)).ToList();
            Assert.That(texts, Is.EquivalentTo(new[]
                {
                    "スコアアタック", "バトル", "クレジット", "設定", "ESCでゲーム終了",
                    "かんたん", "ふつう", "むずかしい", "戻る",
                    "キャラクターを選ぶ", "決定", "戻る",
                    "チュートリアルをプレイする？", "する", "しない",
                    "リトライ", "タイトルへ",
                    "戻る",
                    "BGM", "SE", "ゲーム内カーソルの適用", "カーソルの種類", "刀", "矢印", "カーソルの色", "カーソルの大きさ", "フルスクリーン", "戻る",
                    "一時停止", "再開", "リトライ", "設定", "タイトルへ",
                    "タイトル画面に戻りますか？", "いまのプレイは記録されません", "はい", "いいえ",
                }),
                "文字はボタン名と、機能に必要な最小限のラベルだけ");

            // 設定のスライダー・トグル、クレジットのスクロールバーは Unity 標準 UI の画像のまま
            var std = _root.StandardSprites;
            Assert.That(_root.BgmSlider.handleRect.GetComponent<Image>().sprite, Is.SameAs(std.Knob), "スライダーのつまみ");
            Assert.That(_root.GetComponentsInChildren<Scrollbar>(true).Single().handleRect.GetComponent<Image>().sprite, Is.SameAs(std.UISprite), "スクロールバー");
            Assert.That(FindImage("Checkmark").sprite, Is.SameAs(std.Checkmark));
            Assert.That(_root.BgmSlider.transform.Find("Background").GetComponent<Image>().sprite, Is.SameAs(std.Background));

            // ボタンは Unity 標準 UI の見た目
            var buttons = _root.GetComponentsInChildren<Button>(true);
            Assert.That(buttons.Length, Is.EqualTo(22), "一時停止の 4 つ・タイトルに戻る確認の 2 つを含む");
            foreach (var b in buttons)
            {
                var img = (Image)b.targetGraphic;
                Assert.That(img.sprite, Is.SameAs(_root.DefaultUISprite), b.name);
                Assert.That(img.type, Is.EqualTo(Image.Type.Sliced), b.name);
                Assert.That(img.color, Is.EqualTo(Color.white), b.name);
                Assert.That(b.transition, Is.EqualTo(Selectable.Transition.ColorTint), b.name);
                Assert.That(b.colors, Is.EqualTo(ColorBlock.defaultColorBlock), b.name);
                var label = b.GetComponentInChildren<Text>(true);
                Assert.That(label.color, Is.EqualTo(UIFactory.StandardButtonTextColor), b.name);
                Assert.That(label.fontStyle, Is.EqualTo(FontStyle.Normal), b.name);
            }

            // バトル画面の背景・盤面の枠・札も描かない。縁取りも付けない
            yield return StartBattle(Difficulty.Normal);
            foreach (var name in new[] { "BattleBackground", "PuzzleBackground", "BoardFrame", "CountPlate", "EnemyHpBar", "PlayerHpBar" })
                Assert.That(FindImage(name).enabled, Is.False, name);
            Assert.That(_root.GetComponentsInChildren<RawImage>(true).Any(i => i.name.EndsWith("BackgroundEdge")), Is.False, "背景の外側も描かない");
            Assert.That(_root.GetComponentsInChildren<Shadow>(true), Is.Empty, "Outline / Shadow を付けない");
            Assert.That(_root.GetComponentsInChildren<Text>(true).All(t => t.fontStyle == FontStyle.Normal), Is.True, "太字にしない");

            // リザルトは標準の文字で CLEAR / GAME OVER だけ
            _root.ShowResult(false);
            yield return null;
            Assert.That(FindImage("ResultImage").enabled, Is.False);
            Assert.That(_root.GetComponentsInChildren<Text>(false).Select(t => t.text).First(), Is.EqualTo("GAME OVER"));
            _root.ShowResult(true);
            Assert.That(FindText("ResultText").text, Is.EqualTo("CLEAR"));
            _root.ShowScoreResult(10);
            Assert.That(FindText("ResultSubText").text, Is.EqualTo("ハイスコア更新"));

            // チュートリアルの「次へ」は最後のステップで「はじめる」になる（標準のボタン＋文字）
            _root.ShowTitle();
            yield return OpenConfirm(GameMode.ScoreAttack, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            yield return Tap(3, 3);
            var next = _root.FindButton("Button_TutorialNext").GetComponentInChildren<Text>();
            Assert.That(next.text, Is.EqualTo("次へ"));
            yield return Click("Button_TutorialNext");
            yield return Tap(TutorialBoards.ChainTarget.Col, TutorialBoards.ChainTarget.Row);
            Assert.That(next.text, Is.EqualTo("はじめる"));
        }

        [UnityTest]
        public IEnumerator Sprite_in_skin_slot_is_shown()
        {
            var tex = new Texture2D(4, 4);
            var sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            var skin = Object.Instantiate(_root.Skin);
            _disposables.AddRange(new Object[] { tex, sprite, skin });
            skin.battleBackground = sprite;
            skin.puzzleBackground = null;
            _root.Skin = skin;

            yield return StartBattle(Difficulty.Normal);
            var bg = FindImage("BattleBackground");
            Assert.That(bg.enabled, Is.True, "スロットに入れた画像を表示する");
            Assert.That(bg.sprite, Is.SameAs(sprite));
            Assert.That(bg.color, Is.EqualTo(Color.white), "画像はそのままの色で");
            Assert.That(FindImage("PuzzleBackground").enabled, Is.False, "空のスロットは描かないまま");
        }

        /// <summary>
        /// 線を引いている最中（予告が光っている状態）の画面を 1920x1080 で保存する。
        /// 環境変数 LBP_SCREENSHOT_DIR があればそこへ、無ければ Temp/ へ書く。
        /// </summary>
        [UnityTest]
        public IEnumerator Capture_battle_screen_while_drawing_line()
        {
            // 1920x1080 の描画先を先につないでから画面を作る（文字がその解像度で作られるように）
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            yield return null;
            yield return null;
            yield return StartBattle(Difficulty.Normal);

            var target = PointerDown(S(0.4f, 1.3f));
            Drag(target, S(5.6f, 5.2f));
            yield return null;
            Assert.That(Battle.PreviewedCells.Count, Is.GreaterThan(5));
            Canvas.ForceUpdateCanvases();

            var dir = ScreenshotDir();
            yield return SaveCapture(cam, rt, Path.Combine(dir, "battle_drawing_line.png"));

            PointerUp(target, S(5.6f, 5.2f));
            yield return WaitTurnEnd();
            yield return SaveCapture(cam, rt, Path.Combine(dir, "battle_after_turn.png"));

            _root.ShowTitle();
            yield return null;
            yield return SaveCapture(cam, rt, Path.Combine(dir, "title.png"));
            yield return Click("Button_Battle");
            yield return SaveCapture(cam, rt, Path.Combine(dir, "difficulty_select.png"));
            _root.ShowResult(true);
            yield return null;
            yield return SaveCapture(cam, rt, Path.Combine(dir, "result_clear.png"));
            _root.ShowResult(false);
            yield return null;
            yield return SaveCapture(cam, rt, Path.Combine(dir, "result_game_over.png"));

            cam.targetTexture = null;
            Object.Destroy(rt);
        }
    }
}
