using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LineBattle.EditorTools
{
    /// <summary>
    /// Assets/Art/ の下に置いた PNG に、ドット絵向けの読み込み設定を自動でかける。
    /// Sprite (2D and UI)・Single・Point (no filter)・圧縮なし・mipmap なし・アルファ透過あり。
    ///
    /// 自動でかかるのは「初めて読み込む時」（.meta がまだ無い＝新しく置いた画像）だけ。
    /// その後に Inspector で変えた設定はそのまま残る。
    /// 既に読み込み済みの画像に（かけ直したい時も）は、メニュー
    /// 「LineBattle → Art の画像にドット絵の設定をかける」を使う。
    /// </summary>
    public class PixelArtImporter : AssetPostprocessor
    {
        public const string ArtFolder = "Assets/Art/";
        public const string MenuPath = "LineBattle/Art の画像にドット絵の設定をかける";

        public static bool IsTarget(string assetPath) =>
            assetPath.Replace('\\', '/').StartsWith(ArtFolder) &&
            assetPath.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase);

        private void OnPreprocessTexture()
        {
            if (!IsTarget(assetPath)) return;
            var importer = (TextureImporter)assetImporter;
            if (!importer.importSettingsMissing) return; // 読み込み済みの画像は Inspector の設定を尊重する
            Apply(importer);
        }

        /// <summary>ドット絵向けの設定を importer に書き込む（保存・再読み込みはしない）。</summary>
        public static void Apply(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }

        /// <summary>設定がドット絵向けになっているか（テスト・メニュー用）。</summary>
        public static bool IsPixelArt(TextureImporter importer) =>
            importer.textureType == TextureImporterType.Sprite &&
            importer.spriteImportMode == SpriteImportMode.Single &&
            importer.filterMode == FilterMode.Point &&
            importer.textureCompression == TextureImporterCompression.Uncompressed &&
            !importer.mipmapEnabled &&
            importer.alphaIsTransparency;

        /// <summary>Assets/Art/ の下の PNG のうち、設定がドット絵向けでない物に設定をかけて読み込み直す。変えた数を返す。</summary>
        [MenuItem(MenuPath)]
        public static int ApplyToAllArt()
        {
            var changed = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtFolder.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!IsTarget(path)) continue;
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer) || IsPixelArt(importer)) continue;
                Apply(importer);
                importer.SaveAndReimport();
                changed.Add(path);
            }
            Debug.Log(changed.Count == 0
                ? "[PixelArtImporter] Art の画像はすべてドット絵の設定になっています。"
                : $"[PixelArtImporter] {changed.Count} 枚にドット絵の設定をかけました:\n" + string.Join("\n", changed));
            return changed.Count;
        }
    }
}
