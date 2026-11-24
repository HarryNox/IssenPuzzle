using System;
using System.IO;
using System.Linq;
using LineBattle.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    /// <summary>Assets/Audio/BGM の 6 曲の読み込み設定と、Sound.asset の割り当て・代わりの BGM。</summary>
    public class BgmAssetTests
    {
        private const string Dir = "Assets/Audio/BGM/";
        private const string Title = "BGM_Title_B_Shuffle.wav";
        private const string Play = "BGM_Play_A_Pop.wav";
        private const string Finale = "BGM_Finale_C_Drive.wav";

        private const string Clear = "BGM_Result_Clear.wav";
        private const string GameOver = "BGM_Result_GameOver.wav";
        private const string Score = "BGM_Result_Score.wav";

        private static readonly string[] Files = { Title, Play, Finale, Clear, GameOver, Score };

        private static SoundConfig Sound => AssetDatabase.LoadAssetAtPath<SoundConfig>("Assets/Settings/Sound.asset");

        [Test]
        public void Sound_asset_points_to_the_songs()
        {
            void Check(string slot, AudioClip clip, string file)
            {
                Assert.That(clip, Is.Not.Null, slot);
                Assert.That(AssetDatabase.GetAssetPath(clip), Is.EqualTo(Dir + file), slot);
            }
            Check("titleBgm", Sound.titleBgm, Title);
            Check("battleBgm", Sound.battleBgm, Play);
            Check("scoreAttackBgm", Sound.scoreAttackBgm, Play);
            Check("battleBossBgm", Sound.battleBossBgm, Finale);
            Check("scoreAttackFinaleBgm", Sound.scoreAttackFinaleBgm, Finale);
            Check("resultBgm", Sound.resultBgm, Score);
            Check("resultClearBgm", Sound.resultClearBgm, Clear);
            Check("resultGameOverBgm", Sound.resultGameOverBgm, GameOver);
            Check("scoreResultBgm", Sound.scoreResultBgm, Score);
            Assert.That(Sound.bgmFadeTime, Is.EqualTo(0.5f).Within(1e-4));
        }

        [TestCaseSource(nameof(Files))]
        public void Imported_clip_keeps_the_length_of_the_wav_and_the_loop_seam(string file)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(Dir + file);
            var s = importer.defaultSampleSettings;
            Assert.That(importer.forceToMono, Is.False);
            Assert.That(importer.loadInBackground, Is.False, "切り替えた瞬間に鳴らせる");
            Assert.That(s.preloadAudioData, Is.True, "切り替えた瞬間に鳴らせる");
            Assert.That(s.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            Assert.That(s.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis));
            Assert.That(s.sampleRateSetting, Is.EqualTo(AudioSampleRateSetting.PreserveSampleRate));

            var wav = ReadWav(Dir + file, out int channels, out int rate);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Dir + file);
            Assert.That(clip.channels, Is.EqualTo(channels));
            Assert.That(clip.frequency, Is.EqualTo(rate));
            Assert.That(clip.samples, Is.EqualTo(wav.Length / channels), "サンプル数が元の WAV と同じ");

            // 圧縮後の波形：元と同じ位置に同じ音があり、末尾 → 先頭の段差が、曲の中のふつうの段差に収まっている
            Assert.That(clip.LoadAudioData(), Is.True);
            var data = new float[clip.samples * clip.channels];
            Assert.That(clip.GetData(data, 0), Is.True);
            double err = 0, power = 0;
            for (int i = 0; i < data.Length; i++)
            {
                err += (data[i] - wav[i]) * (double)(data[i] - wav[i]);
                power += wav[i] * (double)wav[i];
            }
            double snr = 10 * Math.Log10(power / err);
            float seam = 0f;
            var steps = new float[clip.samples - 1];
            for (int c = 0; c < channels; c++)
            {
                seam = Mathf.Max(seam, Mathf.Abs(data[c] - data[data.Length - channels + c]));
                for (int i = 0; i < steps.Length; i++)
                    steps[i] = Mathf.Max(steps[i], Mathf.Abs(data[(i + 1) * channels + c] - data[i * channels + c]));
            }
            Array.Sort(steps);
            float p99 = steps[(int)(steps.Length * 0.99f)];
            TestContext.WriteLine($"{file} samples={clip.samples} wav={wav.Length / channels} {rate}Hz {channels}ch SNR={snr:0.0}dB seam={seam:0.0000} p99={p99:0.0000}");
            Assert.That(snr, Is.GreaterThan(20.0), "ずれ・欠けが無い");
            Assert.That(seam, Is.LessThan(p99), "ループの継ぎ目");
        }

        [Test]
        public void Empty_finale_slots_fall_back_to_the_normal_bgm()
        {
            var cfg = ScriptableObject.CreateInstance<SoundConfig>();
            var battle = AudioClip.Create("battle", 441, 1, 44100, false);
            var score = AudioClip.Create("score", 441, 1, 44100, false);
            var boss = AudioClip.Create("boss", 441, 1, 44100, false);
            var few = AudioClip.Create("few", 441, 1, 44100, false);
            Assert.That(cfg.Bgm(BgmCue.BattleBoss), Is.Null);
            Assert.That(cfg.Bgm(BgmCue.ScoreAttackFinale), Is.Null);
            cfg.battleBgm = battle;
            cfg.scoreAttackBgm = score;
            Assert.That(cfg.Bgm(BgmCue.BattleBoss), Is.SameAs(battle));
            Assert.That(cfg.Bgm(BgmCue.ScoreAttackFinale), Is.SameAs(score));
            cfg.battleBossBgm = boss;
            cfg.scoreAttackFinaleBgm = few;
            Assert.That(cfg.Bgm(BgmCue.BattleBoss), Is.SameAs(boss));
            Assert.That(cfg.Bgm(BgmCue.ScoreAttackFinale), Is.SameAs(few));
            foreach (var o in new Object[] { cfg, battle, score, boss, few }) Object.DestroyImmediate(o);
        }

        [Test]
        public void Game_config_switches_to_the_finale_bgm_at_five_lines_left()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Settings/GameConfig.asset");
            Assert.That(config.finaleBgmTurns, Is.EqualTo(5));
            Assert.That(config.fewTurnsWarning, Is.EqualTo(3), "SE の設定は別");
            var fresh = ScriptableObject.CreateInstance<GameConfig>();
            Assert.That(fresh.finaleBgmTurns, Is.EqualTo(5));
            Object.DestroyImmediate(fresh);
        }

        /// <summary>16bit PCM の WAV を読む（-1〜1、チャンネルは交互）。</summary>
        private static float[] ReadWav(string path, out int channels, out int rate)
        {
            var b = File.ReadAllBytes(path);
            channels = rate = 0;
            for (int p = 12; p + 8 <= b.Length;)
            {
                var id = new string(b.Skip(p).Take(4).Select(x => (char)x).ToArray());
                int size = BitConverter.ToInt32(b, p + 4);
                if (id == "fmt ")
                {
                    channels = BitConverter.ToInt16(b, p + 10);
                    rate = BitConverter.ToInt32(b, p + 12);
                    Assert.That(BitConverter.ToInt16(b, p + 22), Is.EqualTo(16), "16bit");
                }
                if (id == "data")
                {
                    var data = new float[size / 2];
                    for (int i = 0; i < data.Length; i++) data[i] = BitConverter.ToInt16(b, p + 8 + i * 2) / 32768f;
                    return data;
                }
                p += 8 + size + (size & 1);
            }
            throw new InvalidDataException(path);
        }
    }
}
