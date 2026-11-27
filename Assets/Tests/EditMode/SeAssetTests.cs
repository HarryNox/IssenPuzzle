using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using LineBattle.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LineBattle.Tests
{
    /// <summary>Assets/Audio/SE の 18 種の割り当て・読み込み設定・波形（頭の無音・末尾・クリップ）。</summary>
    public class SeAssetTests
    {
        private const string Dir = "Assets/Audio/SE/";

        private static readonly string[] Slots =
        {
            "buttonSe", "lineStartSe", "pauseSe", "resumeSe", "lineClearSe", "chainSe", "playerAttackSe", "enemyHitSe",
            "enemyAttackSe", "playerDamagedSe", "enemyDefeatedSe", "hpLowSe", "clearSe", "gameOverSe", "scoreGainSe",
            "turnsLowSe", "scoreFinishSe", "newRecordSe",
        };

        private static readonly Dictionary<string, string> Borrowed = new Dictionary<string, string> { { "specialSe", "newRecordSe" } };

        /// <summary>くり返し鳴るので、短くしておくスロット。</summary>
        private static readonly string[] Frequent =
            { "buttonSe", "lineStartSe", "lineClearSe", "chainSe", "playerAttackSe", "enemyHitSe", "scoreGainSe" };

        private static SoundConfig Sound => AssetDatabase.LoadAssetAtPath<SoundConfig>("Assets/Settings/Sound.asset");
        private static AudioClip Clip(string slot) => (AudioClip)typeof(SoundConfig).GetField(slot).GetValue(Sound);

        /// <summary>buttonSe → Assets/Audio/SE/SE_Button.wav</summary>
        private static string PathOf(string slot) =>
            Dir + "SE_" + char.ToUpperInvariant(slot[0]) + slot.Substring(1, slot.Length - 3) + ".wav";

        [Test]
        public void Every_se_slot_points_to_its_own_clip()
        {
            var fields = typeof(SoundConfig).GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Where(f => f.FieldType == typeof(AudioClip) && f.Name.EndsWith("Se", StringComparison.Ordinal)).Select(f => f.Name);
            Assert.That(Slots.Concat(Borrowed.Keys), Is.EquivalentTo(fields), "SE のスロットを全部見ている");
            foreach (var kv in Borrowed) Assert.That(Clip(kv.Key), Is.SameAs(Clip(kv.Value)), kv.Key + " は仮に " + kv.Value + " の音");
            var seen = new HashSet<AudioClip>();
            foreach (var slot in Slots)
            {
                Assert.That(Clip(slot), Is.Not.Null, slot);
                Assert.That(AssetDatabase.GetAssetPath(Clip(slot)), Is.EqualTo(PathOf(slot)), slot);
                Assert.That(seen.Add(Clip(slot)), Is.True, slot + " は別の音");
            }
        }

        [Test]
        public void Every_cue_has_its_own_clip()
        {
            Assert.That(Sound.Se(SoundCue.Special), Is.Not.Null);
            var cues = Enum.GetValues(typeof(SoundCue)).Cast<SoundCue>().Where(c => c != SoundCue.Special).ToList();
            Assert.That(cues.Select(c => Sound.Se(c)), Is.All.Not.Null);
            Assert.That(cues.Select(c => Sound.Se(c)).Distinct().Count(), Is.EqualTo(cues.Count));
        }

        [TestCaseSource(nameof(Slots))]
        public void Clip_is_imported_for_instant_playback_and_has_clean_edges(string slot)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(PathOf(slot));
            var s = importer.defaultSampleSettings;
            Assert.That(importer.loadInBackground, Is.False, "その瞬間に鳴らせる");
            Assert.That(s.preloadAudioData, Is.True, "その瞬間に鳴らせる");
            Assert.That(s.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            Assert.That(s.compressionFormat, Is.EqualTo(AudioCompressionFormat.PCM), "短いので圧縮しない（頭と末尾が変わらない）");
            Assert.That(s.sampleRateSetting, Is.EqualTo(AudioSampleRateSetting.PreserveSampleRate));

            var clip = Clip(slot);
            Assert.That(clip.channels, Is.EqualTo(1));
            Assert.That(clip.frequency, Is.EqualTo(44100));
            Assert.That(new FileInfo(PathOf(slot)).Length, Is.EqualTo(44 + clip.samples * 2), "16bit モノラルの WAV と同じ長さ");
            Assert.That(clip.length, Is.InRange(0.05f, 2f));
            if (Frequent.Contains(slot)) Assert.That(clip.length, Is.LessThan(0.31f), "よく鳴る音は短い");

            Assert.That(clip.LoadAudioData(), Is.True);
            var data = new float[clip.samples];
            Assert.That(clip.GetData(data, 0), Is.True);
            float peak = data.Max(Mathf.Abs);
            int head = Array.FindIndex(data, v => Mathf.Abs(v) > 0.00316f); // -50dBFS
            float tail = data.Skip(data.Length - 44).Max(Mathf.Abs);        // 最後の 1ms
            TestContext.WriteLine($"{clip.name} {clip.length:0.000}s peak={20 * Mathf.Log10(peak):0.0}dBFS head={head / 44.1f:0.00}ms tail={tail:0.00000} first={data[0]} last={data[data.Length - 1]}");
            Assert.That(peak, Is.InRange(0.1f, 0.6f), "重なってもクリップしない大きさ");
            Assert.That(head / 44100f, Is.LessThan(0.005f), "頭に無音が無い");
            Assert.That(Mathf.Abs(data[0]), Is.LessThan(0.002f), "頭でクリックしない");
            Assert.That(tail, Is.LessThan(0.002f), "末尾でクリックしない");
        }
    }
}
