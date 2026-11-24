using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    /// <summary>
    /// 消す時の「斬る」演出：線の太刀筋・ブロックの2分割・火花、連鎖の一閃、画像スロットでの差し替え、演出後の表示とロジックの一致。
    /// キャプチャ（コマ送り）は LBP_SCREENSHOT_DIR があればその下の slash/ に、無ければ Temp/slash/ に保存する。
    /// </summary>
    public class SlashEffectTests : PlayModeTestBase
    {
        /// <summary>盤面の左下から右上へ斜めに引く線（マス単位）。</summary>
        private static readonly Vector2 LineFrom = new Vector2(0.4f, 1.3f), LineTo = new Vector2(6.6f, 5.7f);

        private void UseRealTimes()
        {
            _config.clearTime = 0.25f;
            _config.fallTime = 0.3f;
            _config.chainPause = 0.15f;
            _slash.slashTime = 0.12f;
            _slash.cutTime = 0.08f;
            _slash.sparkLife = 0.22f;
        }

        private GameObject DrawLine(Vector2 from, Vector2 to)
        {
            var target = PointerDown(S(from.x, from.y));
            Drag(target, S((from.x + to.x) / 2, (from.y + to.y) / 2));
            Drag(target, S(to.x, to.y));
            PointerUp(target, S(to.x, to.y));
            return target;
        }

        private static bool HasColor(Texture2D tex, Color32 c)
        {
            foreach (var p in tex.GetPixels32())
                if (p.r == c.r && p.g == c.g && p.b == c.b && p.a == c.a) return true;
            return false;
        }

        [UnityTest]
        public IEnumerator Line_slash_runs_start_to_end_splits_blocks_with_sparks_and_view_matches_logic()
        {
            UseRealTimes();
            _config.enemies[0].maxHp = 500;
            yield return StartBattle(Difficulty.Normal);

            DrawLine(LineFrom, LineTo);
            Assert.That(Battle.IsBusy, Is.True);
            var state = Battle.Session.State;
            int enemyHp = state.EnemyHp, playerHp = state.PlayerHp;
            var boardAfterLogic = Battle.Session.Board.Snapshot();
            var lineCells = Battle.LastOutcome.Puzzle.LineCells;
            Assert.That(lineCells.Count, Is.GreaterThan(3));

            var slash = Battle.Slash;
            var edge = (Color32)_slash.slashEdgeColor;
            var sparkFade = (Color32)_slash.sparkFadeColor;
            bool sawStroke = false, sawSpark = false, sawSplit = false, firstCutBeforeLast = false;
            var cutOrder = new List<int>();
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Battle.IsBusy && Time.realtimeSinceStartup < deadline)
            {
                if (slash.ShowsPixels && HasColor(slash.PixelTexture, edge)) sawStroke = true;
                if (slash.ShowsPixels && HasColor(slash.PixelTexture, sparkFade)) sawSpark = true;
                if (slash.HalfCount >= 2) sawSplit = true;
                cutOrder.Add(lineCells.Count(c => Battle.BoardRect.Find($"Cells/Cell_{c.Col}_{c.Row}").localScale == Vector3.zero));
                // 演出中は線を引けない
                var t2 = PointerDown(S(3.5f, 3.5f));
                Drag(t2, S(6.5f, 3.5f));
                Assert.That(Battle.IsDragging, Is.False, "演出中は線を引き始めない");
                PointerUp(t2, S(6.5f, 3.5f));
                yield return null;
            }
            // 太刀筋が通った順に割れる：一度に全部ではなく、途中で一部だけ割れているフレームがある
            firstCutBeforeLast = cutOrder.Any(n => n > 0 && n < lineCells.Count);

            Assert.That(Battle.IsBusy, Is.False);
            Assert.That(sawStroke, Is.True, "ドットの太刀筋を描いた");
            Assert.That(sawSpark, Is.True, "火花のドットが散った");
            Assert.That(sawSplit, Is.True, "ブロックが2つに割れた");
            Assert.That(firstCutBeforeLast, Is.True, "始点から順に斬れていく");
            Assert.That(Battle.TurnsPlayed, Is.EqualTo(1), "演出中はターンが進まない");
            Assert.That(Battle.ShownBoard, Is.EqualTo(boardAfterLogic), "表示の盤面 = ロジックの盤面");
            Assert.That(Battle.ViewIsSettled, Is.True, "割れたブロック・太刀筋・火花が残っていない");
            Assert.That(slash.IsIdle, Is.True);
            Assert.That(Battle.EnemyHpLabel, Is.EqualTo($"HP {enemyHp} / 500"));
            Assert.That(Battle.PlayerHpLabel, Is.EqualTo($"HP {playerHp} / {state.PlayerMaxHp}"));
            Assert.That(Battle.AcceptsInput, Is.True);
        }

        [UnityTest]
        public IEnumerator Chain_clears_are_slashed_per_block()
        {
            UseRealTimes();
            _config.enemies[0].maxHp = 500;
            yield return StartBattle(Difficulty.Normal);
            LoadMultiChainBoard();

            var p = S(0.5f, 2.5f);
            var target = PointerDown(p);
            PointerUp(target, p);
            var boardAfterLogic = Battle.Session.Board.Snapshot();
            Assert.That(Battle.LastOutcome.Puzzle.ChainCount, Is.GreaterThanOrEqualTo(2));

            var slash = Battle.Slash;
            var edge = (Color32)_slash.slashEdgeColor;
            bool sawChainSlash = false, sawChainSplit = false;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Battle.IsBusy && Time.realtimeSinceStartup < deadline)
            {
                if (Battle.ChainLabel.Contains("連鎖"))
                {
                    if (slash.ShowsPixels && HasColor(slash.PixelTexture, edge)) sawChainSlash = true;
                    if (slash.HalfCount >= 6) sawChainSplit = true; // 3つ以上が、それぞれ2つに割れる
                }
                yield return null;
            }
            Assert.That(sawChainSlash, Is.True, "連鎖の消去にも一閃を描いた");
            Assert.That(sawChainSplit, Is.True, "連鎖で消えるブロックもそれぞれ割れた");
            Assert.That(Battle.ShownBoard, Is.EqualTo(boardAfterLogic));
            Assert.That(Battle.ViewIsSettled, Is.True);
        }

        private Sprite MakeSprite(Color c)
        {
            var tex = new Texture2D(8, 8) { filterMode = FilterMode.Point };
            var px = Enumerable.Repeat(c, 64).ToArray();
            tex.SetPixels(px);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            _disposables.Add(tex);
            _disposables.Add(s);
            return s;
        }

        [UnityTest]
        public IEnumerator Slash_and_spark_slots_replace_code_drawn_pixels()
        {
            UseRealTimes();
            _config.enemies[0].maxHp = 500;
            var slashA = MakeSprite(Color.red);
            var slashB = MakeSprite(Color.green);
            var cut = MakeSprite(Color.magenta);
            var spark = MakeSprite(Color.yellow);
            _slash.slashFrames = new[] { slashA, slashB };
            _slash.cutFrames = new[] { cut };
            _slash.sparkFrames = new[] { spark };
            yield return StartBattle(Difficulty.Normal);
            LoadMultiChainBoard();

            DrawLine(new Vector2(0.4f, 2.5f), new Vector2(6.6f, 2.5f));
            var slash = Battle.Slash;
            var seen = new HashSet<Sprite>();
            bool sawPixels = false, sawSplit = false;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Battle.IsBusy && Time.realtimeSinceStartup < deadline)
            {
                foreach (var img in slash.SpriteImages)
                    if (img != null && img.gameObject.activeInHierarchy) seen.Add(img.sprite);
                if (slash.ShowsPixels) sawPixels = true;
                if (slash.HalfCount >= 2) sawSplit = true;
                yield return null;
            }
            Assert.That(seen, Does.Contain(slashA), "太刀筋の1コマ目");
            Assert.That(seen, Does.Contain(slashB), "太刀筋の2コマ目（コマ送り）");
            Assert.That(seen, Does.Contain(spark), "火花の画像");
            Assert.That(seen, Does.Contain(cut), "連鎖の一閃の画像");
            Assert.That(sawPixels, Is.False, "画像が入っていればコードで描いた仮演出は出さない");
            Assert.That(sawSplit, Is.True, "割れ方はそのまま");
            Assert.That(Battle.ShownBoard, Is.EqualTo(Battle.Session.Board.Snapshot()));
            Assert.That(Battle.ViewIsSettled, Is.True);
        }

        // ------------------------------------------------------------ コマ送りキャプチャ

        private static Texture2D Grab(Camera cam, RenderTexture rt)
        {
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }

        /// <summary>時間を止めて撮り、盤面の所を切り抜いて返す（全体は path に保存）。</summary>
        private IEnumerator CaptureFrame(Camera cam, RenderTexture rt, string path, List<Texture2D> crops)
        {
            Time.timeScale = 0f;
            for (int i = 0; i < 2; i++) yield return null;
            var tex = Grab(cam, rt);
            Time.timeScale = 1f;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log($"[LineBattle] screenshot saved: {Path.GetFullPath(path)}");

            var p0 = Play.BoardToScreen(new LineBattle.Core.Vec2(0, 0));
            var p1 = Play.BoardToScreen(new LineBattle.Core.Vec2(7, 7));
            int x = Mathf.RoundToInt(p0.x), y = Mathf.RoundToInt(p0.y);
            int w = Mathf.RoundToInt(p1.x - p0.x), h = Mathf.RoundToInt(p1.y - p0.y);
            var crop = new Texture2D(w, h, TextureFormat.RGB24, false);
            crop.SetPixels(tex.GetPixels(x, y, w, h));
            crop.Apply();
            crops.Add(crop);
            Object.Destroy(tex);
        }

        /// <summary>切り抜いた盤面を cols 列に、半分の大きさ（最近傍）で並べた1枚。</summary>
        private static void SaveContactSheet(List<Texture2D> crops, int cols, string path)
        {
            int tw = crops[0].width / 2, th = crops[0].height / 2, gap = 8;
            int rows = (crops.Count + cols - 1) / cols;
            var sheet = new Texture2D(cols * tw + (cols + 1) * gap, rows * th + (rows + 1) * gap, TextureFormat.RGB24, false);
            var bg = Enumerable.Repeat(new Color32(40, 40, 40, 255), sheet.width * sheet.height).ToArray();
            sheet.SetPixels32(bg);
            for (int i = 0; i < crops.Count; i++)
            {
                int cx = gap + (i % cols) * (tw + gap);
                int cy = sheet.height - (gap + (i / cols + 1) * (th + gap)) + gap;
                for (int yy = 0; yy < th; yy++)
                    for (int xx = 0; xx < tw; xx++)
                        sheet.SetPixel(cx + xx, cy + yy, crops[i].GetPixel(xx * 2, yy * 2));
            }
            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Debug.Log($"[LineBattle] screenshot saved: {Path.GetFullPath(path)}");
            Object.Destroy(sheet);
        }

        [UnityTest]
        public IEnumerator Capture_slash_frames()
        {
            UseRealTimes();
            _config.enemies[0].maxHp = 500;
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            var dir = Path.Combine(ScreenshotDir(), "slash");
            Directory.CreateDirectory(dir);
            var crops = new List<Texture2D>();
            Time.captureFramerate = 60; // 1フレーム = 1/60 秒にそろえて、毎回同じコマを撮る
            try
            {
                yield return StartBattle(Difficulty.Normal);
                yield return null;

                // 線で斬る：離してから 1,2,4,6,9,13 フレーム目
                DrawLine(LineFrom, LineTo);
                int[] lineFrames = { 1, 2, 4, 6, 9, 13 };
                int f = 0, shot = 0;
                while (shot < lineFrames.Length)
                {
                    yield return null;
                    f++;
                    if (f != lineFrames[shot]) continue;
                    shot++;
                    yield return CaptureFrame(cam, rt, Path.Combine(dir, $"line_{shot}.png"), crops);
                }
                yield return WaitTurnEnd();

                // 連鎖の一閃：連鎖が始まってから 0,3,7 フレーム目
                LoadMultiChainBoard();
                var p = S(0.5f, 2.5f);
                PointerUp(PointerDown(p), p);
                float deadline = Time.realtimeSinceStartup + 10f;
                while (!(Battle.ChainLabel.Contains("連鎖") && Battle.Slash.HalfCount > 0) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(Battle.Slash.HalfCount, Is.GreaterThan(0), "連鎖の一閃が始まった");
                int[] chainFrames = { 0, 3, 7 };
                f = 0;
                shot = 0;
                while (shot < chainFrames.Length)
                {
                    if (f == chainFrames[shot])
                    {
                        shot++;
                        yield return CaptureFrame(cam, rt, Path.Combine(dir, $"chain_{shot}.png"), crops);
                    }
                    yield return null;
                    f++;
                }
                yield return WaitTurnEnd();

                SaveContactSheet(crops, 3, Path.Combine(dir, "contact_sheet.png"));
            }
            finally
            {
                Time.captureFramerate = 0;
                Time.timeScale = 1f;
                cam.targetTexture = null;
                Object.Destroy(rt);
                foreach (var c in crops) Object.Destroy(c);
            }
        }
    }
}
