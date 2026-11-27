using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    /// <summary>設定のスライダー（BGM・SE・カーソルの大きさ）を、つまみの無い所を押して動かす。押せる範囲と隣の項目。</summary>
    public class SliderClickTests : PlayModeTestBase
    {
        private const float HitPad = 20f;

        private static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1920, 1080),
            new Vector2Int(1280, 720),
            new Vector2Int(1600, 1200),
            new Vector2Int(2560, 1080),
        };

        private Slider[] Sliders => new[] { _root.BgmSlider, _root.SeSlider, _root.CursorSizeSlider };

        private Vector2 ToScreen(RectTransform rt, Vector2 local) =>
            RectTransformUtility.WorldToScreenPoint(_root.UICamera, rt.TransformPoint(local));

        /// <summary>つまみが動く範囲の左端から f の割合・スライダーの中心から上下に dy（ステージの px）の画面座標。</summary>
        private Vector2 At(Slider s, float f, float dy = 0f)
        {
            var area = (RectTransform)s.handleRect.parent;
            var r = area.rect;
            var world = area.TransformPoint(new Vector2(Mathf.Lerp(r.xMin, r.xMax, f), r.center.y));
            var rt = (RectTransform)s.transform;
            Vector2 local = rt.InverseTransformPoint(world);
            return ToScreen(rt, new Vector2(local.x, rt.rect.center.y + dy));
        }

        private static List<RaycastResult> Raycast(Vector2 screen)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(NewEvent(screen), hits);
            return hits;
        }

        private static GameObject HitSelectable(Vector2 screen)
        {
            var hits = Raycast(screen);
            return hits.Count == 0 ? null : ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject);
        }

        private static PointerEventData Press(Vector2 screen)
        {
            var ev = NewEvent(screen);
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ev, hits);
            Assert.That(hits, Is.Not.Empty, $"{screen} に UI がある");
            ev.pointerPressRaycast = hits[0];
            ev.pointerCurrentRaycast = hits[0];
            var target = ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject);
            ev.pointerPress = target;
            ev.pointerDrag = target;
            ExecuteEvents.Execute(target, ev, ExecuteEvents.initializePotentialDrag);
            ExecuteEvents.Execute(target, ev, ExecuteEvents.pointerDownHandler);
            return ev;
        }

        private static void DragTo(PointerEventData ev, Vector2 screen)
        {
            ev.delta = screen - ev.position;
            ev.position = screen;
            ev.dragging = true;
            ExecuteEvents.Execute(ev.pointerDrag, ev, ExecuteEvents.dragHandler);
        }

        private static void Release(PointerEventData ev)
        {
            ExecuteEvents.Execute(ev.pointerPress, ev, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(ev.pointerDrag, ev, ExecuteEvents.endDragHandler);
        }

        private static float Expected(Slider s, float f)
        {
            float v = Mathf.Lerp(s.minValue, s.maxValue, Mathf.Clamp01(f));
            return s.wholeNumbers ? Mathf.Round(v) : v;
        }

        private float Saved(Slider s)
        {
            if (s == _root.BgmSlider) return _root.Settings.BgmVolume;
            if (s == _root.SeSlider) return _root.Settings.SeVolume;
            return _root.Config.CursorPixelScale(_root.Settings.CursorScale);
        }

        /// <summary>つまみから離れた所 (f, dy) を押すと値がそこへ移り、そのまま toF へドラッグできる。</summary>
        private void AssertClickJumpsAndDrags(Slider s, float f, float dy, float toF, string at)
        {
            s.value = f < 0.5f ? s.maxValue : s.minValue;
            string what = $"{s.name} f={f} dy={dy} {at}";
            var p = At(s, f, dy);
            Assert.That(HitSelectable(p), Is.SameAs(s.gameObject), what + " を押すとスライダーに当たる");
            var ev = Press(p);
            Assert.That(s.value, Is.EqualTo(Expected(s, f)).Within(0.011f), what + " 押した位置へ移る");
            Assert.That(Saved(s), Is.EqualTo(s.value).Within(1e-4f), what + " 保存される");
            DragTo(ev, At(s, toF, dy * 0.5f + 25f));
            Assert.That(s.value, Is.EqualTo(Expected(s, toF)).Within(0.011f), what + $" そのまま {toF} へドラッグ");
            Release(ev);
            Assert.That(Saved(s), Is.EqualTo(s.value).Within(1e-4f), what);
        }

        private void AssertAllSliders(string at)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var s in Sliders)
            {
                Assert.That(s.gameObject.activeInHierarchy, Is.True, s.name);
                var rt = (RectTransform)s.transform;
                float half = rt.rect.height / 2f;
                foreach (float dy in new[] { 0f, half + HitPad - 3f, -(half + HitPad - 3f), 12f, -12f })
                {
                    AssertClickJumpsAndDrags(s, 0.04f, dy, 0.62f, at);
                    AssertClickJumpsAndDrags(s, 0.96f, dy, 0.38f, at);
                    AssertClickJumpsAndDrags(s, 0.38f, dy, 0.96f, at);
                    AssertClickJumpsAndDrags(s, 0.62f, dy, 0.04f, at);
                }

                // バーの両端ぴったり・外側すれすれ（押せる範囲の内側）は端の値
                var r = rt.rect;
                foreach (var (x, value) in new[]
                         {
                             (r.xMin + 1f, s.minValue), (r.xMax - 1f, s.maxValue),
                             (r.xMin - HitPad + 3f, s.minValue), (r.xMax + HitPad - 3f, s.maxValue),
                         })
                {
                    s.value = value == s.minValue ? s.maxValue : s.minValue;
                    var p = ToScreen(rt, new Vector2(x, r.center.y));
                    Assert.That(HitSelectable(p), Is.SameAs(s.gameObject), $"{s.name} x={x} {at}");
                    var ev = Press(p);
                    Assert.That(s.value, Is.EqualTo(value), $"{s.name} x={x} は端の値 {at}");
                    Release(ev);
                }

                // 押せる範囲の外は当たらない
                foreach (var local in new[]
                         {
                             new Vector2(r.xMin - HitPad - 3f, r.center.y), new Vector2(r.xMax + HitPad + 3f, r.center.y),
                             new Vector2(r.center.x, r.yMax + HitPad + 3f), new Vector2(r.center.x, r.yMin - HitPad - 3f),
                         })
                    Assert.That(HitSelectable(ToScreen(rt, local)), Is.Not.SameAs(s.gameObject), $"{s.name} {local} は外 {at}");
            }
        }

        private IEnumerator UseResolution(Vector2Int res, System.Func<IEnumerator> body)
        {
            var cam = _root.UICamera;
            var rt = new RenderTexture(res.x, res.y, 24);
            cam.targetTexture = rt;
            yield return null;
            yield return null;
            yield return body();
            cam.targetTexture = null;
            Object.Destroy(rt);
        }

        [UnityTest]
        public IEnumerator Clicking_off_the_handle_moves_it_there_from_title_settings_at_every_resolution()
        {
            foreach (var res in Resolutions)
                yield return UseResolution(res, () => TitleSettings($"{res.x}x{res.y}"));
        }

        private IEnumerator TitleSettings(string at)
        {
            _root.ShowTitle();
            yield return Click("Button_Settings");
            AssertAllSliders("タイトルの設定 " + at);
            yield return Click("Button_SettingsBack");
        }

        [UnityTest]
        public IEnumerator Clicking_off_the_handle_moves_it_there_from_pause_settings()
        {
            yield return UseResolution(new Vector2Int(1920, 1080), PauseSettings);
        }

        private IEnumerator PauseSettings()
        {
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Click("Button_Pause");
            yield return Click("Button_PauseSettings");
            Assert.That(_root.IsPauseSettingsOpen, Is.True);
            AssertAllSliders("一時停止の設定");
            yield return Click("Button_SettingsBack");
            Assert.That(_root.IsPaused, Is.True);
        }

        [UnityTest]
        public IEnumerator Slider_hit_areas_do_not_overlap_neighbors()
        {
            yield return Click("Button_Settings");
            Canvas.ForceUpdateCanvases();
            var screen = (RectTransform)_root.GetComponentsInChildren<Transform>(true).First(t => t.name == "SettingsScreen");
            Rect Box(RectTransform rt, float width = 0f, TextAnchor align = TextAnchor.MiddleCenter)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                Vector2 min = screen.InverseTransformPoint(c[0]), max = screen.InverseTransformPoint(c[2]);
                if (align == TextAnchor.MiddleRight) min.x = max.x - width;
                if (align == TextAnchor.MiddleLeft) max.x = min.x + width;
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
            foreach (var s in Sliders)
            {
                var hit = (RectTransform)s.transform.Find("HitArea");
                Assert.That(hit, Is.Not.Null, s.name);
                var hitBox = Box(hit);
                var bar = Box((RectTransform)s.transform);
                Assert.That(hitBox.height, Is.GreaterThan(bar.height), s.name + " の押せる範囲は見た目より広い");
                Assert.That(hitBox.xMin >= screen.rect.xMin && hitBox.xMax <= screen.rect.xMax, Is.True, s.name);
                foreach (var other in screen.GetComponentsInChildren<Selectable>().Where(o => o != s))
                    Assert.That(hitBox.Overlaps(Box((RectTransform)other.transform)), Is.False, $"{s.name} {hitBox} と {other.name}");
                foreach (var t in screen.GetComponentsInChildren<Text>().Where(t => t.GetComponentInParent<Selectable>() == null))
                    Assert.That(hitBox.Overlaps(Box(t.rectTransform, t.preferredWidth, t.alignment)), Is.False, $"{s.name} {hitBox} と {t.name}");
            }
        }

        [UnityTest]
        public IEnumerator Capture_settings()
        {
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            yield return null;
            var dir = Path.Combine(ScreenshotDir(), "settings");
            Directory.CreateDirectory(dir);
            yield return Click("Button_Settings");
            yield return SaveCapture(cam, rt, Path.Combine(dir, "settings_title.png"));
            yield return Click("Button_SettingsBack");
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Click("Button_Pause");
            yield return Click("Button_PauseSettings");
            yield return SaveCapture(cam, rt, Path.Combine(dir, "settings_pause.png"));
            cam.targetTexture = null;
            Object.Destroy(rt);
            foreach (var res in new[] { new Vector2Int(1600, 1200), new Vector2Int(2560, 1080) })
            {
                var r2 = new RenderTexture(res.x, res.y, 24);
                cam.targetTexture = r2;
                yield return null;
                yield return SaveCapture(cam, r2, Path.Combine(dir, $"settings_pause_{res.x}x{res.y}.png"));
                cam.targetTexture = null;
                Object.Destroy(r2);
            }
        }
    }
}
