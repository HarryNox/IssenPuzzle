using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    public class SpecialFlowTests : PlayModeTestBase
    {
        private const int Sakura = 0;
        private const int Wakaba = 1;

        private ScoreAttackScreen Score => _root.ScoreAttack;

        private IEnumerator Begin(GameMode mode, Difficulty d, int character, int gauge)
        {
            _config.specialGaugeMax = gauge;
            _root.Settings.SetCharacterIndex(character);
            if (mode == GameMode.Battle) yield return StartBattle(d);
            else yield return StartScoreAttack(d);
        }

        private static IEnumerator WaitUntil(System.Func<bool> done, float timeout = 10f)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (!done() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(done(), Is.True, "待っていた状態になる");
        }

        private static IEnumerator WaitRealtime(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private void AssertViewMatchesLogic()
        {
            Assert.That(Play.ShownBoard, Is.EqualTo(Play.PuzzleBoard.Snapshot()));
            Assert.That(Play.ViewIsSettled, Is.True);
            Assert.That(Play.IsBusy, Is.False);
            Assert.That(Play.IsPlayingSpecial, Is.False);
            Assert.That(Play.CutIn.IsShowing, Is.False);
            Assert.That(Play.Gauge.Ratio, Is.EqualTo(Play.Special.GaugeRatio).Within(1e-4f));
        }

        [UnityTest]
        public IEnumerator Gauge_is_shown_in_both_modes_and_fills_with_cleared_blocks()
        {
            foreach (var mode in new[] { GameMode.ScoreAttack, GameMode.Battle })
            {
                yield return Begin(mode, Difficulty.Normal, Sakura, 500);
                Assert.That(Play.Gauge, Is.Not.Null, mode + " にゲージ");
                Assert.That(FindImage("SpecialGaugeFill").gameObject.activeInHierarchy, Is.True);
                Assert.That(Play.Gauge.Ratio, Is.EqualTo(0f));
                Assert.That(Play.Gauge.Label, Is.EqualTo("必殺技"));
                yield return Tap(3, 3);
                int cleared = Play.Stats.TotalCleared;
                Assert.That(Play.Special.Gauge, Is.EqualTo(cleared), "消したブロックの数（連鎖も含む）だけ溜まる");
                Assert.That(Play.Gauge.Ratio, Is.EqualTo(cleared / 500f).Within(1e-4f));
                Assert.That(FindImage("SpecialGaugeFill").rectTransform.sizeDelta.x, Is.GreaterThan(0f));
                _root.ShowTitle();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Tutorial_has_no_gauge()
        {
            _config.specialGaugeMax = 1;
            yield return OpenConfirm(GameMode.Battle, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Tutorial));
            Assert.That(Play.Gauge, Is.Null);
            Assert.That(Play.Special.Kind, Is.EqualTo(SpecialKind.None));
        }

        [UnityTest]
        public IEnumerator Sakura_cut_in_then_metta_slash_scores_like_a_normal_clear()
        {
            _config.cutInTime = 0.3f;
            var cues = new List<SoundCue>();
            _root.Sound.SeRequested += (c, a) => cues.Add(c);
            yield return Begin(GameMode.ScoreAttack, Difficulty.Normal, Sakura, 1);
            var target = PointerDown(S(3.5f, 3.5f));
            PointerUp(target, S(3.5f, 3.5f));
            bool sawCutIn = false, sawFull = false;
            while (Score.IsBusy)
            {
                if (Score.Gauge.Label == "MAX!") sawFull = true;
                if (Score.CutIn.IsShowing)
                {
                    sawCutIn = true;
                    Assert.That(Score.CutIn.NameLabel, Is.EqualTo("桜花乱れ斬り"));
                    Assert.That(Score.CutIn.CharacterSprite, Is.SameAs(_root.SelectedCharacter.attack), "カットインの絵が空なら攻撃のポーズ");
                    Assert.That(Score.Gauge.Ratio, Is.EqualTo(0f), "発動したらゲージは空");
                    var t2 = PointerDown(S(1.5f, 1.5f));
                    PointerUp(t2, S(1.5f, 1.5f));
                    Assert.That(Score.Session.TurnsPlayed, Is.EqualTo(1), "演出中は線を引けない");
                }
                yield return null;
            }
            Assert.That(sawFull, Is.True, "満タンになった所を見せる");
            Assert.That(sawCutIn, Is.True, "カットインが出る");
            Assert.That(cues.Count(c => c == SoundCue.Special), Is.EqualTo(1));
            var sp = Score.LastSpecial;
            Assert.That(sp, Is.Not.Null);
            Assert.That(sp.Special.Kind, Is.EqualTo(SpecialKind.MettaSlash));
            Assert.That(sp.Special.Puzzle.LineCleared, Is.GreaterThanOrEqualTo(_config.normalSpecial.sakuraSlashCells));
            Assert.That(sp.Gained, Is.EqualTo(sp.Special.Puzzle.Damage));
            Assert.That(Score.Session.Score, Is.EqualTo(Score.LastOutcome.Gained + sp.Gained));
            Assert.That(Score.ScoreLabel, Is.EqualTo($"スコア {Score.Session.Score}"));
            Assert.That(Score.TurnsLabel, Is.EqualTo($"残り {_config.scoreAttackTurns - 1} 本"), "必殺技は本数を使わない");
            Assert.That(Score.Stats.TotalCleared, Is.EqualTo(Score.LastOutcome.Puzzle.TotalCleared + sp.Special.Puzzle.TotalCleared));
            Assert.That(Score.Stats.Turns, Is.EqualTo(1));
            Assert.That(Score.Special.Gauge, Is.EqualTo(0), "必殺技で消した分は溜まらない");
            AssertViewMatchesLogic();
        }

        [UnityTest]
        public IEnumerator Wakaba_removes_a_color_for_the_set_lines_then_it_returns()
        {
            _config.enemies = new[] { new EnemyConfig("硬い敵", 99999, 0, 9), new EnemyConfig("ボス", 99999, 0, 9) };
            _config.cutInTime = 0.3f;
            _config.normalSpecial.wakabaBanTurns = 2;
            yield return Begin(GameMode.Battle, Difficulty.Normal, Wakaba, 1);
            bool sawCutIn = false;
            var target = PointerDown(S(3.5f, 3.5f));
            PointerUp(target, S(3.5f, 3.5f));
            while (Battle.IsBusy)
            {
                if (Battle.CutIn.IsShowing)
                {
                    sawCutIn = true;
                    Assert.That(Battle.CutIn.NameLabel, Is.EqualTo("若葉染め"));
                }
                yield return null;
            }
            Assert.That(sawCutIn, Is.True);
            var sp = Battle.LastSpecial.Special;
            Assert.That(sp.Kind, Is.EqualTo(SpecialKind.ColorBan));
            int color = sp.BannedColor;
            Assert.That(Battle.Gauge.BanVisible, Is.True);
            Assert.That(Battle.Gauge.BanColor, Is.EqualTo(color));
            Assert.That(Battle.Gauge.BanLabel, Is.EqualTo("あと2手"));
            Assert.That(Battle.ShownBoard, Has.No.Member(color), "盤面にその色が無い");
            AssertViewMatchesLogic();

            Battle.Session.Params.Special.GaugeMax = 99999;
            yield return Tap(3, 3);
            Assert.That(Battle.LastOutcome.Puzzle.Steps.SelectMany(s => s.Spawns).Select(s => s.Color), Has.No.Member(color));
            Assert.That(Battle.ShownBoard, Has.No.Member(color));
            Assert.That(Battle.Gauge.BanLabel, Is.EqualTo("あと1手"));
            yield return Tap(3, 3);
            Assert.That(Battle.LastOutcome.Puzzle.Steps.SelectMany(s => s.Spawns).Select(s => s.Color), Has.No.Member(color), "2 手目の補充にも出ない");
            Assert.That(Battle.Gauge.BanVisible, Is.False, "2 手で元に戻る");
            Assert.That(Battle.Session.Board.BannedColor, Is.EqualTo(Board.Empty));
            AssertViewMatchesLogic();
        }

        [UnityTest]
        public IEnumerator Wakaba_filling_again_during_the_ban_restarts_the_count()
        {
            _config.scoreAttackTurns = 10;
            _config.normalSpecial.wakabaBanTurns = 2;
            yield return Begin(GameMode.ScoreAttack, Difficulty.Normal, Wakaba, 1);
            yield return Tap(3, 3);
            int color = Score.LastSpecial.Special.BannedColor;
            Assert.That(Score.Gauge.BanLabel, Is.EqualTo("あと2手"));
            for (int i = 0; i < 3; i++)
            {
                yield return Tap(3, 3);
                Assert.That(Score.LastSpecial.Special.BannedColor, Is.EqualTo(color));
                Assert.That(Score.Special.Activations, Is.EqualTo(2 + i));
                Assert.That(Score.Gauge.BanLabel, Is.EqualTo("あと2手"), "効果中にもう一度出ると数え直す");
                Assert.That(Score.ShownBoard, Has.No.Member(color));
                AssertViewMatchesLogic();
            }
        }

        [UnityTest]
        public IEnumerator Pause_and_return_title_confirm_freeze_the_special()
        {
            _config.cutInTime = 0.4f;
            _slash.slashTime = 0.2f;
            _config.clearTime = 0.2f;
            yield return Begin(GameMode.ScoreAttack, Difficulty.Normal, Sakura, 1);

            var target = PointerDown(S(3.5f, 3.5f));
            PointerUp(target, S(3.5f, 3.5f));
            yield return WaitUntil(() => Score.CutIn.IsShowing);
            _root.Pause();
            yield return WaitRealtime(0.8f);
            Assert.That(Score.CutIn.IsShowing, Is.True, "一時停止中はカットインも止まる");
            Assert.That(Score.IsBusy, Is.True);
            _root.Resume();
            yield return WaitUntil(() => Score.IsPlayingSpecial && !Score.CutIn.IsShowing && !Score.Slash.IsIdle);
            _root.OpenReturnTitleConfirm();
            int scoreShown = int.Parse(Score.ScoreLabel.Replace("スコア ", ""));
            yield return WaitRealtime(0.8f);
            Assert.That(Score.Slash.IsIdle, Is.False, "確認中は斬撃も止まる");
            Assert.That(Score.ScoreLabel, Is.EqualTo($"スコア {scoreShown}"));
            _root.CloseReturnTitleConfirm();
            yield return WaitTurnEnd();
            AssertViewMatchesLogic();
            Assert.That(Score.ScoreLabel, Is.EqualTo($"スコア {Score.Session.Score}"));

            target = PointerDown(S(3.5f, 3.5f));
            PointerUp(target, S(3.5f, 3.5f));
            yield return WaitUntil(() => Score.CutIn.IsShowing);
            _root.HandleEscape();
            Assert.That(_root.IsReturnTitleConfirmOpen, Is.True);
            yield return Click("Button_ReturnTitleYes");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title), "演出の途中でもタイトルに戻れる");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Special_can_defeat_an_enemy_and_then_the_last_boss()
        {
            _config.enemies = new[] { new EnemyConfig("弱い敵", 45, 0, 9), new EnemyConfig("ボス", 45, 0, 9) };
            yield return Begin(GameMode.Battle, Difficulty.Easy, Sakura, 1);
            var battle = Battle;
            yield return Tap(3, 3);
            Assert.That(battle.LastOutcome.PlayerAttack.EnemyDefeated, Is.False, "線だけでは倒れない");
            Assert.That(battle.LastSpecial.PlayerAttack.EnemyDefeated, Is.True, "必殺技で倒す");
            Assert.That(battle.EnemyNameLabel, Is.EqualTo("ボス"));
            Assert.That(battle.EnemyHpLabel, Is.EqualTo("HP 45 / 45"));
            Assert.That(battle.CountdownLabel, Is.EqualTo("あと9"), "倒した後に敵の手番は無い");
            AssertViewMatchesLogic();
            yield return Tap(3, 3);
            Assert.That(battle.LastSpecial.OutcomeAfter, Is.EqualTo(BattleOutcome.Victory));
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result), "必殺技でラスボスを倒すとクリア");
            Assert.That(_root.LastResultWasClear, Is.True);
            Assert.That(_root.LastStats.Turns, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Line_defeats_the_enemy_and_the_special_hits_the_next_one()
        {
            _config.enemies = new[] { new EnemyConfig("弱い敵", 1, 0, 9), new EnemyConfig("硬い敵", 99999, 0, 9), new EnemyConfig("ボス", 99999, 0, 9) };
            yield return Begin(GameMode.Battle, Difficulty.Normal, Sakura, 1);
            yield return Tap(3, 3);
            Assert.That(Battle.LastOutcome.PlayerAttack.EnemyDefeated, Is.True);
            Assert.That(Battle.LastSpecial.PlayerAttack.EnemyIndex, Is.EqualTo(1));
            Assert.That(Battle.EnemyNameLabel, Is.EqualTo("硬い敵"));
            Assert.That(Battle.EnemyHpLabel, Is.EqualTo($"HP {Battle.Session.State.EnemyHp} / 99999"));
            Assert.That(Battle.Session.State.EnemyHp, Is.EqualTo(99999 - Battle.LastSpecial.PlayerAttack.Damage));
            AssertViewMatchesLogic();
        }

        [UnityTest]
        public IEnumerator Full_gauge_on_the_last_line_or_the_last_hit_goes_straight_to_the_result()
        {
            _config.scoreAttackTurns = 1;
            yield return Begin(GameMode.ScoreAttack, Difficulty.Normal, Sakura, 1);
            var score = Score;
            yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(score.LastSpecial, Is.Null, "最後の線では出ない");
            Assert.That(_root.LastScoreResult.Score, Is.EqualTo(score.Session.Score));
            yield return Click("Button_Title");

            _config.enemies = new[] { new EnemyConfig("弱い敵", 1, 0, 9) };
            yield return Begin(GameMode.Battle, Difficulty.Normal, Wakaba, 1);
            var battle = Battle;
            yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(_root.LastResultWasClear, Is.True);
            Assert.That(battle.LastSpecial, Is.Null, "クリアした線では出ない");
            yield return Click("Button_Title");

            _config.enemies = new[] { new EnemyConfig("強い敵", 99999, 999, 1) };
            yield return Begin(GameMode.Battle, Difficulty.Normal, Sakura, 1);
            battle = Battle;
            yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(_root.LastResultWasClear, Is.False);
            Assert.That(battle.LastSpecial, Is.Null, "負けた線では出ない");
        }

        // ------------------------------------------------------------ キャプチャ

        private IEnumerator Capture(Camera cam, RenderTexture rt, string name)
        {
            var dir = Path.Combine(ScreenshotDir(), "special");
            Directory.CreateDirectory(dir);
            yield return SaveCapture(cam, rt, Path.Combine(dir, name));
        }

        [UnityTest]
        public IEnumerator Capture_gauge_cut_in_and_both_specials()
        {
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            yield return null;

            _config.enemies = new[] { new EnemyConfig("ちょうちん", 99999, 0, 9), new EnemyConfig("うらおに", 99999, 0, 9) };
            yield return Begin(GameMode.Battle, Difficulty.Normal, Sakura, 100);
            yield return Tap(3, 3);
            yield return Tap(2, 4);
            Assert.That(Battle.Gauge.Ratio, Is.InRange(0.01f, 0.99f), "ゲージが途中");
            yield return Capture(cam, rt, "gauge_midway.png");

            _config.cutInTime = 30f;
            _slash.slashTime = 0.6f;
            _slash.sparkLife = 0.6f;
            _config.clearTime = 1.2f;
            _config.specialSlashInterval = 0.05f;
            Battle.Session.Special.SetGauge(Battle.Session.Special.GaugeMax - 1);
            var first = PointerDown(S(5.5f, 1.5f));
            PointerUp(first, S(5.5f, 1.5f));
            yield return WaitUntil(() => Battle.CutIn.IsShowing);
            yield return WaitRealtime(0.5f);
            yield return Capture(cam, rt, "cut_in_sakura.png");
            _root.ShowTitle();
            yield return null;

            _config.cutInTime = 0.2f;
            yield return Begin(GameMode.ScoreAttack, Difficulty.Normal, Sakura, 1);
            var target = PointerDown(S(3.5f, 3.5f));
            PointerUp(target, S(3.5f, 3.5f));
            yield return WaitUntil(() => Score.IsPlayingSpecial && !Score.CutIn.IsShowing && !Score.Slash.IsIdle);
            yield return WaitRealtime(0.35f);
            yield return Capture(cam, rt, "sakura_metta_slash.png");
            yield return WaitTurnEnd();
            _root.ShowTitle();
            yield return null;

            _config.SetAllAnimationTimes(0f);
            _config.cutInTime = 30f;
            _slash.SetAllTimes(0f);
            yield return Begin(GameMode.Battle, Difficulty.Normal, Wakaba, 1);
            target = PointerDown(S(3.5f, 3.5f));
            PointerUp(target, S(3.5f, 3.5f));
            yield return WaitUntil(() => Battle.CutIn.IsShowing);
            yield return WaitRealtime(0.5f);
            yield return Capture(cam, rt, "cut_in_wakaba.png");
            _root.ShowTitle();
            yield return null;

            _config.cutInTime = 0f;
            yield return Begin(GameMode.Battle, Difficulty.Hard, Wakaba, 100);
            Battle.Session.Special.SetGauge(Battle.Session.Special.GaugeMax);
            yield return Tap(3, 3);
            Battle.Session.Params.Special.GaugeMax = 99999;
            Assert.That(Battle.Gauge.BanLabel, Is.EqualTo("あと2手"));
            yield return Capture(cam, rt, "wakaba_color_banned.png");
            yield return Tap(2, 2);
            Assert.That(Battle.Gauge.BanLabel, Is.EqualTo("あと1手"));
            yield return Capture(cam, rt, "wakaba_color_banned_1_left.png");

            cam.targetTexture = null;
            Object.Destroy(rt);
        }

        private static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1280, 720),
            new Vector2Int(1600, 1200),
            new Vector2Int(2560, 1080),
        };

        [UnityTest]
        public IEnumerator Gauge_and_cut_in_stay_inside_the_stage_at_other_resolutions()
        {
            var cam = _root.UICamera;
            _config.enemies = new[] { new EnemyConfig("硬い敵", 99999, 0, 9), new EnemyConfig("ボス", 99999, 0, 9) };
            foreach (var res in Resolutions)
            {
                var rt = new RenderTexture(res.x, res.y, 24);
                cam.targetTexture = rt;
                yield return null;
                yield return null;

                _config.cutInTime = 30f;
                yield return Begin(GameMode.Battle, Difficulty.Normal, Wakaba, 500);
                yield return Tap(3, 3);
                Battle.Session.Special.SetGauge(Battle.Session.Special.GaugeMax - 1);
                var target = PointerDown(S(3.5f, 3.5f));
                PointerUp(target, S(3.5f, 3.5f));
                yield return WaitUntil(() => Battle.CutIn.IsShowing);
                yield return WaitRealtime(0.5f);
                Canvas.ForceUpdateCanvases();
                var stage = (RectTransform)_root.Canvas.transform.Find("Stage");
                AssertInside(cam, stage, Battle.Gauge.Root, "ゲージ");
                AssertInside(cam, stage, FindText("CutInName").rectTransform, "技名");
                AssertInside(cam, stage, FindImage("CutInCharacter").rectTransform, "カットインのキャラ");
                yield return Capture(cam, rt, $"{res.x}x{res.y}_cut_in.png");
                _root.ShowTitle();
                yield return null;

                cam.targetTexture = null;
                Object.Destroy(rt);
            }
        }

        private static void AssertInside(Camera cam, RectTransform stage, RectTransform rt, string what)
        {
            var s = ScreenRect(cam, stage);
            var r = ScreenRect(cam, rt);
            Assert.That(r.xMin, Is.GreaterThanOrEqualTo(s.xMin - 1f), what + " " + r + " in " + s);
            Assert.That(r.xMax, Is.LessThanOrEqualTo(s.xMax + 1f), what + " " + r + " in " + s);
            Assert.That(r.yMin, Is.GreaterThanOrEqualTo(s.yMin - 1f), what + " " + r + " in " + s);
            Assert.That(r.yMax, Is.LessThanOrEqualTo(s.yMax + 1f), what + " " + r + " in " + s);
        }

        private static Rect ScreenRect(Camera cam, RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var pts = corners.Select(c => RectTransformUtility.WorldToScreenPoint(cam, c)).ToList();
            return Rect.MinMaxRect(pts.Min(p => p.x), pts.Min(p => p.y), pts.Max(p => p.x), pts.Max(p => p.y));
        }
    }
}
