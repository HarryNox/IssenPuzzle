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
    /// <summary>PlayMode テストの共通部分（Main シーンを読む・ボタンを押す・線を引く操作の模擬・キャプチャ）。</summary>
    public abstract class PlayModeTestBase
    {
        protected GameRoot _root;
        protected GameConfig _config;
        protected MemoryStore _store;
        protected SlashEffectConfig _slash;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // PlayerPrefs（ユーザーの保存データ）を触らないよう、メモリ上の保存先に差し替えてからシーンを読む
            _store = new MemoryStore();
            GameRoot.StoreOverride = _store;
            AudioListener.volume = 0f; // テスト中に BGM をスピーカーから出さない（AudioSource の音量には影響しない）
            yield return LoadMain();
        }

        /// <summary>Main シーンを読み直す（同じ保存先のまま＝アプリの再起動に相当）。</summary>
        protected IEnumerator LoadMain()
        {
            if (_config != null) Object.Destroy(_config);
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
            yield return null;
            _root = Object.FindAnyObjectByType<GameRoot>();
            Assert.That(_root, Is.Not.Null, "Main シーンに GameRoot がある");
            Assert.That(_root.Skin, Is.Not.Null, "シーンの GameRoot に Skin がつながっている");
            Assert.That(_root.DefaultUISprite, Is.Not.Null, "シーンの GameRoot に Unity 標準のボタン画像がつながっている");
            _config = Object.Instantiate(_root.Config);
            _config.randomSeed = 1234;
            _config.SetAllAnimationTimes(0f);
            _config.specialGaugeMax = 1000000;
            _root.Config = _config;
            // 斬る演出の設定も写しを使い、時間を 0 にする（Resources の SlashEffect.asset には触らない）
            SlashEffectConfig.Override = null;
            if (_slash != null) Object.Destroy(_slash);
            _slash = Object.Instantiate(SlashEffectConfig.Current);
            _slash.SetAllTimes(0f);
            SlashEffectConfig.Override = _slash;
        }

        protected readonly List<Object> _disposables = new List<Object>();

        /// <summary>UI の画像・フォントを全部空にした Skin の写し（ブロック・キャラ・敵・カーソルはそのまま）。</summary>
        protected SkinConfig SkinWithoutUI()
        {
            var skin = Object.Instantiate(_root.Skin);
            _disposables.Add(skin);
            foreach (var f in typeof(SkinConfig).GetFields())
            {
                if (f.FieldType == typeof(Sprite) || f.FieldType == typeof(Font)) f.SetValue(skin, null);
                else if (f.FieldType == typeof(ButtonSprites)) f.SetValue(skin, new ButtonSprites());
            }
            return skin;
        }

        [TearDown]
        public void TearDown()
        {
            GameRoot.StoreOverride = null;
            GameRoot.SkinOverride = null;
            AudioListener.volume = 1f;
            SlashEffectConfig.Override = null;
            if (_slash != null) Object.Destroy(_slash);
            if (_config != null) Object.Destroy(_config);
            foreach (var o in _disposables) if (o != null) Object.Destroy(o);
            _disposables.Clear();
        }

        // ------------------------------------------------------------ helpers

        protected BattleScreen Battle => _root.Battle;
        protected PuzzleScreen Play => _root.Play;

        protected IEnumerator Click(string buttonName)
        {
            var b = _root.FindButton(buttonName);
            Assert.That(b, Is.Not.Null, buttonName);
            Assert.That(b.gameObject.activeInHierarchy, Is.True, buttonName + " が表示されている");
            b.onClick.Invoke();
            yield return null;
        }

        /// <summary>画面座標でマウスを押す。EventSystem のレイキャストで当たった物に送る（実際の入力と同じ経路）。</summary>
        protected static GameObject PointerDown(Vector2 screen)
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

        protected static void Drag(GameObject target, Vector2 screen) =>
            ExecuteEvents.Execute(target, NewEvent(screen), ExecuteEvents.dragHandler);

        protected static void PointerUp(GameObject target, Vector2 screen) =>
            ExecuteEvents.Execute(target, NewEvent(screen), ExecuteEvents.pointerUpHandler);

        protected static PointerEventData NewEvent(Vector2 screen) =>
            new PointerEventData(EventSystem.current) { position = screen, pressPosition = screen, button = PointerEventData.InputButton.Left };

        protected Vector2 S(float bx, float by) => Play.BoardToScreen(new Vec2(bx, by));

        protected IEnumerator WaitTurnEnd(float timeout = 10f)
        {
            var play = Play;
            float deadline = Time.realtimeSinceStartup + timeout;
            while (play != null && play.IsBusy && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(play == null || !play.IsBusy, Is.True, "ターンの演出が終わる");
            yield return null;
        }

        /// <summary>盤面のマス (col,row) を押してすぐ離し、ターンの終わりまで待つ。</summary>
        protected IEnumerator Tap(int col, int row)
        {
            var p = S(col + 0.5f, row + 0.5f);
            var target = PointerDown(p);
            PointerUp(target, p);
            yield return WaitTurnEnd();
        }

        protected static string DifficultyButton(Difficulty d) =>
            d == Difficulty.Easy ? "Button_Easy" : d == Difficulty.Hard ? "Button_Hard" : "Button_Normal";

        /// <summary>タイトル → モード → 難易度 →（キャラ選択が出たら、初期選択のまま決定）→「チュートリアルをプレイする？」まで。</summary>
        protected IEnumerator OpenConfirm(GameMode mode, Difficulty d)
        {
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
            yield return Click(mode == GameMode.Battle ? "Button_Battle" : "Button_ScoreAttack");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.DifficultySelect));
            yield return Click(DifficultyButton(d));
            if (_root.Current == ScreenId.CharacterSelect) yield return Click("Button_CharacterDecide");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.TutorialConfirm), "モードを始める前に毎回確認を出す");
        }

        /// <summary>タイトルからバトルを、チュートリアル「しない」で始める。</summary>
        protected IEnumerator StartBattle(Difficulty d)
        {
            yield return OpenConfirm(GameMode.Battle, d);
            yield return Click("Button_TutorialNo");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Battle));
        }

        /// <summary>タイトルからスコアアタックを、チュートリアル「しない」で始める。</summary>
        protected IEnumerator StartScoreAttack(Difficulty d)
        {
            yield return OpenConfirm(GameMode.ScoreAttack, d);
            yield return Click("Button_TutorialNo");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.ScoreAttack));
        }

        /// <summary>EditMode テストと同じ「2段連鎖が起きる盤面」をバトルの盤面に書き込む。</summary>
        protected void LoadMultiChainBoard()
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

        protected GameCursor Gc => _root.GameCursor;

        /// <summary>設定画面のトグルをマウスでクリックしたのと同じ経路で押す。</summary>
        protected static void ClickToggle(Toggle t)
        {
            Assert.That(t.gameObject.activeInHierarchy, Is.True, t.name + " が表示されている");
            var ev = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(t.gameObject, ev, ExecuteEvents.pointerClickHandler);
        }

        /// <summary>カーソルの Overlay キャンバスはカメラの描画に写らないので、撮る間だけ UI カメラで描く。</summary>
        protected void DrawCursorWithCamera(Camera cam)
        {
            Gc.Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Gc.Canvas.worldCamera = cam;
            Gc.Canvas.planeDistance = 1f; // 画面の UI（10）より手前
        }

        /// <summary>トグルの少し右下を指す位置（画面のピクセル）。</summary>
        protected static Vector2 PointAtRightBottom(Camera cam, Toggle t)
        {
            var corners = new Vector3[4];
            ((RectTransform)t.transform).GetWorldCorners(corners);
            return RectTransformUtility.WorldToScreenPoint(cam, corners[3]) + new Vector2(-12, 12);
        }

        protected Image FindImage(string name)
        {
            var img = _root.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == name);
            Assert.That(img, Is.Not.Null, name);
            return img;
        }

        protected Text FindText(string name)
        {
            var t = _root.GetComponentsInChildren<Text>(true).FirstOrDefault(x => x.name == name);
            Assert.That(t, Is.Not.Null, name);
            return t;
        }

        /// <summary>リザルトの 1 行が、画像（Skin に入っている物）で出ていて文字は空。</summary>
        protected void AssertResultImage(string image, string text, Sprite expected)
        {
            Assert.That(expected, Is.Not.Null, image);
            Assert.That(FindImage(image).enabled, Is.True, image);
            Assert.That(FindImage(image).sprite, Is.SameAs(expected), image);
            Assert.That(FindText(text).text, Is.EqualTo(""), text);
        }

        protected IEnumerable<Image> FindImages(string name) =>
            _root.GetComponentsInChildren<Image>(true).Where(i => i.name == name);

        protected static string ScreenshotDir()
        {
            var dir = Environment.GetEnvironmentVariable("LBP_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Application.dataPath, "..", "Temp");
            Directory.CreateDirectory(dir);
            return dir;
        }

        protected static IEnumerator SaveCapture(Camera cam, RenderTexture rt, string path)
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
