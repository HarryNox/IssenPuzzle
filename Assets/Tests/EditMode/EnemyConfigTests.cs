using System.Linq;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LineBattle.Tests
{
    /// <summary>GameConfig.asset / Skin.asset の敵 6 体の編成（順番・名前・強さ・画像の割り当て）。</summary>
    public class EnemyConfigTests
    {
        private static readonly string[] Names = { "ちょうちん", "しずく", "ひとだま", "かべくん", "おに", "うらおに" };
        private static readonly string[] Folders = { "chochin", "shizuku", "hitodama", "kabekun", "oni", "uraoni" };

        private static GameConfig Config => AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Settings/GameConfig.asset");

        [Test]
        public void Six_enemies_in_order_get_stronger_and_the_boss_is_the_strongest()
        {
            var enemies = Config.enemies;
            Assert.That(enemies.Select(e => e.displayName), Is.EqualTo(Names));
            for (int i = 1; i < enemies.Length; i++)
            {
                Assert.That(enemies[i].maxHp, Is.GreaterThan(enemies[i - 1].maxHp), Names[i] + " の HP");
                Assert.That((float)enemies[i].attack / enemies[i].attackInterval,
                    Is.GreaterThan((float)enemies[i - 1].attack / enemies[i - 1].attackInterval), Names[i] + " の 1 ターンあたりの攻撃");
            }
            Assert.That(Config.ToBattleParams(Difficulty.Normal).Enemies.Select(e => e.Name), Is.EqualTo(Names));
        }

        [Test]
        public void New_game_config_has_the_same_enemies_as_the_asset()
        {
            var fresh = ScriptableObject.CreateInstance<GameConfig>();
            Assert.That(fresh.enemies.Select(e => (e.displayName, e.maxHp, e.attack, e.attackInterval)),
                Is.EqualTo(Config.enemies.Select(e => (e.displayName, e.maxHp, e.attack, e.attackInterval))));
            Object.DestroyImmediate(fresh);
        }

        [Test]
        public void Tutorial_text_mentions_the_current_number_of_enemies()
        {
            var tutorial = AssetDatabase.LoadAssetAtPath<TutorialConfig>("Assets/Settings/Tutorial.asset");
            Assert.That(tutorial.battleSteps.Last().message, Does.Contain($"敵{Config.enemies.Length}体"));
        }

        [Test]
        public void Skin_enemies_point_to_their_own_images()
        {
            var skin = AssetDatabase.LoadAssetAtPath<SkinConfig>("Assets/Settings/Skin.asset");
            Assert.That(skin.enemies.Length, Is.EqualTo(6));
            for (int i = 0; i < 6; i++)
            {
                var e = skin.enemies[i];
                string dir = $"Assets/Art/Enemies/{Folders[i]}/";
                Assert.That(AssetDatabase.GetAssetPath(e.idle), Is.EqualTo(dir + "idle.png"));
                Assert.That(AssetDatabase.GetAssetPath(e.attack), Is.EqualTo(dir + "attack.png"));
                Assert.That(AssetDatabase.GetAssetPath(e.damaged), Is.EqualTo(dir + "damaged.png"));
                Assert.That(AssetDatabase.GetAssetPath(e.defeated), Is.EqualTo(dir + "defeated.png"));
                foreach (var s in new[] { e.idle, e.attack, e.damaged, e.defeated })
                    Assert.That(LineBattle.EditorTools.PixelArtImporter.IsPixelArt(
                        (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(s))), Is.True, AssetDatabase.GetAssetPath(s));
            }
        }
    }
}
