using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LineBattle.Tests
{
    /// <summary>実際の Sound.asset の SE が、実際のプレイの流れで鳴る（場面・順番・重なり・音量）。</summary>
    public class SeFlowTests : PlayModeTestBase
    {
        private readonly List<(SoundCue cue, AudioClip clip, float time)> _log = new List<(SoundCue, AudioClip, float)>();

        private void Record()
        {
            _log.Clear();
            _root.Sound.SeRequested += (cue, clip) =>
            {
                Assert.That(clip, Is.Not.Null, $"{cue} に音が入っている");
                _log.Add((cue, clip, Time.time));
            };
        }

        /// <summary>記録を取り出して、その場面で鳴った物をログに残す。実際の音が SE の AudioSource で鳴っていることも確かめる。</summary>
        private List<SoundCue> Take(string when)
        {
            Debug.Log($"[SE] {when}: {string.Join(" → ", _log.Select(x => x.clip.name))}");
            if (_log.Count > 0) Assert.That(_root.Sound.SeSource.isPlaying, Is.True, when + "：SE の AudioSource が鳴っている");
            foreach (var x in _log) Assert.That(x.clip.name, Is.EqualTo("SE_" + x.cue), when);
            var cues = _log.Select(x => x.cue).ToList();
            _log.Clear();
            return cues;
        }

        [UnityTest]
        public IEnumerator Real_clips_play_through_score_attack()
        {
            Record();
            _config.scoreAttackTurns = 4;
            _config.fewTurnsWarning = 1;
            yield return StartScoreAttack(Difficulty.Normal);
            Assert.That(Take("タイトル → スコアアタック開始").Distinct(), Is.EqualTo(new[] { SoundCue.Button }));

            Play.LoadBoard(TutorialBoards.Chain(Play.PuzzleBoard.ColorCount));
            yield return Tap(TutorialBoards.ChainTarget.Col, TutorialBoards.ChainTarget.Row);
            var cues = Take("線を引いて連鎖");
            Assert.That(cues.Take(2), Is.EqualTo(new[] { SoundCue.LineStart, SoundCue.LineClear }));
            Assert.That(cues, Has.Member(SoundCue.Chain));
            Assert.That(cues.Last(), Is.EqualTo(SoundCue.ScoreGain));

            yield return Click("Button_Pause");
            Assert.That(Take("一時停止"), Is.EquivalentTo(new[] { SoundCue.Button, SoundCue.Pause }));
            yield return Click("Button_PauseResume");
            Assert.That(Take("再開"), Is.EquivalentTo(new[] { SoundCue.Button, SoundCue.Resume }));

            yield return Tap(3, 3);
            Assert.That(Take("残り 2 本"), Has.No.Member(SoundCue.TurnsLow));
            yield return Tap(3, 3);
            cues = Take("残り 1 本");
            Assert.That(cues, Has.Member(SoundCue.TurnsLow));
            yield return Tap(3, 3);
            cues = Take("最後の線（初回なのでハイスコア更新）");
            Assert.That(cues.Skip(cues.Count - 2), Is.EqualTo(new[] { SoundCue.ScoreFinish, SoundCue.NewRecord }));
        }

        [UnityTest]
        public IEnumerator Real_clips_play_through_battle_game_over_and_clear()
        {
            Record();
            _config.enemies = new[] { new EnemyConfig("硬い敵", 99999, 40, 1) };
            yield return StartBattle(Difficulty.Normal);
            Take("タイトル → バトル開始");
            yield return Tap(3, 3);
            var cues = Take("攻撃して攻撃される");
            var order = new[] { SoundCue.LineStart, SoundCue.LineClear, SoundCue.PlayerAttack, SoundCue.EnemyHit, SoundCue.EnemyAttack, SoundCue.PlayerDamaged };
            Assert.That(cues.Where(c => c != SoundCue.Chain), Is.EqualTo(order));
            yield return Tap(3, 3);
            Assert.That(Take("HP わずか"), Has.Member(SoundCue.HpLow));
            yield return Tap(3, 3);
            Assert.That(Take("ゲームオーバー").Last(), Is.EqualTo(SoundCue.GameOver));
            yield return Click("Button_Title");
            Take("タイトルへ");

            _config.enemies = new[] { new EnemyConfig("弱い敵", 1, 1, 9) };
            yield return StartBattle(Difficulty.Normal);
            Take("バトル開始");
            yield return Tap(3, 3);
            cues = Take("撃破 → クリア");
            Assert.That(cues.Skip(cues.Count - 3), Is.EqualTo(new[] { SoundCue.EnemyHit, SoundCue.EnemyDefeated, SoundCue.Clear }));
        }

        [UnityTest]
        public IEnumerator Chain_clips_do_not_pile_up_at_the_real_speed()
        {
            // 実際の演出の時間（GameConfig.asset と同じ）で連鎖させ、SE が同時にいくつ鳴っているかを数える
            _config.clearTime = 0.25f;
            _config.fallTime = 0.3f;
            _config.chainPause = 0.15f;
            _config.playerAttackTime = 0.45f;
            _config.enemyAttackTime = 0.45f;
            _config.enemies[0].maxHp = 9999;
            yield return StartBattle(Difficulty.Normal);
            LoadMultiChainBoard();
            Record();
            yield return Tap(0, 2);
            int most = 0;
            foreach (var a in _log)
                most = Math.Max(most, _log.Count(b => b.time <= a.time && b.time + b.clip.length > a.time));
            Debug.Log($"[SE] 同時に鳴った数の最大 = {most}（{string.Join(", ", _log.Select(x => $"{x.clip.name}@{x.time - _log[0].time:0.00}s"))}）");
            Assert.That(_log.Count(x => x.cue == SoundCue.Chain), Is.GreaterThanOrEqualTo(2));
            Assert.That(most, Is.LessThanOrEqualTo(2), "線の引き始めと斬るのほかは重ならない");
            Assert.That(_root.SoundConfig.chainSe.length, Is.LessThan(_config.clearTime + _config.fallTime + _config.chainPause), "連鎖の音は次の連鎖の前に鳴り終わる");
        }

        [UnityTest]
        public IEnumerator Se_volume_zero_is_silent_and_rapid_presses_are_harmless()
        {
            Record();
            _root.Settings.SetSeVolume(0f);
            yield return Click("Button_Settings");
            Assert.That(_root.Sound.SeSource.volume, Is.EqualTo(0f), "SE 音量 0");
            _root.Settings.SetSeVolume(0.8f);
            Assert.That(_root.Sound.SeSource.volume, Is.EqualTo(0.8f).Within(1e-5));
            for (int i = 0; i < 40; i++) _root.Sound.PlaySe(SoundCue.Button); // 1 フレームに 40 回
            yield return null;
            Assert.That(_log.Count(x => x.cue == SoundCue.Button), Is.GreaterThanOrEqualTo(41));
            yield return Click("Button_SettingsBack");
            Assert.That(_root.Current, Is.EqualTo(ScreenId.Title));
            Assert.That(_root.Sound.BgmSource.isPlaying, Is.True, "BGM は鳴り続けている");
        }
    }
}
