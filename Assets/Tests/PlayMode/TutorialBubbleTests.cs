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
    /// <summary>チュートリアルの「左上のキャラ＋右の吹き出し」：両キャラ・両モードの表示、文の更新、重なり・はみ出し、差し替え、キャプチャ。</summary>
    public class TutorialBubbleTests : PlayModeTestBase
    {
        private TutorialGuide Guide => _root.TutorialGuide;

        private IEnumerator StartTutorial(GameMode mode, int character)
        {
            _root.Settings.SetCharacterIndex(character);
            yield return OpenConfirm(mode, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Tutorial));
        }

        /// <summary>ステージ（1920x1080）の座標での四角。</summary>
        private Rect StageRect(RectTransform rt)
        {
            var stage = (RectTransform)_root.Canvas.transform.Find("Stage");
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 a = stage.InverseTransformPoint(corners[0]), b = stage.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(a.x - stage.rect.xMin, a.y - stage.rect.yMin, b.x - stage.rect.xMin, b.y - stage.rect.yMin);
        }

        /// <summary>文字が実際に占める四角（Overflow の文字も含む）。</summary>
        private Rect TextRect(Text t)
        {
            var r = StageRect(t.rectTransform);
            float w = t.horizontalOverflow == HorizontalWrapMode.Wrap ? r.width : t.preferredWidth;
            return new Rect(r.center.x - w / 2, r.center.y - t.preferredHeight / 2, w, t.preferredHeight);
        }

        private void AssertLayout(string what)
        {
            Canvas.ForceUpdateCanvases();
            var bubble = StageRect(Guide.Bubble.Body.rectTransform);
            var tail = StageRect(Guide.Bubble.Tail.rectTransform);
            var body = StageRect(Play.PlayerView.Body.rectTransform);
            var board = StageRect(Play.BoardRect);
            var all = Rect.MinMaxRect(tail.xMin, bubble.yMin, bubble.xMax, bubble.yMax);

            // 左上のキャラ、その右に吹き出し
            Assert.That(body.xMin >= 0 && body.yMax <= 1080, Is.True, what + " キャラが画面内 " + body);
            Assert.That(body.xMax, Is.LessThanOrEqualTo(PuzzleScreen.BattleZoneWidth), what + " キャラは左ゾーンの中");
            Assert.That(body.center.x < 480 && body.center.y > 700, Is.True, what + " キャラは左上");
            Assert.That(bubble.xMin, Is.GreaterThanOrEqualTo(body.xMax), what + " 吹き出しはキャラの右");
            Assert.That(tail.xMin, Is.LessThan(bubble.xMin), what + " しっぽはキャラの側");
            Assert.That(tail.yMin >= bubble.yMin && tail.yMax <= bubble.yMax, Is.True, what + " しっぽは枠の高さの中");
            Assert.That(tail.center.y, Is.EqualTo(body.center.y).Within(4f), what + " しっぽはキャラの高さ");
            Assert.That(tail.xMax - bubble.xMin, Is.EqualTo(SpeechBubbleView.Dot).Within(0.1f), what + " しっぽは枠とつながる");

            // 吹き出しは盤面・画面外・ほかの文字・ボタンに重ならない
            Assert.That(all.yMax, Is.LessThanOrEqualTo(1080f), what);
            Assert.That(all.Overlaps(board), Is.False, what + $" 盤面と重ならない {all} {board}");
            foreach (var t in _root.GetComponentsInChildren<Text>(false).Where(t => t != Guide.Bubble.Text && t.text != ""))
            {
                Assert.That(all.Overlaps(TextRect(t)), Is.False, what + $" 「{t.text}」と吹き出しが重ならない");
                Assert.That(body.Overlaps(TextRect(t)), Is.False, what + $" 「{t.text}」とキャラが重ならない");
            }
            foreach (var b in _root.GetComponentsInChildren<Button>(false))
            {
                var r = StageRect((RectTransform)b.transform);
                Assert.That(all.Overlaps(r) || board.Overlaps(r), Is.False, what + " " + b.name);
            }
            foreach (var name in new[] { "Enemy", "EnemyHpBar", "PlayerHpBar" })
            {
                var img = _root.GetComponentsInChildren<Image>(false).FirstOrDefault(i => i.name == name);
                if (img == null) continue;
                var r = StageRect(img.rectTransform);
                Assert.That(bubble.Overlaps(r) || tail.Overlaps(r), Is.False, what + " " + name); // しっぽは枠の左に出ているだけなので別々に見る
            }

            // 文字は枠の中
            var text = Guide.Bubble.Text;
            var inner = StageRect(text.rectTransform);
            Assert.That(inner.xMin >= bubble.xMin + 12 && inner.xMax <= bubble.xMax - 12, Is.True, what + " 文字の欄は枠の縁より内側");
            Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(inner.height + 0.5f), what + " 文字が枠からはみ出さない");
            Assert.That(text.cachedTextGenerator.characterCountVisible, Is.GreaterThanOrEqualTo(text.text.Length), what + " 全部の文字が出ている");
            foreach (var line in text.cachedTextGenerator.lines.Where(l => l.startCharIdx < text.text.Length))
                Assert.That("、。）」ー".IndexOf(text.text[line.startCharIdx]), Is.LessThan(0), what + " 句読点・閉じカッコが行の頭に来ない");
        }

        private IEnumerator WalkSteps(GameMode mode, System.Func<int, IEnumerator> onStep)
        {
            var steps = _root.Tutorial.Steps(mode);
            Assert.That(steps.Length, Is.EqualTo(4));
            for (int i = 0; i < 4; i++)
            {
                Assert.That(Guide.Progress.Index, Is.EqualTo(i));
                Assert.That(Guide.Bubble.Text.text.Replace("\n", ""), Is.EqualTo(steps[i].message), $"ステップ {i + 1} の文が吹き出しに出る");
                yield return onStep(i);
                if (i == 0) yield return Tap(3, 3);
                else if (i == 2) yield return Tap(TutorialBoards.ChainTarget.Col, TutorialBoards.ChainTarget.Row);
                else yield return Click("Button_TutorialNext");
            }
            Assert.That(_root.Current, Is.EqualTo(mode == GameMode.Battle ? ScreenId.Battle : ScreenId.ScoreAttack));
        }

        [UnityTest]
        public IEnumerator Chosen_character_talks_in_a_bubble_through_every_step(
            [Values(GameMode.ScoreAttack, GameMode.Battle)] GameMode mode, [Values(0, 1)] int character)
        {
            yield return StartTutorial(mode, character);
            var c = _root.Skin.characters[character];
            yield return WalkSteps(mode, i => Check(i));

            IEnumerator Check(int i)
            {
                var view = Play.PlayerView;
                Assert.That(view.Body.sprite, Is.SameAs(c.idle), $"{c.displayName} の待機ポーズ");
                Assert.That(view.Ball.enabled && view.Ball.sprite == c.ball, Is.True);
                float scale = view.Body.rectTransform.sizeDelta.x / c.idle.rect.width;
                Assert.That(scale, Is.EqualTo(Mathf.Round(scale)).And.GreaterThanOrEqualTo(2f), "整数倍");
                if (mode == GameMode.Battle) Assert.That(Battle.PlayerNameLabel, Is.EqualTo(c.displayName));
                AssertLayout($"{mode} {c.displayName} ステップ {i + 1}");
                yield break;
            }

            // 本編はふだんの位置・大きさに戻る（吹き出しは無い）
            Assert.That(Play.PlayerView.Body.rectTransform.sizeDelta.x, Is.EqualTo(336f));
            Assert.That(Play.PlayerView.Body.rectTransform.anchoredPosition.y, Is.LessThan(540f));
            if (mode == GameMode.Battle) Assert.That(Battle.PlayerNameLabel, Is.EqualTo(new[] { "サクラ", "ワカバ" }[character]), "本編の名前");
            Assert.That(_root.GetComponentsInChildren<SpeechBubbleView>(true).Where(b => b.gameObject.activeInHierarchy), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Empty_slots_use_dot_bubble_and_long_text_shrinks_to_fit()
        {
            GameRoot.SkinOverride = SkinWithoutUI();
            yield return LoadMain();
            Assert.That(_root.Skin.tutorialBubble, Is.Null);
            var cfg = ScriptableObject.CreateInstance<TutorialConfig>();
            _disposables.Add(cfg);
            cfg.battleSteps = new[]
            {
                new TutorialStep(TutorialAction.Next, "短い文"),
                new TutorialStep(TutorialAction.Next, string.Concat(Enumerable.Repeat("とても長い案内文です。", 22))),
            };
            _root.Tutorial = cfg;
            yield return StartTutorial(GameMode.Battle, 0);
            var body = Guide.Bubble.Body;
            Assert.That(body.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point), "にじまない");
            Assert.That(body.type, Is.EqualTo(Image.Type.Sliced), "9 スライスで伸びる");
            Assert.That(1f / (body.pixelsPerUnitMultiplier * body.sprite.pixelsPerUnit / _root.Canvas.referencePixelsPerUnit),
                Is.EqualTo(SpeechBubbleView.Dot).Within(1e-3), "1 ドット = 4px");
            Assert.That(body.raycastTarget, Is.False);
            float shortHeight = body.rectTransform.sizeDelta.y;
            int size = Guide.Bubble.Text.fontSize;
            AssertLayout("短い文");
            yield return Click("Button_TutorialNext");
            Assert.That(body.rectTransform.sizeDelta.y, Is.GreaterThan(shortHeight), "長い文では下へ伸びる");
            Assert.That(Guide.Bubble.Text.fontSize, Is.LessThan(size), "それでも収まらない時は文字を小さくする");
            AssertLayout("長い文");
            Assert.That(_root.GetComponentsInChildren<Shadow>(true), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Bubble_images_in_skin_replace_the_dot_bubble()
        {
            var tex = new Texture2D(16, 16) { filterMode = FilterMode.Point };
            var sliced = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 50f, 0, SpriteMeshType.FullRect, Vector4.one * 4);
            var tail = Sprite.Create(tex, new Rect(0, 0, 7, 11), new Vector2(0.5f, 0.5f));
            var skin = Object.Instantiate(_root.Skin);
            _disposables.AddRange(new Object[] { tex, sliced, tail, skin });
            skin.tutorialBubble = sliced;
            skin.tutorialBubbleTail = tail;
            _root.Skin = skin;
            yield return StartTutorial(GameMode.ScoreAttack, 0);
            var bubble = Guide.Bubble;
            Assert.That(bubble.Body.sprite, Is.SameAs(sliced));
            Assert.That(bubble.Body.pixelsPerUnitMultiplier * 50f / _root.Canvas.referencePixelsPerUnit, Is.EqualTo(1f / SpeechBubbleView.Dot).Within(1e-4));
            Assert.That(bubble.Tail.sprite, Is.SameAs(tail));
            Assert.That(bubble.Tail.rectTransform.sizeDelta, Is.EqualTo(new Vector2(28, 44)), "しっぽも 4 倍");
            AssertLayout("差し替え");
        }

        [UnityTest]
        public IEnumerator Bubble_fits_at_other_resolutions()
        {
            var cam = _root.UICamera;
            foreach (var res in new[] { new Vector2Int(1280, 720), new Vector2Int(960, 540), new Vector2Int(1600, 1200), new Vector2Int(2560, 1440) })
            {
                var rt = new RenderTexture(res.x, res.y, 24);
                cam.targetTexture = rt;
                yield return null;
                yield return null;
                yield return StartTutorial(GameMode.Battle, 0);
                yield return WalkSteps(GameMode.Battle, i => Check($"{res} ステップ {i + 1}"));
                _root.ShowTitle();
                cam.targetTexture = null;
                yield return null;
                Object.Destroy(rt);
            }

            // 表示中に倍率が変わっても並べ直す
            yield return StartTutorial(GameMode.Battle, 0);
            var small = new RenderTexture(1280, 720, 24);
            cam.targetTexture = small;
            yield return null;
            yield return null;
            AssertLayout("表示中に 1280x720");
            cam.targetTexture = null;
            Object.Destroy(small);

            IEnumerator Check(string what)
            {
                yield return null;
                AssertLayout(what);
            }
        }

        [UnityTest]
        public IEnumerator Attack_pose_still_plays_while_the_character_is_guiding()
        {
            _config.playerAttackTime = _config.enemyAttackTime = 0.2f;
            _config.enemies[0].maxHp = 500;
            _config.enemies[0].attackInterval = 1;
            yield return StartTutorial(GameMode.Battle, 1);
            var c = _root.Skin.characters[1];
            var view = Play.PlayerView;
            var seen = new List<Sprite>();
            var p = S(3.5f, 3.5f);
            PointerUp(PointerDown(p), p);
            while (Play.IsBusy)
            {
                if (seen.Count == 0 || seen[seen.Count - 1] != view.Body.sprite) seen.Add(view.Body.sprite);
                yield return null;
            }
            Assert.That(seen, Does.Contain(c.attack));
            Assert.That(seen, Does.Contain(c.damaged));
            Assert.That(view.Body.sprite, Is.SameAs(c.idle));
            AssertLayout("攻撃の後");
        }

        [UnityTest]
        public IEnumerator Capture_tutorial_bubbles()
        {
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            yield return null;
            yield return null;
            var dir = Path.Combine(ScreenshotDir(), "tutorial");
            Directory.CreateDirectory(dir);
            string[] names = { "sakura", "wakaba" };
            foreach (var mode in new[] { GameMode.Battle, GameMode.ScoreAttack })
                for (int c = 0; c < 2; c++)
                {
                    string prefix = $"{names[c]}_{(mode == GameMode.Battle ? "battle" : "score_attack")}_step";
                    yield return StartTutorial(mode, c);
                    yield return WalkSteps(mode, i => SaveCapture(cam, rt, Path.Combine(dir, $"{prefix}{i + 1}.png")));
                    _root.ShowTitle();
                    yield return null;
                }
            cam.targetTexture = null;
            Object.Destroy(rt);
        }
    }
}
