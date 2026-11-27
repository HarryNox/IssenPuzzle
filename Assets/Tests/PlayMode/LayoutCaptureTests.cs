using System.Collections;
using System.IO;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    /// <summary>
    /// 解像度・縦横比を変えてもレイアウトが崩れない（1920x1080 の枠が画面に収まり、はみ出さない）ことの確認と、
    /// 一時停止・リザルト・難易度選択のハイスコアなどのキャプチャ。
    /// LBP_SCREENSHOT_DIR があればそこへ、無ければ Temp/ へ保存する（解像度違いは resolutions/ の下）。
    /// </summary>
    public class LayoutCaptureTests : PlayModeTestBase
    {
        private static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1280, 720),
            new Vector2Int(1920, 1080),
            new Vector2Int(2560, 1440),
            new Vector2Int(1600, 1200), // 4:3
            new Vector2Int(2560, 1080), // 21:9
        };

        /// <summary>ステージ（1920x1080 の枠）の四隅が描画先のどこに来るか。</summary>
        private Rect StageOnScreen(Camera cam)
        {
            var stage = (RectTransform)_root.Canvas.transform.Find("Stage");
            var corners = new Vector3[4];
            stage.GetWorldCorners(corners);
            var a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            var b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        private void AssertStageFits(Camera cam, int w, int h, string what)
        {
            Canvas.ForceUpdateCanvases();
            var r = StageOnScreen(cam);
            string at = $"{w}x{h} {what}: stage={r}";
            Assert.That(r.width / r.height, Is.EqualTo(16f / 9f).Within(0.01f), "16:9 のまま（伸び縮みしない）" + at);
            Assert.That(r.xMin, Is.GreaterThanOrEqualTo(-1f), "左にはみ出さない " + at);
            Assert.That(r.yMin, Is.GreaterThanOrEqualTo(-1f), "下にはみ出さない " + at);
            Assert.That(r.xMax, Is.LessThanOrEqualTo(w + 1f), "右にはみ出さない " + at);
            Assert.That(r.yMax, Is.LessThanOrEqualTo(h + 1f), "上にはみ出さない " + at);
            bool fitsWidth = Mathf.Abs(r.width - w) < 2f, fitsHeight = Mathf.Abs(r.height - h) < 2f;
            Assert.That(fitsWidth || fitsHeight, Is.True, "画面いっぱいに収まる（足りない側は帯）" + at);
            Assert.That(r.center.x, Is.EqualTo(w / 2f).Within(1f), "左右の中央 " + at);
            Assert.That(r.center.y, Is.EqualTo(h / 2f).Within(1f), "上下の中央 " + at);
        }

        [UnityTest]
        public IEnumerator Layout_fits_every_resolution_and_aspect_ratio()
        {
            var cam = _root.UICamera;
            var dir = Path.Combine(ScreenshotDir(), "resolutions");
            Directory.CreateDirectory(dir);
            _config.scoreAttackTurns = 2;

            foreach (var res in Resolutions)
            {
                var rt = new RenderTexture(res.x, res.y, 24);
                cam.targetTexture = rt;
                yield return null;
                yield return null;
                string prefix = Path.Combine(dir, $"{res.x}x{res.y}_");

                _root.ShowTitle();
                yield return null;
                AssertStageFits(cam, res.x, res.y, "タイトル");
                yield return SaveCapture(cam, rt, prefix + "title.png");

                yield return StartBattle(Difficulty.Normal);
                yield return Tap(3, 3);
                AssertStageFits(cam, res.x, res.y, "バトル");
                // 盤面の四隅のマスが、画面上で正方形のまま
                var p0 = Play.BoardToScreen(new Vec2(0, 0));
                var p1 = Play.BoardToScreen(new Vec2(7, 7));
                Assert.That(Mathf.Abs(p1.x - p0.x), Is.EqualTo(Mathf.Abs(p1.y - p0.y)).Within(1f), "盤面は正方形のまま");
                yield return SaveCapture(cam, rt, prefix + "battle.png");

                yield return Click("Button_Pause");
                AssertStageFits(cam, res.x, res.y, "一時停止");
                yield return SaveCapture(cam, rt, prefix + "pause.png");
                yield return Click("Button_PauseTitle");

                yield return StartScoreAttack(Difficulty.Normal);
                yield return Tap(3, 3);
                yield return Tap(2, 2);
                Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
                AssertStageFits(cam, res.x, res.y, "リザルト");
                yield return SaveCapture(cam, rt, prefix + "score_result.png");
                _root.ShowTitle();
                yield return null;

                cam.targetTexture = null;
                Object.Destroy(rt);
            }
        }

        [UnityTest]
        public IEnumerator Capture_pause_results_and_high_scores()
        {
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            yield return null;
            yield return null;
            var dir = ScreenshotDir();
            _config.scoreAttackTurns = 3;

            yield return StartScoreAttack(Difficulty.Normal);
            yield return Tap(3, 3);
            yield return Click("Button_Pause");
            yield return SaveCapture(cam, rt, Path.Combine(dir, "pause.png"));
            yield return Click("Button_PauseSettings");
            yield return SaveCapture(cam, rt, Path.Combine(dir, "pause_settings.png"));
            yield return Click("Button_SettingsBack");
            yield return Click("Button_PauseResume");
            Play.LoadBoard(TutorialBoards.Chain(Play.PuzzleBoard.ColorCount));
            yield return Tap(TutorialBoards.ChainTarget.Col, TutorialBoards.ChainTarget.Row);
            yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            yield return SaveCapture(cam, rt, Path.Combine(dir, "score_attack_result_stats.png"));

            yield return Click("Button_Title");
            _store.SetInt(HighScoreStore.Key(Difficulty.Easy), 321);
            _store.SetInt(HighScoreStore.Key(Difficulty.Hard), 123);
            yield return Click("Button_ScoreAttack");
            yield return SaveCapture(cam, rt, Path.Combine(dir, "difficulty_select_high_scores.png"));

            _root.ShowTitle();
            yield return null;
            _config.enemies = new[] { new EnemyConfig("弱い敵", 1, 1, 9) };
            yield return StartBattle(Difficulty.Normal);
            yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            yield return SaveCapture(cam, rt, Path.Combine(dir, "battle_result_stats.png"));

            cam.targetTexture = null;
            Object.Destroy(rt);
        }
    }
}
