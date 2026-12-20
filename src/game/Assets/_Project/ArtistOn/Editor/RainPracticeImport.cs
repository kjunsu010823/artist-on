using UnityEditor;
using UnityEngine;

namespace MusicTycoon.ArtistOn.Editor
{
    internal sealed class RainPracticeImport : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            const string folder="/ArtistOn/World/Resources/AgencyWorld/RainPractice/";
            int start=assetPath.IndexOf(folder,System.StringComparison.Ordinal);
            if (start<0) return;
            var settings = (TextureImporter)assetImporter;
            // 新设施子目录使用归一化坐标。保留旧排练室的逐像素走路图集。
            // 在目标 Android 配置上，带 mip 的非二次幂尺寸会回退为 RGBA32。
            bool facility=assetPath.IndexOf('/',start+folder.Length)>=0;
            settings.npotScale=facility?TextureImporterNPOTScale.ToNearest:TextureImporterNPOTScale.None;
            settings.textureType = TextureImporterType.Default;
            settings.mipmapEnabled = true;
            settings.filterMode = FilterMode.Trilinear;
            settings.wrapMode = TextureWrapMode.Clamp;
            settings.maxTextureSize = 2048;
            settings.isReadable = false;
            bool singer=assetPath.EndsWith("/Haram.png") || assetPath.EndsWith("/Microphones.png") ||
                        assetPath.EndsWith("/Workshop/Monitor.png");
            // 控制室乐手按归一化坐标采样。保留透明边缘，并按画面尺寸过滤缩小的线稿。
            bool studio=assetPath.EndsWith("/Recording/Players.png") || assetPath.EndsWith("/Recording/NavyViolin.png");
            if (singer) settings.npotScale=TextureImporterNPOTScale.None;
            settings.alphaIsTransparency = singer || studio || assetPath.EndsWith("/Steps.png");
            if (singer || assetPath.EndsWith("/VocalRoom.png") || assetPath.EndsWith("/VocalDecor.png"))
            {
                settings.mipmapEnabled = false;
                settings.filterMode = FilterMode.Bilinear;
            }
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
