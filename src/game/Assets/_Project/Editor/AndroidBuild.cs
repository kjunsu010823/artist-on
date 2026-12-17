using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MusicTycoon.Editor
{
    public static class AndroidBuild
    {
        [MenuItem("Music Tycoon/Build Android APK")]
        public static void Build() => BuildApk(development: false);

        [MenuItem("Music Tycoon/Build Development Android APK")]
        public static void BuildDevelopment() => BuildApk(development: true);

        // QA and the player's offline game each own a separate save directory.
        [MenuItem("Music Tycoon/Build Offline Android APK")]
        public static void BuildOffline()
        {
            bool qa = Environment.GetCommandLineArgs().Contains("-offlineQA");
            BuildApk(development: false, guest: qa
                ? (".offlineqa", " Offline QA", "MusicTycoon-offline-qa.apk")
                : (".offline", " Offline", "MusicTycoon-offline.apk"), offline: true);
        }

        internal static bool BuildingOffline { get; private set; }

        // Keep a separate Android data directory for first-run tests without erasing the main guest.
        [MenuItem("Music Tycoon/Build Guest QA Android APK")]
        public static void BuildGuestQA()
        {
            // Completion and skip are permanent, so each path needs its own guest across restarts.
            var args = Environment.GetCommandLineArgs();
            var index = Application.isBatchMode ? Array.IndexOf(args, "-guestVariant") : -1;
            var variant = index < 0 ? "recruit" : args.ElementAtOrDefault(index + 1);
            BuildApk(development: true, guest: variant switch
            {
                "recruit" => (".recruitqa", " QA", "MusicTycoon-guest-qa.apk"),
                "title" => (".titleqa", " Title QA", "MusicTycoon-title-qa.apk"),
                "tutorial" => (".tutorialqa", " Tutorial QA", "MusicTycoon-tutorial-qa.apk"),
                "training" => (".trainingqa", " Training QA", "MusicTycoon-training-qa.apk"),
                "gig" => (".gigqa", " Gig QA", "MusicTycoon-gig-qa.apk"),
                "auction" => (".auctionqa", " Auction QA", "MusicTycoon-auction-qa.apk"),
                "mail" => (".mailqa", " Mail QA", "MusicTycoon-mail-qa.apk"),
                "notification" => (".notificationqa", " Notification QA", "MusicTycoon-notification-qa.apk"),
                "skip" => (".tutorialskipqa", " Tutorial Skip QA", "MusicTycoon-tutorial-skip-qa.apk"),
                _ => throw new BuildFailedException("Expected -guestVariant recruit, title, training, gig, auction, mail, notification, tutorial or skip.")
            });
        }

        private static void BuildApk(bool development, (string idSuffix, string nameSuffix, string filename)? guest = null,
            bool offline = false)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Switch the active build target to Android first.");

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled)
                .Select(scene => scene.path).ToArray();
            if (scenes.Length == 0)
                throw new InvalidOperationException("Enable at least one scene in the build settings.");

            var buildDirectory = Path.Combine(Application.dataPath, "..", "Builds");
            Directory.CreateDirectory(buildDirectory);
            var filename = guest?.filename ?? (development ? "MusicTycoon-development.apk" : "MusicTycoon.apk");
            var output = Path.GetFullPath(Path.Combine(buildDirectory, filename));
            var previousId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            var previousName = PlayerSettings.productName;
            var previousHttpOption = PlayerSettings.insecureHttpOption;
            var previousAppBundle = EditorUserBuildSettings.buildAppBundle;
            using var address = offline ? null : BuildServerAddress.FromCommandLine();
            try
            {
                BuildingOffline = offline;
                if (guest.HasValue)
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, previousId + guest.Value.idSuffix);
                    PlayerSettings.productName = previousName + guest.Value.nameSuffix;
                }
                PlayerSettings.insecureHttpOption = development ? InsecureHttpOption.DevelopmentOnly : InsecureHttpOption.NotAllowed;
                EditorUserBuildSettings.buildAppBundle = false;
                var player = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.Android,
                    options = development ? BuildOptions.Development : BuildOptions.None
                };
                if (offline) player.extraScriptingDefines = new[] { "MUSIC_OFFLINE" };
                var report = BuildPipeline.BuildPlayer(player);
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"Android APK build failed. See the build log ({report.summary.totalErrors} errors).");
                Debug.Log($"Android APK: {output}");
            }
            finally
            {
                BuildingOffline = false;
                if (guest.HasValue)
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, previousId);
                    PlayerSettings.productName = previousName;
                }
                PlayerSettings.insecureHttpOption = previousHttpOption;
                EditorUserBuildSettings.buildAppBundle = previousAppBundle;
#if UNITY_ANDROID
                if (offline) OfflineAndroidManifest.Cleanup();
#endif
            }
        }
    }

#if UNITY_ANDROID
    // The release overlay outranks unityLibrary and plug-in manifests. Leave Unity's generated main manifest intact.
    public sealed class OfflineAndroidManifest : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        private const string Overlay = @"<manifest xmlns:android=""http://schemas.android.com/apk/res/android""
          xmlns:tools=""http://schemas.android.com/tools"">
    <!-- Music Tycoon offline APK -->
    <uses-permission android:name=""android.permission.INTERNET"" tools:node=""remove"" />
    <uses-permission android:name=""android.permission.ACCESS_NETWORK_STATE"" tools:node=""remove"" />
    <application android:allowBackup=""false"" tools:replace=""android:allowBackup"" />
</manifest>";
        private static string generated;
        public int callbackOrder => 1000;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var launcher = Path.GetFullPath(Path.Combine(path, "..", "launcher", "src"));
            var file = Path.Combine(launcher, "release", "AndroidManifest.xml");
            // An interrupted build might have left our overlay in Unity's incremental Gradle project.
            if (File.Exists(file) && File.ReadAllText(file) == Overlay) File.Delete(file);
            if (!AndroidBuild.BuildingOffline) return;
            if (!File.Exists(Path.Combine(launcher, "main", "AndroidManifest.xml")) || File.Exists(file))
                throw new BuildFailedException($"Cannot safely install the offline manifest at {file}.");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            generated = file;
            File.WriteAllText(file, Overlay);
        }

        internal static void Cleanup()
        {
            if (generated != null && File.Exists(generated) && File.ReadAllText(generated) == Overlay)
                File.Delete(generated);
            generated = null;
        }
    }
#endif
}
