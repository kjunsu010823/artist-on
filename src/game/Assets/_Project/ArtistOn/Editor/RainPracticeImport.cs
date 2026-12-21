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
            // 새 시설 하위 디렉터리는 정규화 좌표를 사용한다. 기존 연습실은 픽셀 단위 걷기 아틀라스를 유지한다.
            // 대상 Android 환경에서 밉맵이 있는 비거듭제곱 크기의 텍스처는 RGBA32로 대체된다.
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
            // 콘솔실 연주자는 정규화 좌표로 샘플링한다. 투명 가장자리를 보존하고 화면 크기에 맞춰 축소 선화를 필터링한다.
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
