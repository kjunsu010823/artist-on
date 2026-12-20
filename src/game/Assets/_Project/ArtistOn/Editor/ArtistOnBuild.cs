#if UNITY_ANDROID
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MusicTycoon.ArtistOn.Editor
{
    // Isolate the serverless game from the existing online client, even in a shared checkout.
    public sealed class ArtistOnBuild : IProcessSceneWithReport, UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        static bool building;
        static string overlay;
        public int callbackOrder=>990;
        public void OnProcessScene(Scene scene,BuildReport report)
        {
            if(!building||report==null)return;
            foreach(var go in scene.GetRootGameObjects())
                if(go.name=="Hub UI")UnityEngine.Object.DestroyImmediate(go);
        }
        // 기본 빌드는 AI 매니저(ARTIST_ON_AI)를 넣고 인터넷 권한을 남긴다. 게임 진행은 여전히 기기 안에서만 계산한다.
        // -artistOffline 빌드만 예전처럼 네트워크 권한을 지운다.
        const string Manifest=@"<manifest xmlns:android=""http://schemas.android.com/apk/res/android"" xmlns:tools=""http://schemas.android.com/tools"">
    <!-- ARTIST ON standalone -->
    <application android:allowBackup=""false"" tools:replace=""android:allowBackup"" />
</manifest>";
        const string OfflineManifest=@"<manifest xmlns:android=""http://schemas.android.com/apk/res/android"" xmlns:tools=""http://schemas.android.com/tools"">
    <!-- ARTIST ON standalone -->
    <uses-permission android:name=""android.permission.INTERNET"" tools:node=""remove"" />
    <uses-permission android:name=""android.permission.ACCESS_NETWORK_STATE"" tools:node=""remove"" />
    <application android:allowBackup=""false"" tools:replace=""android:allowBackup"" />
</manifest>";
        static string manifest=Manifest;
        static bool Ours(string file)=>File.Exists(file)&&(File.ReadAllText(file)==Manifest||File.ReadAllText(file)==OfflineManifest);
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var folder=Path.GetFullPath(Path.Combine(path,"..","launcher","src"));
            var target=Path.Combine(folder,"release","AndroidManifest.xml");
            bool own=Ours(target);
            if(!building){ if(own) File.Delete(target); return; }
            if(!File.Exists(Path.Combine(folder,"main","AndroidManifest.xml"))||File.Exists(target)&&!own)
                throw new BuildFailedException("Unexpected Android launcher configuration");
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.WriteAllText(target,manifest);
            overlay=target;
        }
        [MenuItem("Music Tycoon/Build ARTIST ON local")]
        public static void Run()
        {
            bool qa=Environment.GetCommandLineArgs().Contains("-artistQA");
            bool dev=!qa && Environment.GetCommandLineArgs().Contains("-artistDev");
            bool review=!dev && !qa && Environment.GetCommandLineArgs().Contains("-artistReview");
            bool studio=Environment.GetCommandLineArgs().Contains("-artistStudio");
            bool encore=Environment.GetCommandLineArgs().Contains("-artistEncore");
            bool stage=Environment.GetCommandLineArgs().Contains("-artistStage");
            bool offline=Environment.GetCommandLineArgs().Contains("-artistOffline");
            if(studio && (encore || stage || qa || dev || review))throw new BuildFailedException("Use -artistStudio alone");
            if(encore && (stage || qa || dev || review))throw new BuildFailedException("Use -artistEncore alone");
            if(stage && (qa || dev || review)) throw new BuildFailedException("Use -artistStage alone");
            string previous=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            string product=PlayerSettings.productName;
            bool bundle=EditorUserBuildSettings.buildAppBundle;
            string path=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Builds",studio?"ArtistOn-Studio.apk":encore?"ArtistOn-Encore.apk":stage?"ArtistOn-Moments.apk":review?"ArtistOn-Review.apk":qa?"ArtistOn-QA.apk":dev?"ArtistOn-Dev.apk":"ArtistOn.apk"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            manifest=offline?OfflineManifest:Manifest;
            // -apiServer https://host/ 를 주면 AI 매니저가 그 서버로 묻는다 (본 게임 빌드와 같은 방식).
            using var address=offline?null:global::MusicTycoon.Editor.BuildServerAddress.FromCommandLine();
            try
            {
                building=true;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.musictycoon.game.artiston"+(studio?"studio":encore?"encore":stage?"moments":review?"review":qa?"qa":""));
                PlayerSettings.productName=studio?"ARTIST ON Studio":encore?"ARTIST ON Encore":stage?"ARTIST ON Moments":review?"ARTIST ON Preview":qa?"ARTIST ON QA":"ARTIST ON";
                EditorUserBuildSettings.buildAppBundle=false;
                var options=new BuildPlayerOptions{
                    scenes=new[]{"Assets/_Project/Scenes/Hub.unity"}, locationPathName=path, target=BuildTarget.Android,
                    extraScriptingDefines=Defines(((stage || studio)?new[]{"ARTIST_ON_LOCAL","ARTIST_ON_STAGE"}:
                        qa?new[]{"ARTIST_ON_LOCAL","ARTIST_ON_QA"}:
                        dev?new[]{"ARTIST_ON_LOCAL","ARTIST_ON_DEV"}:new[]{"ARTIST_ON_LOCAL"}),offline),
                    options=BuildOptions.None
                };
                var result=BuildPipeline.BuildPlayer(options);
                if(result.summary.result!=BuildResult.Succeeded)throw new BuildFailedException(result.summary.result.ToString());
                Debug.Log("Android APK: "+path);
            }
            finally
            {
                building=false;
                if(overlay!=null&&Ours(overlay))File.Delete(overlay);
                manifest=Manifest;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,previous);
                PlayerSettings.productName=product;
                EditorUserBuildSettings.buildAppBundle=bundle;
            }
        }
        static string[] Defines(string[] defines,bool offline)=>offline?defines:defines.Append("ARTIST_ON_AI").ToArray();
    }
}
#endif
