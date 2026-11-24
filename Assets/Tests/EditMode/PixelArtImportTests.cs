using System.IO;
using LineBattle.EditorTools;
using LineBattle.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LineBattle.Tests
{
    /// <summary>Assets/Art/ の画像のドット絵向けの読み込み設定（PixelArtImporter）と、Skin.asset のブロックの割り当て。</summary>
    public class PixelArtImportTests
    {
        private static readonly string[] BlockFiles =
        {
            "Red_Block.png", "Blue_Block.png", "Yellow_Block.png", "Green_Block.png", "Paple_Block.png", "Water_Block.png",
        };

        private const string TempDir = "Assets/Art/__PixelArtImportTest";

        [TearDown]
        public void TearDown()
        {
            if (AssetDatabase.IsValidFolder(TempDir)) AssetDatabase.DeleteAsset(TempDir);
            if (Directory.Exists(TempDir)) Directory.Delete(TempDir, true);
            if (File.Exists(TempDir + ".meta")) File.Delete(TempDir + ".meta");
        }

        private static void AssertPixelArt(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.That(importer, Is.Not.Null, path);
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single), path);
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), path);
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
            Assert.That(importer.mipmapEnabled, Is.False, path);
            Assert.That(importer.alphaIsTransparency, Is.True, path);
            Assert.That(PixelArtImporter.IsPixelArt(importer), Is.True, path);
            Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(path), Is.Not.Null, path + " が Sprite として読める");
        }

        [Test]
        public void Block_images_use_pixel_art_import_settings()
        {
            foreach (var f in BlockFiles) AssertPixelArt("Assets/Art/Blocks/" + f);
        }

        [Test]
        public void Skin_blocks_are_assigned_red_blue_yellow_green_purple_cyan()
        {
            var skin = AssetDatabase.LoadAssetAtPath<SkinConfig>("Assets/Settings/Skin.asset");
            Assert.That(skin, Is.Not.Null);
            Assert.That(skin.blocks.Length, Is.EqualTo(6));
            for (int i = 0; i < 6; i++)
                Assert.That(AssetDatabase.GetAssetPath(skin.blocks[i]), Is.EqualTo("Assets/Art/Blocks/" + BlockFiles[i]), $"blocks[{i}]");
        }

        private static string WriteTempPng(string name)
        {
            if (!AssetDatabase.IsValidFolder(TempDir)) AssetDatabase.CreateFolder("Assets/Art", "__PixelArtImportTest");
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            var px = new Color32[64];
            for (int i = 0; i < px.Length; i++) px[i] = i % 3 == 0 ? new Color32(0, 0, 0, 0) : new Color32(255, 0, 0, 255);
            tex.SetPixels32(px);
            var path = TempDir + "/" + name;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return path;
        }

        [Test]
        public void New_png_under_Art_gets_pixel_art_settings_automatically()
        {
            var path = WriteTempPng("new_image.png");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            AssertPixelArt(path);
        }

        [Test]
        public void Already_imported_png_keeps_its_settings_until_menu_applies_them()
        {
            var path = WriteTempPng("old_image.png");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.SaveAndReimport();
            importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Bilinear), "読み込み済みの画像は Inspector の設定のまま");

            Assert.That(PixelArtImporter.ApplyToAllArt(), Is.GreaterThanOrEqualTo(1));
            AssertPixelArt(path);
            Assert.That(PixelArtImporter.ApplyToAllArt(), Is.EqualTo(0), "2 回目は変える物が無い");
        }

        [Test]
        public void Png_outside_Art_is_not_touched()
        {
            Assert.That(PixelArtImporter.IsTarget("Assets/Art/Blocks/Red_Block.png"), Is.True);
            Assert.That(PixelArtImporter.IsTarget("Assets/Art/a/b/c.PNG"), Is.True);
            Assert.That(PixelArtImporter.IsTarget("Assets/Other/x.png"), Is.False);
            Assert.That(PixelArtImporter.IsTarget("Assets/Art/x.psd"), Is.False);
        }
    }
}
