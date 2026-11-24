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
    /// <summary>敵 6 体：ポーズ（待機・攻撃・被弾・撃破）の切り替え、画像の割り当てと整数倍の表示、キャプチャ。</summary>
    public class EnemyTests : PlayModeTestBase
    {
        private static readonly string[] Folders = { "chochin", "shizuku", "hitodama", "kabekun", "oni", "uraoni" };

        private Sprite MakeSprite(string name, int w = 64, int h = 64)
        {
            var tex = new Texture2D(w, h) { filterMode = FilterMode.Point };
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            s.name = name;
            _disposables.Add(tex);
            _disposables.Add(s);
            return s;
        }

        private IEnumerator TapRecording(List<Sprite> seen)
        {
            var p = S(3.5f, 3.5f);
            PointerUp(PointerDown(p), p);
            var battle = Battle;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (battle != null && battle.IsBusy && Time.realtimeSinceStartup < deadline)
            {
                var now = battle.EnemyImage.sprite;
                if (seen.Count == 0 || seen[seen.Count - 1] != now) seen.Add(now);
                yield return null;
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Every_enemy_switches_damaged_attack_and_defeated_poses([NUnit.Framework.Range(0, 5)] int index)
        {
            var skin = Object.Instantiate(_root.Skin);
            _disposables.Add(skin);
            skin.enemies = Enumerable.Range(0, 6).Select(i => new EnemySprites
            {
                idle = MakeSprite($"{i}_idle"),
                attack = MakeSprite($"{i}_attack"),
                damaged = MakeSprite($"{i}_damaged"),
                defeated = MakeSprite($"{i}_defeated"),
            }).ToArray();
            _root.Skin = skin;
            for (int i = 0; i < 6; i++)
            {
                _config.enemies[i].maxHp = i == index ? 500 : 1;
                _config.enemies[i].attackInterval = 1;
            }
            yield return StartBattle(Difficulty.Normal);
            for (int i = 0; i < index; i++) yield return Tap(3, 3);
            Assert.That(Battle.Session.State.EnemyIndex, Is.EqualTo(index));
            Assert.That(Battle.EnemyNameLabel, Is.EqualTo(_config.enemies[index].displayName));
            var e = skin.enemies[index];
            Assert.That(Battle.EnemyImage.sprite, Is.SameAs(e.idle));

            _config.playerAttackTime = _config.enemyAttackTime = _config.enemyChangeTime = 0.2f;
            var seen = new List<Sprite>();
            yield return TapRecording(seen);
            Assert.That(seen.SkipWhile(s => s == e.idle), Is.EqualTo(new[] { e.damaged, e.attack }), "被弾 → 攻撃");
            Assert.That(Battle.EnemyImage.sprite, Is.SameAs(e.idle), "終わったら待機に戻る");

            Battle.Session.State.PlayerAttack(Battle.Session.State.EnemyHp - 1); // 残り 1 にして、次の線で倒す
            seen.Clear();
            yield return TapRecording(seen);
            Assert.That(seen.SkipWhile(s => s == e.idle).Take(2), Is.EqualTo(new[] { e.damaged, e.defeated }), "被弾 → 撃破");
            if (index < 5)
            {
                Assert.That(_root.Current, Is.EqualTo(ScreenId.Battle));
                Assert.That(Battle.EnemyImage.sprite, Is.SameAs(skin.enemies[index + 1].idle), "次の敵が出る");
                Assert.That(Battle.EnemyImage.color.a, Is.EqualTo(1f));
            }
            else
            {
                Assert.That(_root.Current, Is.EqualTo(ScreenId.Result));
                Assert.That(_root.LastResultWasClear, Is.True, "最後の敵を倒すとクリア");
            }
        }

        [UnityTest]
        public IEnumerator Enemy_is_shown_at_integer_scale_and_large_images_shrink()
        {
            var skin = Object.Instantiate(_root.Skin);
            _disposables.Add(skin);
            skin.enemies = new[]
            {
                new EnemySprites { idle = MakeSprite("small", 80, 80) },
                new EnemySprites { idle = MakeSprite("big", 120, 120) },
                new EnemySprites { idle = MakeSprite("huge", 512, 512) },
                new EnemySprites(),
            };
            _root.Skin = skin;
            foreach (var e in _config.enemies) e.maxHp = 1;
            yield return StartBattle(Difficulty.Normal);
            var rt = Battle.EnemyImage.rectTransform;
            Assert.That(rt.sizeDelta, Is.EqualTo(new Vector2(240, 240)), "80x80 は 3 倍");
            yield return Tap(3, 3);
            Assert.That(rt.sizeDelta, Is.EqualTo(new Vector2(360, 360)), "120x120 も 3 倍");
            yield return Tap(3, 3);
            Assert.That(rt.sizeDelta, Is.EqualTo(BattleScreen.EnemyBox), "大きい画像は縮める");
            yield return Tap(3, 3);
            Assert.That(Battle.EnemyImage.color, Is.EqualTo(Color.white));
            Assert.That(rt.sizeDelta, Is.EqualTo(new Vector2(300, 300)), "画像が無い敵は四角");
        }

        [UnityTest]
        public IEnumerator Real_skin_enemy_images_are_assigned_and_pixel_perfect()
        {
            var enemies = _root.Skin.enemies;
            Assert.That(enemies.Length, Is.EqualTo(6));
            foreach (var e in _config.enemies) e.maxHp = 1;
            yield return StartBattle(Difficulty.Normal);
            for (int i = 0; i < 6; i++)
            {
                var sprites = new[] { enemies[i].idle, enemies[i].attack, enemies[i].damaged, enemies[i].defeated };
                Assert.That(sprites, Has.None.Null, Folders[i] + " の 4 ポーズ");
                Assert.That(sprites.Select(s => s.name), Is.EqualTo(new[] { "idle", "attack", "damaged", "defeated" }), Folders[i]);
                Assert.That(sprites.Distinct().Count(), Is.EqualTo(4));
                Assert.That(sprites.Select(s => s.rect.size).Distinct().Count(), Is.EqualTo(1), Folders[i] + " は同じ大きさのキャンバス");
                Assert.That(sprites.All(s => s.texture.filterMode == FilterMode.Point), Is.True, Folders[i]);
                var rt = Battle.EnemyImage.rectTransform;
                Assert.That(Battle.EnemyImage.sprite, Is.SameAs(enemies[i].idle), Folders[i]);
                float scale = rt.sizeDelta.x / enemies[i].idle.rect.width;
                Assert.That(scale, Is.EqualTo(Mathf.Round(scale)).And.GreaterThanOrEqualTo(2f), Folders[i] + " は整数倍");
                Assert.That(rt.sizeDelta.y, Is.EqualTo(enemies[i].idle.rect.height * scale));
                var corner = rt.anchoredPosition - rt.sizeDelta / 2;
                Assert.That(corner, Is.EqualTo(new Vector2(Mathf.Round(corner.x), Mathf.Round(corner.y))), "角が整数の位置");
                yield return Tap(3, 3);
            }
            Assert.That(_root.LastResultWasClear, Is.True);
        }

        /// <summary>6 体の待機の画面と、4 ポーズを並べた 1 枚（横：登場順、縦：待機・攻撃・被弾・撃破）。</summary>
        [UnityTest]
        public IEnumerator Capture_enemies()
        {
            const int w = 480, h = 600;
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            yield return null;
            yield return null;
            var dir = Path.Combine(ScreenshotDir(), "enemies");
            Directory.CreateDirectory(dir);
            var sheet = new Texture2D(w * 6, h * 4, TextureFormat.RGB24, false);
            yield return StartBattle(Difficulty.Normal);
            for (int i = 0; i < 6; i++)
            {
                if (i > 0)
                {
                    var st = Battle.Session.State;
                    st.PlayerAttack(st.EnemyHp - 1); // 残り 1 にして次の線で倒す（次の敵は元の HP で出る）
                    yield return Tap(3, 3);
                }
                var e = _root.Skin.enemies[i];
                var poses = new[] { e.idle, e.attack, e.damaged, e.defeated };
                for (int p = 0; p < 4; p++)
                {
                    if (poses[p] != null) Battle.ShowEnemySprite(poses[p]);
                    var path = Path.Combine(dir, $"{i + 1}_{Folders[i]}.png");
                    if (p > 0) path = Path.Combine(Application.temporaryCachePath, "pose.png");
                    yield return SaveCapture(cam, rt, path);
                    var shot = new Texture2D(2, 2);
                    shot.LoadImage(File.ReadAllBytes(path));
                    sheet.SetPixels(i * w, (3 - p) * h, w, h, shot.GetPixels(0, 480, w, h));
                    Object.Destroy(shot);
                }
                if (e.idle != null) Battle.ShowEnemySprite(e.idle);
            }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(dir, "contact_sheet.png"), sheet.EncodeToPNG());
            Object.Destroy(sheet);
            cam.targetTexture = null;
            Object.Destroy(rt);
        }
    }
}
