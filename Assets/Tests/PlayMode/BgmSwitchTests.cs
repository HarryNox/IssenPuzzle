using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    /// <summary>場面ごとの BGM の切り替え（実際の Sound.asset の曲で、タイトル B・プレイ中 A・終盤 C・リザルト 3 曲）とクロスフェード。</summary>
    public class BgmSwitchTests : PlayModeTestBase
    {
        private const string A = "BGM_Play_A_Pop";
        private const string B = "BGM_Title_B_Shuffle";
        private const string C = "BGM_Finale_C_Drive";
        private const string Clear = "BGM_Result_Clear";
        private const string GameOver = "BGM_Result_GameOver";
        private const string ScoreResult = "BGM_Result_Score";

        private SoundPlayer Sound => _root.Sound;

        /// <summary>鳴っている BGM の AudioSource（フェードの途中は 2 つ以上）。</summary>
        private List<AudioSource> PlayingBgm() =>
            Sound.GetComponents<AudioSource>().Where(s => s != Sound.SeSource && s.isPlaying).ToList();

        private IEnumerator WaitFade(float timeout = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (Sound.IsFading && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Sound.IsFading, Is.False, "フェードが終わる");
        }

        /// <summary>フェードが終わると、鳴っているのはその曲だけで、音量は設定どおり（null なら何も鳴らない）。</summary>
        private IEnumerator Expect(string clip, string when)
        {
            yield return WaitFade();
            var playing = PlayingBgm();
            Debug.Log($"[BGM] {when}: {(playing.Count == 0 ? "(無音)" : string.Join(" + ", playing.Select(s => $"{s.clip.name} vol={s.volume:0.000} loop={s.loop}")))}");
            if (clip == null)
            {
                Assert.That(playing, Is.Empty, when);
                yield break;
            }
            Assert.That(playing.Select(s => s.clip.name), Is.EqualTo(new[] { clip }), when);
            Assert.That(playing[0], Is.SameAs(Sound.BgmSource), when);
            Assert.That(playing[0].loop, Is.True, when + "：ループ再生");
            Assert.That(playing[0].volume, Is.EqualTo(_root.Settings.BgmVolume).Within(1e-5), when + "：設定の音量");
        }

        /// <summary>写しの SoundConfig に差し替える（Sound.asset には触らない）。</summary>
        private SoundConfig UseCopy()
        {
            var cfg = Object.Instantiate(_root.SoundConfig);
            _disposables.Add(cfg);
            _root.SoundConfig = cfg;
            return cfg;
        }

        private void OneHpEnemies()
        {
            foreach (var e in _config.enemies) e.maxHp = 1;
        }

        // ------------------------------------------------------------ 場面ごとの曲

        [UnityTest]
        public IEnumerator Score_attack_flow_plays_b_then_a_then_c_and_returns()
        {
            yield return Expect(B, "タイトル");
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Expect(A, "スコアアタック開始（残り 20 本）");
            for (int left = 19; left >= 1; left--)
            {
                yield return Tap(3, 3);
                Assert.That(_root.ScoreAttack.Session.TurnsLeft, Is.EqualTo(left));
                yield return Expect(left <= 5 ? C : A, $"残り {left} 本");
            }
            yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            yield return Expect(ScoreResult, "スコアアタックのリザルト");

            yield return Click("Button_Retry");
            yield return Expect(B, "リトライの確認");
            yield return Click("Button_TutorialNo");
            yield return Expect(A, "リトライ（リザルトから）");

            for (int i = 0; i < 15; i++) yield return Tap(3, 3);
            yield return Expect(C, "残り 5 本");
            yield return Click("Button_Pause");
            yield return Expect(C, "一時停止中");
            yield return Click("Button_PauseRetry");
            yield return Expect(B, "一時停止からリトライの確認");
            yield return Click("Button_TutorialNo");
            yield return Expect(A, "一時停止からリトライ");

            for (int i = 0; i < 15; i++) yield return Tap(3, 3);
            yield return Expect(C, "残り 5 本");
            yield return Click("Button_Pause");
            yield return Click("Button_PauseTitle");
            yield return Expect(B, "一時停止からタイトルへ");
        }

        [UnityTest]
        public IEnumerator Battle_flow_switches_to_c_when_the_last_enemy_appears()
        {
            OneHpEnemies();
            yield return StartBattle(Difficulty.Normal);
            for (int round = 0; round < 3; round++)
            {
                for (int i = 0; i < 6; i++)
                {
                    Assert.That(Battle.Session.State.EnemyIndex, Is.EqualTo(i));
                    yield return Expect(i == 5 ? C : A, $"{i + 1} 体目 {Battle.EnemyNameLabel}");
                    if (i < 5) yield return Tap(3, 3);
                }
                if (round == 0)
                {
                    yield return Tap(3, 3);
                    Assert.That(_root.LastResultWasClear, Is.True);
                    yield return Expect(Clear, "クリアのリザルト");
                    yield return Click("Button_Retry");
                }
                else
                {
                    yield return Click("Button_Pause");
                    if (round == 2) break;
                    yield return Click("Button_PauseRetry");
                }
                yield return Expect(B, "リトライの確認");
                yield return Click("Button_TutorialNo");
                yield return Expect(A, "リトライ");
            }
            yield return Click("Button_PauseTitle");
            yield return Expect(B, "タイトルへ");
        }

        [UnityTest]
        public IEnumerator Boss_bgm_starts_when_the_boss_is_shown_not_when_the_line_is_drawn()
        {
            OneHpEnemies();
            _config.enemies = _config.enemies.Skip(4).ToArray(); // おに・うらおに
            yield return StartBattle(Difficulty.Normal);
            yield return Expect(A, "おに");
            _config.enemyChangeTime = 0.5f;
            var p = S(3.5f, 3.5f);
            PointerUp(PointerDown(p), p);
            Assert.That(Battle.Session.State.EnemyIndex, Is.EqualTo(1), "ルール側はもう次の敵");
            yield return null;
            yield return null;
            Assert.That(Play.IsBusy, Is.True, "まだ撃破の演出中");
            Assert.That(Sound.BgmSource.clip.name, Is.EqualTo(A), "撃破の演出中はまだ A");
            yield return WaitTurnEnd();
            yield return Expect(C, "うらおにが出た");
        }

        [UnityTest]
        public IEnumerator Losing_to_the_boss_then_retry_returns_to_a()
        {
            _config.enemies = new[] { new EnemyConfig("弱い敵", 1, 1, 9), new EnemyConfig("ボス", 99999, 999, 1) };
            yield return StartBattle(Difficulty.Normal);
            yield return Expect(A, "1 体目");
            yield return Tap(3, 3);
            yield return Expect(C, "ボス");
            yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(_root.LastResultWasClear, Is.False);
            yield return Expect(GameOver, "ゲームオーバーのリザルト");
            yield return Click("Button_Retry");
            yield return Click("Button_TutorialNo");
            yield return Expect(A, "リトライ");
        }

        // ------------------------------------------------------------ リザルト

        public enum ResultKind { Clear, GameOver, Score }

        private static string ResultSong(ResultKind kind) =>
            kind == ResultKind.Clear ? Clear : kind == ResultKind.GameOver ? GameOver : ScoreResult;

        private IEnumerator PlayToResult(ResultKind kind)
        {
            _config.scoreAttackTurns = 6;
            _config.enemies = kind == ResultKind.Clear
                ? new[] { new EnemyConfig("弱い敵", 1, 1, 9), new EnemyConfig("ボス", 1, 1, 9) }
                : new[] { new EnemyConfig("強い敵", 99999, 999, 1), new EnemyConfig("ボス", 99999, 999, 1) };
            if (kind == ResultKind.Score) yield return StartScoreAttack(Difficulty.Normal);
            else yield return StartBattle(Difficulty.Normal);
            yield return Expect(A, $"{kind} プレイ開始");
            for (int i = 0; i < 6 && _root.Current != ScreenId.Result; i++) yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            Assert.That(_root.LastResultWasClear, Is.EqualTo(kind == ResultKind.Clear));
            Assert.That(Sound.BgmSource.clip.name, Is.EqualTo(ResultSong(kind)), "リザルトに移った時");
            Assert.That(Sound.BgmSource.timeSamples, Is.LessThan(Sound.BgmSource.clip.frequency), "曲の頭から");
        }

        [UnityTest]
        public IEnumerator Result_plays_its_song_and_retry_or_title_leaves_it([Values] ResultKind kind)
        {
            for (int round = 0; round < 2; round++)
            {
                yield return PlayToResult(kind);
                yield return Expect(ResultSong(kind), $"{kind} リザルト");
                yield return Click("Button_Retry");
                yield return Expect(B, $"{kind} リザルト → リトライの確認");
                yield return Click("Button_TutorialNo");
                yield return Expect(A, $"{kind} リザルト → リトライ");
                for (int i = 0; i < 6 && _root.Current != ScreenId.Result; i++) yield return Tap(3, 3);
                yield return Expect(ResultSong(kind), $"{kind} 2 回目のリザルト");
                yield return Click("Button_Title");
                yield return Expect(B, $"{kind} リザルト → タイトル");
            }
        }

        [UnityTest]
        public IEnumerator Leaving_the_result_at_once_leaves_only_the_next_song([Values] ResultKind kind)
        {
            UseCopy().bgmFadeTime = 0.5f;
            yield return PlayToResult(kind);
            Assert.That(Sound.IsFading, Is.True, "まだフェードの途中");
            yield return Click("Button_Title");
            yield return Expect(B, $"{kind} リザルト → すぐタイトル");

            yield return PlayToResult(kind);
            Assert.That(Sound.IsFading, Is.True, "まだフェードの途中");
            yield return Click("Button_Retry");
            yield return Click("Button_TutorialNo");
            yield return Expect(A, $"{kind} リザルト → すぐリトライ");
        }

        [UnityTest]
        public IEnumerator Bgm_volume_zero_is_silent_in_the_result([Values] ResultKind kind)
        {
            _root.Settings.SetBgmVolume(0f);
            yield return PlayToResult(kind);
            foreach (var s in PlayingBgm()) Assert.That(s.volume, Is.EqualTo(0f), "フェード中も音量 0");
            yield return Expect(ResultSong(kind), $"{kind} リザルト（音量 0）");
            _root.Settings.SetBgmVolume(0.8f);
            yield return Expect(ResultSong(kind), $"{kind} リザルト（音量を 80 に戻す）");
        }

        [UnityTest]
        public IEnumerator Empty_result_slots_use_the_shared_song_and_all_empty_is_silent([Values] ResultKind kind)
        {
            var cfg = UseCopy();
            cfg.resultClearBgm = cfg.resultGameOverBgm = cfg.scoreResultBgm = null;
            var shared = kind == ResultKind.Clear ? cfg.titleBgm : cfg.battleBossBgm;
            cfg.resultBgm = shared;
            if (kind == ResultKind.Clear) _root.ShowResult(true);
            else if (kind == ResultKind.GameOver) _root.ShowResult(false);
            else _root.ShowScoreResult(1);
            yield return Expect(shared.name, $"{kind} 代わりの曲");
            cfg.resultBgm = null;
            if (kind == ResultKind.Score) _root.ShowScoreResult(1);
            else _root.ShowResult(kind == ResultKind.Clear);
            yield return Expect(null, $"{kind} 全部空");
        }

        // ------------------------------------------------------------ チュートリアル

        /// <summary>チュートリアルを最後まで進め、その間ずっと A のままか確かめる（残り本数・最後の敵の条件に入っていても）。</summary>
        private IEnumerator RunTutorial(GameMode mode)
        {
            var requested = new List<BgmCue>();
            yield return OpenConfirm(mode, Difficulty.Normal);
            yield return Click("Button_TutorialYes");
            Sound.BgmRequested += (c, _) => { if (_root.Current == ScreenId.Tutorial) requested.Add(c); };
            yield return Expect(A, $"{mode} チュートリアル開始");
            bool finaleSeen = false;
            for (int guard = 0; guard < 30 && _root.Current == ScreenId.Tutorial; guard++)
            {
                if (_root.TutorialGuide.NextButtonVisible)
                {
                    if (_root.TutorialGuide.Progress.IsLastStep) break;
                    yield return Click("Button_TutorialNext");
                }
                else yield return Tap(TutorialBoards.ChainTarget.Col, TutorialBoards.ChainTarget.Row);
                finaleSeen |= Play.IsFinale;
                yield return Expect(A, $"{mode} チュートリアル {_root.TutorialGuide.Progress.Index + 1}");
            }
            Assert.That(finaleSeen, Is.True, "終盤の条件には入っている");
            Assert.That(requested.Intersect(new[] { BgmCue.BattleBoss, BgmCue.ScoreAttackFinale }), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Tutorial_never_switches_to_c()
        {
            _config.scoreAttackTurns = 6;
            yield return RunTutorial(GameMode.ScoreAttack);
            int before = Sound.BgmSource.timeSamples;
            yield return Click("Button_TutorialNext");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.ScoreAttack));
            yield return Expect(A, "スコアアタックの本編");
            Assert.That(Sound.BgmSource.timeSamples, Is.GreaterThanOrEqualTo(before), "頭から鳴り直さない");
            _root.ShowTitle();
            yield return null;

            _config.enemies = new[] { new EnemyConfig("弱い敵", 1, 1, 9), new EnemyConfig("ボス", 1, 1, 9) };
            yield return RunTutorial(GameMode.Battle);
            yield return Click("Button_TutorialNext");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Battle));
            yield return Expect(A, "バトルの本編");
        }

        // ------------------------------------------------------------ 境界

        [UnityTest]
        public IEnumerator Zero_finale_turns_never_switches()
        {
            _config.finaleBgmTurns = 0;
            _config.scoreAttackTurns = 3;
            yield return StartScoreAttack(Difficulty.Normal);
            for (int left = 3; left >= 1; left--)
            {
                yield return Expect(A, $"設定 0・残り {left} 本");
                yield return Tap(3, 3);
            }
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            yield return Expect(ScoreResult, "リザルト");
        }

        [UnityTest]
        public IEnumerator Finale_turns_setting_is_respected()
        {
            _config.finaleBgmTurns = 1;
            _config.scoreAttackTurns = 3;
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Expect(A, "設定 1・残り 3 本");
            yield return Tap(3, 3);
            yield return Expect(A, "設定 1・残り 2 本");
            yield return Tap(3, 3);
            yield return Expect(C, "設定 1・残り 1 本");
        }

        [UnityTest]
        public IEnumerator Turn_limit_within_the_setting_starts_with_c([Values(1, 5, 6)] int turns)
        {
            _config.scoreAttackTurns = turns;
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Expect(turns <= 5 ? C : A, $"上限 {turns} 本の開始");
            for (int i = 0; i < turns; i++) yield return Tap(3, 3);
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
            yield return Expect(ScoreResult, "リザルト");
            yield return Click("Button_Title");
            yield return Expect(B, "タイトル");
        }

        [UnityTest]
        public IEnumerator Empty_finale_slots_keep_the_normal_bgm_without_restarting()
        {
            var cfg = UseCopy();
            cfg.battleBossBgm = null;
            cfg.scoreAttackFinaleBgm = null;
            _config.scoreAttackTurns = 6;
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Expect(A, "残り 6 本");
            Sound.BgmSource.timeSamples = 1000000;
            yield return Tap(3, 3);
            yield return Expect(A, "残り 5 本（スロットが空）");
            Assert.That(Sound.BgmSource.timeSamples, Is.GreaterThanOrEqualTo(1000000), "鳴り直さない");
            _root.ShowTitle();

            OneHpEnemies();
            yield return StartBattle(Difficulty.Normal);
            for (int i = 0; i < 5; i++) yield return Tap(3, 3);
            Assert.That(Play.IsFinale, Is.True);
            yield return Expect(A, "うらおに（スロットが空）");
        }

        [UnityTest]
        public IEnumerator All_slots_empty_plays_nothing()
        {
            var cfg = ScriptableObject.CreateInstance<SoundConfig>();
            _disposables.Add(cfg);
            _root.SoundConfig = cfg;
            _config.scoreAttackTurns = 2;
            _config.enemies = new[] { new EnemyConfig("弱い敵", 1, 1, 9), new EnemyConfig("ボス", 1, 1, 9) };
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Expect(null, "スコアアタック");
            yield return Tap(3, 3);
            yield return Tap(3, 3);
            yield return Click("Button_Title");
            yield return StartBattle(Difficulty.Normal);
            yield return Tap(3, 3);
            yield return Tap(3, 3);
            Assert.That(_root.LastResultWasClear, Is.True);
            yield return Expect(null, "リザルト");
        }

        [UnityTest]
        public IEnumerator Single_enemy_is_the_last_enemy_from_the_start()
        {
            _config.enemies = new[] { new EnemyConfig("ボス", 1, 1, 9) };
            yield return StartBattle(Difficulty.Normal);
            yield return Expect(C, "1 体だけ");
            yield return Tap(3, 3);
            Assert.That(_root.LastResultWasClear, Is.True);
            yield return Expect(Clear, "リザルト");
            yield return Click("Button_Retry");
            yield return Expect(B, "リトライの確認");
            yield return Click("Button_TutorialNo");
            yield return Expect(C, "リトライ（最後の敵から始まる）");
        }

        // ------------------------------------------------------------ 鳴り直さない

        [UnityTest]
        public IEnumerator Same_song_continues_across_screens_and_lines()
        {
            yield return Expect(B, "タイトル");
            var source = Sound.BgmSource;
            source.timeSamples = 1000000;
            var steps = new[]
            {
                "Button_Credits", "Button_CreditsBack", "Button_Settings", "Button_SettingsBack",
                "Button_ScoreAttack", "Button_DifficultyBack", "Button_ScoreAttack", "Button_Normal", "Button_CharacterDecide",
            };
            foreach (var b in steps)
            {
                yield return Click(b);
                Assert.That(Sound.BgmSource, Is.SameAs(source), b);
                Assert.That(Sound.IsFading, Is.False, b);
                Assert.That(source.isPlaying && source.timeSamples >= 1000000, Is.True, b + "：続きから");
            }
            yield return Click("Button_TutorialNo");
            yield return Expect(A, "スコアアタック");
            Sound.BgmSource.timeSamples = 1000000;
            for (int i = 0; i < 14; i++) yield return Tap(3, 3);
            Assert.That(Sound.BgmSource.timeSamples, Is.GreaterThanOrEqualTo(1000000), "A は線を引いても続く");
            yield return Tap(3, 3);
            yield return Expect(C, "残り 5 本");
            Sound.BgmSource.timeSamples = 1000000;
            for (int i = 0; i < 4; i++) yield return Tap(3, 3);
            yield return Expect(C, "残り 1 本");
            Assert.That(Sound.BgmSource.timeSamples, Is.GreaterThanOrEqualTo(1000000), "C は線ごとに鳴り直さない");
        }

        [UnityTest]
        public IEnumerator Songs_loop_past_the_end([Values(BgmCue.Title, BgmCue.Battle, BgmCue.BattleBoss, BgmCue.ResultClear, BgmCue.ResultGameOver, BgmCue.ScoreResult)] BgmCue cue)
        {
            UseCopy().bgmFadeTime = 0f;
            Sound.PlayBgm(cue);
            var source = Sound.BgmSource;
            int end = source.clip.samples;
            source.timeSamples = end - source.clip.frequency / 5; // 終わりの 0.2 秒前
            float deadline = Time.realtimeSinceStartup + 5f;
            while (source.timeSamples > end / 2 && Time.realtimeSinceStartup < deadline) yield return null;
            Debug.Log($"[BGM] ループ {source.clip.name}: 終わりを過ぎた位置 {source.timeSamples} / {end}");
            Assert.That(source.isPlaying, Is.True);
            Assert.That(source.timeSamples, Is.LessThan(source.clip.frequency), "頭に戻って鳴り続ける");
        }

        // ------------------------------------------------------------ フェード

        [UnityTest]
        public IEnumerator Crossfade_follows_the_volume_setting_and_ends_at_it()
        {
            UseCopy().bgmFadeTime = 0.6f;
            _root.Settings.SetBgmVolume(0.5f);
            Assert.That(Sound.BgmSource.volume, Is.EqualTo(0.5f).Within(1e-5), "最初の曲はフェードせず設定の音量");
            var b = Sound.BgmSource;
            yield return OpenConfirm(GameMode.ScoreAttack, Difficulty.Normal);
            _root.StartMode(GameMode.ScoreAttack, Difficulty.Normal);
            var a = Sound.BgmSource;
            Assert.That(a, Is.Not.SameAs(b));
            Assert.That(a.volume, Is.EqualTo(0f).Within(1e-5), "入ってくる曲は 0 から");
            float start = Time.realtimeSinceStartup;
            float prevA = -1f, prevB = 2f, vol = 0.5f;
            int overlapped = 0;
            while (Sound.IsFading && Time.realtimeSinceStartup < start + 5f)
            {
                float elapsed = Time.realtimeSinceStartup - start;
                if (vol == 0.5f && elapsed > 0.2f)
                {
                    float ratio = a.volume / vol;
                    vol = 1f;
                    _root.Settings.SetBgmVolume(vol);
                    Assert.That(a.volume, Is.EqualTo(ratio).Within(1e-3), "フェード中の音量変更はその場で効く");
                }
                float ra = a.volume / vol, rb = b.isPlaying ? b.volume / vol : 0f;
                Assert.That(ra, Is.GreaterThanOrEqualTo(prevA - 1e-4).And.LessThanOrEqualTo(1f + 1e-4));
                Assert.That(rb, Is.LessThanOrEqualTo(prevB + 1e-4));
                Assert.That(ra * ra + rb * rb, Is.EqualTo(1f).Within(1e-3), "重なっている間も合わせた大きさは同じ");
                if (a.isPlaying && b.isPlaying && a.volume > 0.05f && b.volume > 0.05f) overlapped++;
                prevA = ra;
                prevB = rb;
                yield return null;
            }
            float took = Time.realtimeSinceStartup - start;
            Debug.Log($"[BGM] フェード {took:0.000} 秒、重なったフレーム {overlapped}");
            Assert.That(vol, Is.EqualTo(1f), "フェードの途中で音量を変えた");
            Assert.That(overlapped, Is.GreaterThan(0));
            Assert.That(took, Is.InRange(0.4f, 1.2f));
            yield return Expect(A, "フェード後");
            _root.Settings.SetBgmVolume(0f);
            yield return Expect(A, "音量 0");
        }

        [UnityTest]
        public IEnumerator Fade_goes_on_while_paused_and_slider_in_pause_settings_works()
        {
            UseCopy().bgmFadeTime = 0.5f;
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Click("Button_Pause");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(Sound.IsFading, Is.True, "フェードの途中で一時停止");
            yield return Click("Button_PauseSettings");
            _root.BgmSlider.value = 0.2f;
            foreach (var s in PlayingBgm()) Assert.That(s.volume, Is.LessThanOrEqualTo(0.2f + 1e-4));
            yield return Expect(A, "一時停止中にフェードが終わる");
            Assert.That(Sound.BgmSource.volume, Is.EqualTo(0.2f).Within(1e-5));
        }

        [UnityTest]
        public IEnumerator Screen_changes_during_a_fade_end_in_the_right_song()
        {
            var cfg = UseCopy();
            cfg.bgmFadeTime = 1f;
            cfg.resultBgm = null;
            cfg.scoreResultBgm = null;
            // B → A の途中でタイトルへ：B は止まっていないので続きから戻る
            var b = Sound.BgmSource;
            b.timeSamples = 1000000;
            yield return StartScoreAttack(Difficulty.Normal);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.That(PlayingBgm().Count, Is.EqualTo(2));
            float volume = b.volume;
            _root.ShowTitle();
            Assert.That(Sound.BgmSource, Is.SameAs(b));
            Assert.That(b.volume, Is.EqualTo(volume).Within(0.05f), "音量が飛ばない");
            yield return Expect(B, "フェード中にタイトルへ");
            Assert.That(b.timeSamples, Is.GreaterThanOrEqualTo(1000000), "頭から鳴り直さない");

            // B → A → C → B を続けて：最後の場面の曲だけが残る
            _config.scoreAttackTurns = 6;
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Tap(3, 3);
            Assert.That(Sound.BgmSource.clip.name, Is.EqualTo(C));
            Assert.That(PlayingBgm().Select(s => s.clip.name), Is.EquivalentTo(new[] { A, B, C }), "3 曲が重なる途中");
            yield return Expect(C, "B → A → C");
            _root.ShowTitle();
            yield return null;
            yield return StartScoreAttack(Difficulty.Normal);
            yield return Expect(A, "C → B → A");
            Assert.That(Sound.GetComponents<AudioSource>().Length, Is.LessThanOrEqualTo(4), "BGM の AudioSource は曲数まで（＋SE）");

            // フェード中にリザルト（無音）へ：すぐ止まり、次の曲は設定の音量で始まる
            yield return Tap(3, 3);
            Assert.That(Sound.IsFading, Is.True);
            _root.ShowScoreResult(1);
            Assert.That(PlayingBgm(), Is.Empty, "リザルトはすぐ無音");
            Assert.That(Sound.BgmSource.volume, Is.EqualTo(_root.Settings.BgmVolume).Within(1e-5));
            yield return Click("Button_Title");
            Assert.That(Sound.IsFading, Is.False, "無音からはフェードしない");
            yield return Expect(B, "リザルトからタイトル");
        }

        [UnityTest]
        public IEnumerator Zero_fade_time_switches_at_once()
        {
            UseCopy().bgmFadeTime = 0f;
            yield return StartScoreAttack(Difficulty.Normal);
            Assert.That(Sound.IsFading, Is.False);
            yield return Expect(A, "フェード 0 秒");
        }
    }
}
