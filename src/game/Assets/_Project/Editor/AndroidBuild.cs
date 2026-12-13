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

        // Keep a separate Android data directory for first-run tests without erasing the main guest.
        [MenuItem("Music Tycoon/Build Guest QA Android APK")]
        public static void BuildGuestQA() => BuildApk(development: true, guestQA: true);

        private static void BuildApk(bool development, bool guestQA = false)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Switch the active build target to Android first.");

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled)
                .Select(scene => scene.path).ToArray();
            if (scenes.Length == 0)
                throw new InvalidOperationException("Enable at least one scene in the build settings.");

            var buildDirectory = Path.Combine(Application.dataPath, "..", "Builds");
            Directory.CreateDirectory(buildDirectory);
            var filename = guestQA ? "MusicTycoon-guest-qa.apk"
                : development ? "MusicTycoon-development.apk" : "MusicTycoon.apk";
            var output = Path.GetFullPath(Path.Combine(buildDirectory, filename));
            var previousId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            var previousName = PlayerSettings.productName;
            var previousHttpOption = PlayerSettings.insecureHttpOption;
            var previousAppBundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
                if (guestQA)
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, previousId + ".recruitqa");
                    PlayerSettings.productName = previousName + " QA";
                }
                PlayerSettings.insecureHttpOption = development ? InsecureHttpOption.DevelopmentOnly : InsecureHttpOption.NotAllowed;
                EditorUserBuildSettings.buildAppBundle = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.Android,
                    options = development ? BuildOptions.Development : BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"Android APK build failed. See the build log ({report.summary.totalErrors} errors).");
                Debug.Log($"Android APK: {output}");
            }
            finally
            {
                if (guestQA)
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, previousId);
                    PlayerSettings.productName = previousName;
                }
                PlayerSettings.insecureHttpOption = previousHttpOption;
                EditorUserBuildSettings.buildAppBundle = previousAppBundle;
            }
        }
    }
}
