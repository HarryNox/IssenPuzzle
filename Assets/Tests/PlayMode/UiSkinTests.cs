using System.Collections;
using System.IO;
using System.Linq;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    /// <summary>
    /// UI のドット絵とドットフォントを入れた画面：文字の大きさ、9 スライス、ボタンの押下、「次へ」→「はじめる」、パネルの中に文字が収まること。
    /// 全画面のキャプチャは LBP_SCREENSHOT_DIR の ui/ に保存する。
    /// </summary>
    public class UiSkinTests : PlayModeTestBase
    {
        private Rect StageRect(RectTransform rt)
        {
            var stage = (RectTransform)_root.Canvas.transform.Find("Stage");
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 a = stage.InverseTransformPoint(corners[0]), b = stage.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(a.x - stage.rect.xMin, a.y - stage.rect.yMin, b.x - stage.rect.xMin, b.y - stage.rect.yMin);
        }

        private Rect TextRect(Text t)
        {
            var r = StageRect(t.rectTransform);
            float w = t.horizontalOverflow == HorizontalWrapMode.Wrap ? r.width : t.preferredWidth, h = t.preferredHeight;
            float x = t.alignment == TextAnchor.MiddleLeft || t.alignment == TextAnchor.UpperLeft ? r.xMin
                : t.alignment == TextAnchor.MiddleRight ? r.xMax - w : r.center.x - w / 2;
            return new Rect(x, r.center.y - h / 2, w, h);
        }

        private static bool Contains(Rect outer, Rect inner, float margin) =>
            inner.xMin >= outer.xMin + margin && inner.xMax <= outer.xMax - margin && inner.yMin >= outer.yMin + margin && inner.yMax <= outer.yMax - margin;

        /// <summary>画面に出ている文字が、画面からも欄からもはみ出さず、ボタン・ほかの文字と重ならない。</summary>
        private void AssertTextsFit(string what)
        {
            Canvas.ForceUpdateCanvases();
            var texts = _root.GetComponentsInChildren<Text>(false)
                .Where(t => t.isActiveAndEnabled && !string.IsNullOrEmpty(t.text) && t.GetComponentInParent<ScrollRect>() == null).ToList();
            var stage = new Rect(0, 0, 1920, 1080);
            foreach (var t in texts)
            {
                Assert.That(t.fontSize % 16, Is.EqualTo(0), $"{what}「{t.text}」ドットの大きさの倍数");
                Assert.That(t.cachedTextGenerator.characterCountVisible, Is.EqualTo(t.text.Length), $"{what}「{t.text}」全部の字が出ている");
                var r = TextRect(t);
                Assert.That(Contains(stage, r, 0), Is.True, $"{what}「{t.text}」画面の中 {r}");
                Assert.That(r.width, Is.LessThanOrEqualTo(StageRect(t.rectTransform).width + 0.5f), $"{what}「{t.text}」欄の幅に収まる");
                foreach (var b in _root.GetComponentsInChildren<Button>(false).Where(b => b.isActiveAndEnabled))
                    Assert.That(r.Overlaps(StageRect((RectTransform)b.transform)), Is.False, $"{what}「{t.text}」と {b.name}");
                foreach (var o in texts.Where(o => o != t && o.name != "ChainText" && t.name != "ChainText"))
                    Assert.That(r.Overlaps(TextRect(o)), Is.False, $"{what}「{t.text}」と「{o.text}」");
            }
        }

        private void AssertInsidePanel(string panel, params string[] texts)
        {
            var p = StageRect(FindImage(panel).rectTransform);
            Assert.That(FindImage(panel).enabled, Is.True, panel);
            foreach (var n in texts) Assert.That(Contains(p, TextRect(FindText(n)), 16), Is.True, $"{panel} の中に {n}");
        }

        [UnityTest]
        public IEnumerator Texts_fit_on_every_screen_with_dot_font()
        {
            Assert.That(FindText("CharacterSelectText").font, Is.SameAs(_root.Skin.font));
            _store.SetInt(HighScoreStore.Key(Difficulty.Easy), 999999);
            AssertTextsFit("タイトル");
            yield return Click("Button_ScoreAttack");
            AssertTextsFit("難易度選択");
            foreach (var d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
                Assert.That(Contains(StageRect(FindImage("HighScorePlate_" + d).rectTransform), TextRect(FindText("HighScore_" + d)), 12), Is.True, "ハイスコアの札の中");
            yield return Click("Button_Easy");
            AssertTextsFit("キャラ選択");
            yield return Click("Button_CharacterDecide");
            AssertTextsFit("確認");
            AssertInsidePanel("TutorialConfirmPanel", "TutorialConfirmText");
            yield return Click("Button_TutorialNo");
            AssertTextsFit("スコアアタック");
            yield return Click("Button_Pause");
            _root.GetComponentsInChildren<CanvasGroup>().ToList().ForEach(g => Assert.That(g.alpha, Is.EqualTo(0f)));
            Canvas.ForceUpdateCanvases();
            AssertInsidePanel("PausePanel", "PauseText");
            foreach (var b in new[] { "Button_PauseResume", "Button_PauseRetry", "Button_PauseSettings", "Button_PauseTitle" })
                Assert.That(Contains(StageRect(FindImage("PausePanel").rectTransform), StageRect((RectTransform)_root.FindButton(b).transform), 16), Is.True, b + " はパネルの中");
            yield return Click("Button_PauseTitle");
            yield return Click("Button_Settings");
            AssertTextsFit("設定");
            yield return Click("Button_SettingsBack");
            yield return StartBattle(Difficulty.Normal);
            AssertTextsFit("バトル");
            _root.ShowScoreResult(123456, new PlayStats());
            yield return null;
            AssertTextsFit("スコアのリザルト");
            AssertInsidePanel("ResultPanel", "ResultText", "ResultStatsText");
        }

        [UnityTest]
        public IEnumerator Tutorial_next_button_becomes_start_on_the_last_step()
        {
            yield return OpenConfirm(GameMode.ScoreAttack, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            yield return Tap(3, 3);
            var img = (Image)_root.FindButton("Button_TutorialNext").targetGraphic;
            Assert.That(img.sprite, Is.SameAs(_root.Skin.tutorialNextButton.normal), "次へ");
            yield return Click("Button_TutorialNext");
            yield return Tap(TutorialBoards.ChainTarget.Col, TutorialBoards.ChainTarget.Row);
            Assert.That(_root.TutorialGuide.Progress.IsLastStep, Is.True);
            Assert.That(img.sprite, Is.SameAs(_root.Skin.tutorialStartButton.normal), "はじめる");
            Assert.That(_root.FindButton("Button_TutorialNext").spriteState.pressedSprite, Is.SameAs(_root.Skin.tutorialStartButton.pressed));
        }

        [UnityTest]
        public IEnumerator Stretched_images_use_nine_slice_and_buttons_swap_when_pressed()
        {
            Assert.That(_root.BgmSlider.transform.Find("Background").GetComponent<Image>().type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(_root.BgmSlider.fillRect.GetComponent<Image>().type, Is.EqualTo(Image.Type.Sliced));
            var bar = _root.GetComponentsInChildren<Scrollbar>(true).Single();
            Assert.That(bar.GetComponent<Image>().type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(bar.handleRect.GetComponent<Image>().type, Is.EqualTo(Image.Type.Sliced));
            foreach (var b in _root.GetComponentsInChildren<Button>(true))
            {
                Assert.That(b.transition, Is.EqualTo(Selectable.Transition.SpriteSwap), b.name);
                if (b.name == "Button_ReturnTitleYes" || b.name == "Button_ReturnTitleNo")
                {
                    Assert.That(((Image)b.targetGraphic).sprite, Is.SameAs(_root.Skin.buttonNormal), b.name + " 共通のボタン画像");
                    Assert.That(b.spriteState.pressedSprite, Is.SameAs(_root.Skin.buttonPressed), b.name);
                    Assert.That(b.GetComponentInChildren<Text>(true), Is.Not.Null, b.name + " 文字を重ねる");
                    continue;
                }
                Assert.That(b.GetComponentInChildren<Text>(true), Is.Null, b.name + " 文字は画像に入っている");
                var img = (Image)b.targetGraphic;
                Assert.That(img.sprite.rect.size, Is.EqualTo(img.rectTransform.sizeDelta), b.name + " 等倍で出る");
            }
            var button = _root.FindButton("Button_Battle");
            Press(button, true);
            yield return null;
            Assert.That(((Image)button.targetGraphic).overrideSprite, Is.SameAs(_root.Skin.battleButton.pressed));
            Press(button, false);
            yield return null;
            Assert.That(((Image)button.targetGraphic).overrideSprite, Is.SameAs(_root.Skin.battleButton.normal));
            yield return StartBattle(Difficulty.Normal);
            Assert.That(FindImage("PlayerHpBar").type, Is.EqualTo(Image.Type.Sliced));
        }

        [UnityTest]
        public IEnumerator Common_button_image_is_used_with_text_when_the_own_image_is_empty()
        {
            var skin = Object.Instantiate(_root.Skin);
            _disposables.Add(skin);
            foreach (var f in typeof(SkinConfig).GetFields().Where(f => f.FieldType == typeof(ButtonSprites))) f.SetValue(skin, new ButtonSprites());
            GameRoot.SkinOverride = skin;
            yield return LoadMain();
            foreach (var b in _root.GetComponentsInChildren<Button>(true))
            {
                Assert.That(((Image)b.targetGraphic).sprite, Is.SameAs(skin.buttonNormal), b.name);
                var t = b.GetComponentInChildren<Text>(true);
                Assert.That(t.preferredWidth, Is.LessThanOrEqualTo(t.rectTransform.rect.width - 32), b.name + " 文字が枠に収まる");
            }
            var rt = new RenderTexture(1920, 1080, 24);
            yield return Attach(rt);
            yield return Shot(rt, "common_button_title");
            _root.ShowTitle();
            yield return OpenConfirm(GameMode.Battle, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            yield return Shot(rt, "common_button_tutorial");
            Detach(rt);
        }

        private static void Press(Button b, bool down)
        {
            var ev = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            if (down) ExecuteEvents.Execute(b.gameObject, ev, ExecuteEvents.pointerDownHandler);
            else ExecuteEvents.Execute(b.gameObject, ev, ExecuteEvents.pointerUpHandler);
        }

        // ------------------------------------------------------------ キャプチャ

        private IEnumerator Attach(RenderTexture rt)
        {
            _root.UICamera.targetTexture = rt;
            yield return null;
            yield return null;
        }

        private void Detach(RenderTexture rt)
        {
            _root.UICamera.targetTexture = null;
            Object.Destroy(rt);
        }

        private string _prefix = "";

        private IEnumerator Shot(RenderTexture rt, string name)
        {
            var dir = Path.Combine(ScreenshotDir(), "ui");
            Directory.CreateDirectory(dir);
            yield return SaveCapture(_root.UICamera, rt, Path.Combine(dir, _prefix + name + ".png"));
        }

        [UnityTest]
        public IEnumerator Capture_every_screen([Values("", "720p_", "4x3_")] string variant)
        {
            _prefix = variant;
            var size = variant == "720p_" ? new Vector2Int(1280, 720) : variant == "4x3_" ? new Vector2Int(1600, 1200) : new Vector2Int(1920, 1080);
            var rt = new RenderTexture(size.x, size.y, 24);
            yield return Attach(rt);
            _store.SetInt(HighScoreStore.Key(Difficulty.Easy), 999999);
            _store.SetInt(HighScoreStore.Key(Difficulty.Normal), 321);

            yield return Shot(rt, "title");
            foreach (var n in new[] { "Button_ScoreAttack", "Button_Battle", "Button_Credits", "Button_Settings" }) Press(_root.FindButton(n), true);
            yield return Shot(rt, "title_pressed");
            foreach (var n in new[] { "Button_ScoreAttack", "Button_Battle", "Button_Credits", "Button_Settings" }) Press(_root.FindButton(n), false);

            yield return Click("Button_ScoreAttack");
            yield return Shot(rt, "difficulty_score_attack");
            yield return Click("Button_Normal");
            yield return Shot(rt, "character_select");
            yield return Click("Button_CharacterDecide");
            yield return Shot(rt, "tutorial_confirm");

            // チュートリアル（4 ステップ）
            yield return Click("Button_TutorialYes");
            yield return Shot(rt, "tutorial_1");
            yield return Tap(3, 3);
            yield return Shot(rt, "tutorial_2");
            yield return Click("Button_TutorialNext");
            yield return Shot(rt, "tutorial_3");
            yield return Tap(TutorialBoards.ChainTarget.Col, TutorialBoards.ChainTarget.Row);
            yield return Shot(rt, "tutorial_4");
            _root.ShowTitle();
            yield return OpenConfirm(GameMode.Battle, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            yield return Tap(3, 3);
            yield return Click("Button_TutorialNext");
            yield return Tap(TutorialBoards.ChainTarget.Col, TutorialBoards.ChainTarget.Row);
            yield return Shot(rt, "tutorial_battle_4");
            _root.ShowTitle();

            yield return StartScoreAttack(Difficulty.Normal);
            var down = PointerDown(S(1.2f, 1.4f));
            Drag(down, S(5.6f, 4.7f));
            yield return Shot(rt, "score_attack_line");
            PointerUp(down, S(5.6f, 4.7f));
            yield return WaitTurnEnd();
            yield return Click("Button_Pause");
            yield return Shot(rt, "pause");
            yield return Click("Button_PauseSettings");
            yield return Shot(rt, "pause_settings");
            yield return Click("Button_SettingsBack");
            _root.ShowTitle();

            // バトル：HP 満タン／途中／0、弾とヒットの画像
            yield return StartBattle(Difficulty.Normal);
            yield return Shot(rt, "battle_full");
            var bars = _root.GetComponentsInChildren<Image>(false).Where(i => i.name == "Fill" && i.transform.parent.name.EndsWith("HpBar")).ToList();
            Assert.That(bars.Count, Is.EqualTo(2));
            bars[0].rectTransform.sizeDelta = new Vector2(392 * 0.43f, 32);
            bars[1].rectTransform.sizeDelta = new Vector2(392 * 0.07f, 32);
            FindImage("Projectile").gameObject.SetActive(true);
            FindImage("Projectile").rectTransform.anchoredPosition = new Vector2(400, 520);
            FindImage("Hit").gameObject.SetActive(true);
            var fx = _root.GetComponentsInChildren<Image>(true).Where(i => i.name == "Effect_2_2" || i.name == "Effect_3_2").ToList();
            foreach (var f in fx) f.gameObject.SetActive(true);
            yield return Shot(rt, "battle_effects");
            foreach (var b in bars) b.rectTransform.sizeDelta = new Vector2(0, 32);
            foreach (var f in fx) f.gameObject.SetActive(false);
            FindImage("Projectile").gameObject.SetActive(false);
            FindImage("Hit").gameObject.SetActive(false);
            yield return Shot(rt, "battle_hp0");

            _root.ShowResult(true, new PlayStats());
            yield return Shot(rt, "result_clear");
            _root.ShowResult(false, new PlayStats());
            yield return Shot(rt, "result_game_over");
            _root.ShowScoreResult(123456, new PlayStats());
            yield return Shot(rt, "result_new_record");
            _root.ShowScoreResult(120, new PlayStats());
            yield return Shot(rt, "result_score");
            _root.ShowTitle();

            yield return Click("Button_Settings");
            _root.BgmSlider.value = 0f;
            _root.SeSlider.value = 1f;
            ClickToggle(_root.CursorColorToggles[1]);
            yield return Shot(rt, "settings_min_max");
            _root.BgmSlider.value = 0.03f;
            _root.SeSlider.value = 0.47f;
            ClickToggle(_root.CursorToggle);
            yield return Shot(rt, "settings");
            yield return Click("Button_SettingsBack");

            yield return Click("Button_Credits");
            yield return Shot(rt, "credits");
            yield return Click("Button_CreditsBack");
            var cfg = ScriptableObject.CreateInstance<CreditsConfig>();
            _disposables.Add(cfg);
            cfg.text = "企画　だれか\nプログラム　だれか\n" + string.Join("\n", Enumerable.Range(1, 60).Select(i =>
                $"行 {i}　とても長いクレジットの 1 行でも、パネルの縁やスクロールバーにかからずに折り返して読めること。"));
            _root.Credits = cfg;
            yield return Click("Button_Credits");
            yield return Shot(rt, "credits_long_top");
            _root.GetComponentsInChildren<ScrollRect>(true).Single().verticalNormalizedPosition = 0.5f;
            yield return Shot(rt, "credits_long_middle");
            Detach(rt);
            _prefix = "";
        }

        [UnityTest]
        public IEnumerator Capture_pressed_cursors()
        {
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            yield return Attach(rt);
            yield return Click("Button_Settings");
            _root.Settings.SetCursorScale(4);
            Gc.ScreenSize = () => new Vector2(1920, 1080);
            Gc.PointerPosition = () => new Vector2(700, 300);
            Gc.PointerPressed = () => true;
            DrawCursorWithCamera(cam);
            for (int i = 0; i < 2; i++)
            {
                _root.Settings.SetCursorStyleIndex(i);
                _root.Settings.SetCursorColorIndex(1 + i);
                yield return null;
                Assert.That(Gc.ShowingPressed, Is.True);
                yield return Shot(rt, "cursor_pressed_" + i);
            }
            Detach(rt);
        }
    }
}
