using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LineBattle.Tests
{
    /// <summary>背景のドット絵：全画面に出ること、文字の後ろの明るさ、16:9 でない画面で端まで埋まること。</summary>
    public class BackgroundTests : PlayModeTestBase
    {
        private readonly Dictionary<Texture, Texture2D> _copies = new Dictionary<Texture, Texture2D>();

        [SetUp]
        public void ClearCopies() => _copies.Clear();

        private Texture2D Readable(Texture tex)
        {
            if (_copies.TryGetValue(tex, out var copy)) return copy;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            copy = new Texture2D(tex.width, tex.height, TextureFormat.RGB24, false);
            copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
            copy.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            _disposables.Add(copy);
            return _copies[tex] = copy;
        }

        private static float ContrastWithWhite(Color c)
        {
            float L(float v) => v <= 0.04045f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 1.05f / (0.2126f * L(c.r) + 0.7152f * L(c.g) + 0.0722f * L(c.b) + 0.05f);
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private void AssertScreen(string what, params (string name, Sprite sprite)[] expected)
        {
            Canvas.ForceUpdateCanvases();
            var shown = new List<Image>();
            foreach (var (name, sprite) in expected)
            {
                var bg = _root.GetComponentsInChildren<Image>(false).Single(i => i.name == name
                    && i.transform.parent.GetComponent<Selectable>() == null && i.isActiveAndEnabled && i.canvasRenderer.GetInheritedAlpha() > 0f);
                Assert.That(sprite, Is.Not.Null, what);
                Assert.That(bg.sprite, Is.SameAs(sprite), what);
                Assert.That(bg.rectTransform.sizeDelta, Is.EqualTo(sprite.rect.size), what + " 等倍で出る");
                Assert.That(bg.raycastTarget, Is.False, what);
                shown.Add(bg);
            }
            float min = float.MaxValue;
            string at = "";
            foreach (var t in _root.GetComponentsInChildren<Text>(false).Where(t => t.isActiveAndEnabled && t.text != "" && t.color == Color.white
                && t.canvasRenderer.GetInheritedAlpha() > 0f))
            {
                var area = WorldRect(t.rectTransform);
                foreach (var bg in shown)
                {
                    var r = WorldRect(bg.rectTransform);
                    var tex = Readable(bg.sprite.texture);
                    int x0 = Mathf.Clamp((int)((area.xMin - r.xMin) / r.width * tex.width), 0, tex.width), x1 = Mathf.Clamp((int)((area.xMax - r.xMin) / r.width * tex.width), 0, tex.width);
                    int y0 = Mathf.Clamp((int)((area.yMin - r.yMin) / r.height * tex.height), 0, tex.height), y1 = Mathf.Clamp((int)((area.yMax - r.yMin) / r.height * tex.height), 0, tex.height);
                    for (int y = y0; y < y1; y += 2)
                        for (int x = x0; x < x1; x += 2)
                        {
                            float c = ContrastWithWhite(tex.GetPixel(x, y));
                            if (c >= min) continue;
                            min = c;
                            at = t.text;
                        }
                }
            }
            Debug.Log($"[Background] {what}：白い文字との最小のコントラスト比 {(min < float.MaxValue ? min.ToString("0.0") : "（文字なし）")}（{at}）");
            Assert.That(min, Is.GreaterThanOrEqualTo(4.5f), $"{what} {at}");
        }

        [UnityTest]
        public IEnumerator Every_screen_shows_its_background_behind_readable_text()
        {
            var s = _root.Skin;
            AssertScreen("タイトル", ("Background", s.titleBackground));
            yield return Click("Button_ScoreAttack");
            AssertScreen("難易度選択", ("Background", s.titleBackground));
            yield return Click("Button_Normal");
            AssertScreen("キャラ選択", ("Background", s.characterSelectBackground));
            yield return Click("Button_CharacterDecide");
            AssertScreen("確認", ("Background", s.tutorialConfirmBackground));
            yield return Click("Button_TutorialYes");
            AssertScreen("チュートリアル（スコアアタック）", ("ScoreZoneBackground", s.scoreZoneBackground), ("PuzzleBackground", s.puzzleBackground));
            _root.ShowTitle();
            yield return OpenConfirm(GameMode.Battle, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            AssertScreen("チュートリアル（バトル）", ("BattleBackground", s.battleBackground), ("PuzzleBackground", s.puzzleBackground));
            _root.ShowTitle();
            yield return StartScoreAttack(Difficulty.Normal);
            AssertScreen("スコアアタック", ("ScoreZoneBackground", s.scoreZoneBackground), ("PuzzleBackground", s.puzzleBackground));
            yield return Click("Button_Pause");
            AssertScreen("一時停止", ("PauseBackground", s.pauseBackground));
            yield return Click("Button_PauseSettings");
            AssertScreen("一時停止からの設定", ("Background", s.settingsBackground));
            yield return Click("Button_SettingsBack");
            yield return Click("Button_PauseTitle");
            yield return StartBattle(Difficulty.Normal);
            AssertScreen("バトル", ("BattleBackground", s.battleBackground), ("PuzzleBackground", s.puzzleBackground));
            _root.ShowResult(true, new PlayStats());
            AssertScreen("リザルト（クリア）", ("Background", s.titleBackground));
            _root.ShowResult(false, new PlayStats());
            AssertScreen("リザルト（ゲームオーバー）", ("Background", s.titleBackground));
            _root.ShowScoreResult(120, new PlayStats());
            AssertScreen("リザルト（スコアアタック）", ("Background", s.titleBackground));
            _root.ShowTitle();
            yield return Click("Button_Settings");
            AssertScreen("設定", ("Background", s.settingsBackground));
            yield return Click("Button_SettingsBack");
            yield return Click("Button_Credits");
            AssertScreen("クレジット", ("Background", s.creditsBackground));
        }

        [UnityTest]
        public IEnumerator Edges_of_background_fill_screens_that_are_not_16_to_9()
        {
            var cam = _root.UICamera;
            foreach (var res in new[] { new Vector2Int(1600, 1200), new Vector2Int(2560, 1080) })
            {
                var rt = new RenderTexture(res.x, res.y, 24);
                cam.targetTexture = rt;
                yield return null;
                yield return null;
                foreach (var screen in new[] { "タイトル", "バトル" })
                {
                    _root.ShowTitle();
                    if (screen == "バトル") yield return StartBattle(Difficulty.Normal);
                    for (int i = 0; i < 3; i++) yield return null;
                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    RenderTexture.active = prev;
                    _disposables.Add(tex);

                    var left = Readable((screen == "バトル" ? _root.Skin.battleBackground : _root.Skin.titleBackground).texture);
                    var right = Readable((screen == "バトル" ? _root.Skin.puzzleBackground : _root.Skin.titleBackground).texture);
                    foreach (var (x, y, src, sx, sy) in new[]
                    {
                        (0, 0, left, 0, 0), (0, res.y - 1, left, 0, left.height - 1),
                        (res.x - 1, 0, right, right.width - 1, 0), (res.x - 1, res.y - 1, right, right.width - 1, right.height - 1),
                    })
                    {
                        Color32 a = tex.GetPixel(x, y), b = src.GetPixel(sx, sy);
                        Assert.That(Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b), Is.LessThanOrEqualTo(3), $"{res} {screen} ({x}, {y}) {a} {b}");
                    }
                }
                _root.ShowTitle();
                cam.targetTexture = null;
                Object.Destroy(rt);
            }
        }
    }
}
