using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MusicTycoon.Editor
{
    /// <summary>
    /// Launch splash: the ARTIST ON poster, without the Unity logo, in landscape and portrait.
    /// The images come from tools/splash/make_splash.py. Unity scales the background to cover the screen, and each
    /// image keeps the title and the window inside every phone and tablet aspect ratio.
    ///   Unity -batchmode -quit -projectPath src/game -executeMethod MusicTycoon.Editor.SplashScreenSetup.Apply
    /// </summary>
    public static class SplashScreenSetup
    {
        internal const string Landscape = "Assets/_Project/Art/Splash/SplashLandscape.png";
        internal const string Portrait = "Assets/_Project/Art/Splash/SplashPortrait.png";
        private const float Seconds = 2.5f;
        // The poster's darkest brick: the frame edge never shows a different colour during the fade.
        private static readonly Color32 Back = new(18, 9, 13, 255);

        [MenuItem("Music Tycoon/Apply Launch Splash")]
        public static void Apply()
        {
            var landscape = Import(Landscape);
            var portrait = Import(Portrait);
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Static;
            PlayerSettings.SplashScreen.overlayOpacity = 0;
            PlayerSettings.SplashScreen.blurBackgroundImage = false;
            PlayerSettings.SplashScreen.backgroundColor = Back;
            PlayerSettings.SplashScreen.background = landscape;
            PlayerSettings.SplashScreen.backgroundPortrait = portrait;
            // A logo entry without a sprite keeps only the background on screen for its duration.
            PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(Seconds, null) };
            AssetDatabase.SaveAssets();
            Check();
        }

        /// <summary>Fails when a setting drifted, e.g. after a Player Settings edit by hand.</summary>
        public static void Check()
        {
            var problems = new List<string>();
            void Expect(bool ok, string what) { if (!ok) problems.Add(what); }
            var landscape = PlayerSettings.SplashScreen.background;
            var portrait = PlayerSettings.SplashScreen.backgroundPortrait;
            Expect(PlayerSettings.SplashScreen.show, "splash off");
            Expect(!PlayerSettings.SplashScreen.showUnityLogo, "Unity logo on");
            Expect(PlayerSettings.SplashScreen.overlayOpacity <= 0.001f, $"overlay {PlayerSettings.SplashScreen.overlayOpacity}");
            Expect(!PlayerSettings.SplashScreen.blurBackgroundImage, "background blurred");
            Expect(PlayerSettings.SplashScreen.animationMode == PlayerSettings.SplashScreen.AnimationMode.Static,
                $"animation {PlayerSettings.SplashScreen.animationMode}");
            Expect(landscape != null && AssetDatabase.GetAssetPath(landscape) == Landscape, "landscape image");
            Expect(portrait != null && AssetDatabase.GetAssetPath(portrait) == Portrait, "portrait image");
            Expect(landscape != null && landscape.rect.width > landscape.rect.height, "landscape image is not wide");
            Expect(portrait != null && portrait.rect.height > portrait.rect.width, "portrait image is not tall");
            var logos = PlayerSettings.SplashScreen.logos ?? Array.Empty<PlayerSettings.SplashScreenLogo>();
            Expect(logos.Length == 1 && logos[0].logo == null && logos[0].duration >= 2, $"logos {logos.Length}");
            if (problems.Count > 0) throw new InvalidOperationException("SPLASH FAIL " + string.Join(", ", problems));
            Debug.Log($"SPLASH PASS landscape={landscape.rect.width}x{landscape.rect.height} " +
                      $"portrait={portrait.rect.width}x{portrait.rect.height} seconds={logos[0].duration}");
        }

        private static Sprite Import(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                throw new InvalidOperationException("Missing splash image " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 4096; // the portrait image is 2400 tall; never downscale it
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path)
                ?? throw new InvalidOperationException("No sprite in " + path);
        }
    }
}
