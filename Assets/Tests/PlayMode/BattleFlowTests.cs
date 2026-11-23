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
    public class BattleFlowTests
    {
        private GameRoot _root;
        private GameConfig _config;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
            yield return null;
            _root = Object.FindAnyObjectByType<GameRoot>();
            Assert.That(_root, Is.Not.Null, "Main シーンに GameRoot がある");
            Assert.That(_root.Skin, Is.Not.Null, "シーンの GameRoot に Skin がつながっている");
            Assert.That(_root.DefaultUISprite, Is.Not.Null, "シーンの GameRoot に Unity 標準のボタン画像がつながっている");
            _config = Object.Instantiate(_root.Config);
            _config.randomSeed = 1234;
            _config.SetAllAnimationTimes(0f);
            _root.Config = _config;
        }

        private readonly List<Object> _disposables = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.Destroy(_config);
            foreach (var o in _disposables) if (o != null) Object.Destroy(o);
            _disposables.Clear();
        }

        // ------------------------------------------------------------ helpers

        private BattleScreen Battle => _root.Battle;

        private IEnumerator Click(string buttonName)
        {
            var b = _root.FindButton(buttonName);
            Assert.That(b, Is.Not.Null, buttonName);
            Assert.That(b.gameObject.activeInHierarchy, Is.True, buttonName + " が表示されている");
            b.onClick.Invoke();
            yield return null;
        }

        /// <summary>画面座標でマウスを押す。EventSystem のレイキャストで当たった物に送る（実際の入力と同じ経路）。</summary>
        private static GameObject PointerDown(Vector2 screen)
        {
            var ev = NewEvent(screen);
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ev, hits);
            Assert.That(hits, Is.Not.Empty, $"{screen} に UI がある");
            var target = ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject);
            Assert.That(target, Is.Not.Null);
            ev.pointerPressRaycast = hits[0];
            ExecuteEvents.Execute(target, ev, ExecuteEvents.initializePotentialDrag);
            ExecuteEvents.Execute(target, ev, ExecuteEvents.pointerDownHandler);
            return target;
        }

        private static void Drag(GameObject target, Vector2 screen) =>
            ExecuteEvents.Execute(target, NewEvent(screen), ExecuteEvents.dragHandler);

        private static void PointerUp(GameObject target, Vector2 screen) =>
            ExecuteEvents.Execute(target, NewEvent(screen), ExecuteEvents.pointerUpHandler);

        private static PointerEventData NewEvent(Vector2 screen) =>
            new PointerEventData(EventSystem.current) { position = screen, pressPosition = screen, button = PointerEventData.InputButton.Left };

        private Vector2 S(float bx, float by) => Battle.BoardToScreen(new Vec2(bx, by));

        private IEnumerator WaitTurnEnd(float timeout = 10f)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (Battle != null && Battle.IsBusy && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Battle == null || !Battle.IsBusy, Is.True, "ターンの演出が終わる");
        }

        private IEnumerator StartBattle(Difficulty d)
        {
            yield return Click("Button_Start");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.DifficultySelect));
            yield return Click(d == Difficulty.Easy ? "Button_Easy" : d == Difficulty.Hard ? "Button_Hard" : "Button_Normal");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Battle));
        }

        /// <summary>EditMode テストと同じ「2段連鎖が起きる盤面」をバトルの盤面に書き込む。</summary>
        private void LoadMultiChainBoard()
        {
            var b = Battle.Session.Board;
            int[] col0 = { 0, 0, 4, 0, 1, 2, 3 };
            for (int r = 0; r < 7; r++) b[0, r] = col0[r];
            for (int c = 1; c < 7; c++)
                for (int r = 0; r < 7; r++)
                    b[c, r] = (c + r) % 2 == 0 ? 2 : 3;
            b[1, 0] = 1;
            b[2, 0] = 1;
            Battle.RefreshBoardView();
        }

        private Image FindImage(string name)
        {
            var img = _root.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == name);
            Assert.That(img, Is.Not.Null, name);
            return img;
        }

        private IEnumerable<Image> FindImages(string name) =>
            _root.GetComponentsInChildren<Image>(true).Where(i => i.name == name);

        // ------------------------------------------------------------ tests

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
            yield return StartBattle(Difficulty.Hard);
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
        public IEnumerator Defeating_three_enemies_shows_clear()
        {
            foreach (var e in _config.enemies) e.maxHp = 1;
            yield return StartBattle(Difficulty.Easy);
            var names = new List<string>();
            for (int i = 0; i < 3; i++)
            {
                Assert.That(_root.Current, Is.EqualTo(ScreenId.Battle));
                names.Add(Battle.EnemyNameLabel);
                var target = PointerDown(S(3.5f, 3.5f));
                PointerUp(target, S(3.5f, 3.5f));
                yield return WaitTurnEnd();
            }
            Assert.That(names, Is.EqualTo(new[] { "雑魚A", "雑魚B", "ボス" }));
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(_root.LastResultWasClear, Is.True);
            yield return Click("Button_Title");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
        }

        [UnityTest]
        public IEnumerator Player_hp_zero_shows_game_over_and_hp_carries_over_between_enemies()
        {
            _config.playerMaxHp = 30;
            _config.enemies[0] = new EnemyConfig("雑魚A", 1, 10, 1);
            _config.enemies[1] = new EnemyConfig("雑魚B", 9999, 10, 1);
            yield return StartBattle(Difficulty.Normal);

            // 1体目を一撃で倒す（敵の手番は無い）→ 自機 HP は満タンのまま
            var t = PointerDown(S(3.5f, 3.5f));
            PointerUp(t, S(3.5f, 3.5f));
            yield return WaitTurnEnd();
            Assert.That(Battle.EnemyNameLabel, Is.EqualTo("雑魚B"));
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
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Battle));
            Assert.That(Battle.PlayerHpLabel, Is.EqualTo("HP 30 / 30"), "リトライで最初から");
        }

        [UnityTest]
        public IEnumerator Empty_skin_draws_no_backgrounds_decorations_or_logo_text()
        {
            Assert.That(_root.Skin.titleBackground, Is.Null, "初期の Skin は空");
            Assert.That(_root.UICamera.clearFlags, Is.EqualTo(CameraClearFlags.Skybox), "カメラの背景は Unity の既定のまま");

            // タイトル・難易度選択・リザルトの背景、ロゴ、リザルト画像は描かない
            foreach (var bg in FindImages("Background")) Assert.That(bg.enabled, Is.False, bg.transform.parent.name + " の背景");
            Assert.That(FindImage("Logo").enabled, Is.False);
            var texts = _root.GetComponentsInChildren<Text>(true).Select(t => t.text).Where(t => !string.IsNullOrEmpty(t)).ToList();
            Assert.That(texts, Is.EquivalentTo(new[] { "スタート", "かんたん", "ふつう", "むずかしい", "リトライ", "タイトルへ" }),
                "タイトル～リザルトの文字はボタンのラベルだけ");

            // ボタンは Unity 標準 UI の見た目
            var buttons = _root.GetComponentsInChildren<Button>(true);
            Assert.That(buttons.Length, Is.EqualTo(6));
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
            Assert.That(_root.GetComponentsInChildren<Shadow>(true), Is.Empty, "Outline / Shadow を付けない");
            Assert.That(_root.GetComponentsInChildren<Text>(true).All(t => t.fontStyle == FontStyle.Normal), Is.True, "太字にしない");

            // リザルトは標準の文字で CLEAR / GAME OVER だけ
            _root.ShowResult(false);
            yield return null;
            Assert.That(FindImage("ResultImage").enabled, Is.False);
            Assert.That(_root.GetComponentsInChildren<Text>(false).Select(t => t.text).First(), Is.EqualTo("GAME OVER"));
        }

        [UnityTest]
        public IEnumerator Sprite_in_skin_slot_is_shown()
        {
            var tex = new Texture2D(4, 4);
            var sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            var skin = Object.Instantiate(_root.Skin);
            _disposables.AddRange(new Object[] { tex, sprite, skin });
            skin.battleBackground = sprite;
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
            yield return StartBattle(Difficulty.Hard);

            var target = PointerDown(S(0.4f, 1.3f));
            Drag(target, S(5.6f, 5.2f));
            yield return null;
            Assert.That(Battle.PreviewedCells.Count, Is.GreaterThan(5));
            Canvas.ForceUpdateCanvases();

            var dir = Environment.GetEnvironmentVariable("LBP_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Application.dataPath, "..", "Temp");
            Directory.CreateDirectory(dir);
            yield return SaveCapture(cam, rt, Path.Combine(dir, "battle_drawing_line.png"));

            PointerUp(target, S(5.6f, 5.2f));
            yield return WaitTurnEnd();
            yield return SaveCapture(cam, rt, Path.Combine(dir, "battle_after_turn.png"));

            _root.ShowTitle();
            yield return null;
            yield return SaveCapture(cam, rt, Path.Combine(dir, "title.png"));
            yield return Click("Button_Start");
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

        private static IEnumerator SaveCapture(Camera cam, RenderTexture rt, string path)
        {
            // 動的フォントの文字テクスチャが作り直された直後は文字がにじむので、数フレーム待ってから撮る
            for (int i = 0; i < 3; i++) yield return null;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            Debug.Log($"[LineBattle] screenshot saved: {Path.GetFullPath(path)}");
        }
    }
}
