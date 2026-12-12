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

        private static void BuildApk(bool development)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Switch the active build target to Android first.");

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled)
                .Select(scene => scene.path).ToArray();
            if (scenes.Length == 0)
                throw new InvalidOperationException("Enable at least one scene in the build settings.");

            var buildDirectory = Path.Combine(Application.dataPath, "..", "Builds");
            Directory.CreateDirectory(buildDirectory);
            var filename = development ? "MusicTycoon-development.apk" : "MusicTycoon.apk";
            var output = Path.GetFullPath(Path.Combine(buildDirectory, filename));
            var previousHttpOption = PlayerSettings.insecureHttpOption;
            var previousAppBundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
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
                PlayerSettings.insecureHttpOption = previousHttpOption;
                EditorUserBuildSettings.buildAppBundle = previousAppBundle;
            }
        }
    }
}
