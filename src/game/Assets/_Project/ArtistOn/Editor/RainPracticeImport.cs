using UnityEditor;
using UnityEngine;

namespace MusicTycoon.ArtistOn.Editor
{
    internal sealed class RainPracticeImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/ArtistOn/World/Resources/AgencyWorld/RainPractice/")) return;
            var settings = (TextureImporter)assetImporter;
            settings.npotScale = TextureImporterNPOTScale.None;
            settings.textureType = TextureImporterType.Default;
            settings.mipmapEnabled = true;
            settings.filterMode = FilterMode.Trilinear;
            settings.wrapMode = TextureWrapMode.Clamp;
            settings.maxTextureSize = 2048;
            settings.isReadable = false;
            settings.alphaIsTransparency = assetPath.EndsWith("/Steps.png");
            settings.alphaSource = settings.alphaIsTransparency ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            settings.textureCompression = TextureImporterCompression.CompressedHQ;
            var android = settings.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 2048;
            android.format = TextureImporterFormat.ASTC_4x4;
            settings.SetPlatformTextureSettings(android);
        }
    }
}
