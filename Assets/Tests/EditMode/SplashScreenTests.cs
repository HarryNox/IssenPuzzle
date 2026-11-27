using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LineBattle.Tests
{
    /// <summary>起動時のスプラッシュ：Unity のロゴと一緒にソフトメディア研究会のロゴが出て、黒い文字が背景に埋もれない。</summary>
    public class SplashScreenTests
    {
        private const string LogoPath = "Assets/Splash/SofumeLogo_BlackTextAlpha_1920x1080.png";

        private static float Luminance(Color c)
        {
            float L(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * L(c.r) + 0.7152f * L(c.g) + 0.0722f * L(c.b);
        }

        [Test]
        public void Splash_shows_unity_logo_and_circle_logo()
        {
            Assert.That(PlayerSettings.SplashScreen.show, Is.True);
            Assert.That(PlayerSettings.SplashScreen.showUnityLogo, Is.True, "Unity のロゴも出す");
            Assert.That(PlayerSettings.SplashScreen.drawMode, Is.EqualTo(PlayerSettings.SplashScreen.DrawMode.UnityLogoBelow), "Unity のロゴと一緒に");
            var logo = AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath);
            Assert.That(logo, Is.Not.Null, LogoPath + " がスプライトとして読める");
            var logos = PlayerSettings.SplashScreen.logos;
            Assert.That(logos.Any(l => l.logo == logo && l.duration >= 2f), Is.True, "サークルのロゴを 2 秒");
        }

        [Test]
        public void Circle_logo_black_text_is_readable_on_the_background()
        {
            Assert.That(PlayerSettings.SplashScreen.unityLogoStyle, Is.EqualTo(PlayerSettings.SplashScreen.UnityLogoStyle.DarkOnLight),
                "明るい背景に合わせて Unity のロゴは黒");
            var bg = PlayerSettings.SplashScreen.backgroundColor;
            float contrast = (Luminance(bg) + 0.05f) / (Luminance(Color.black) + 0.05f);
            Debug.Log($"[Splash] 背景 {ColorUtility.ToHtmlStringRGB(bg)} と黒い文字のコントラスト比 {contrast:0.0}");
            Assert.That(contrast, Is.GreaterThanOrEqualTo(7f), "黒い文字が読める（コントラスト比 7 以上）");
            Assert.That(PlayerSettings.SplashScreen.background, Is.Null, "背景の画像は使わない（色だけ）");

            var importer = (TextureImporter)AssetImporter.GetAtPath(LogoPath);
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
            Assert.That(importer.alphaIsTransparency, Is.True);
            Assert.That(importer.mipmapEnabled, Is.False);
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Bilinear), "ドット絵ではないのでなめらかに縮める");
        }
    }
}
