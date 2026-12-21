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

        /// <summary>
        /// Development APK for the automatic Android smoke test (qa-test-plan TW-10/11): its own package so it never
        /// replaces the phone build, and the QA autopilot (Core/Qa) inside. ARM64 only, like the phone build: Unity 6.6
        /// removed x86_64, so the emulator runs it through the ARM translation of its x86_64 system image.
        /// The address stays the development default http://127.0.0.1:8080/, which run.ps1 maps with adb reverse.
        ///   Unity -batchmode -quit -projectPath src/game -buildTarget Android
        ///         -executeMethod MusicTycoon.Editor.AndroidBuild.BuildQaEmulator
        /// </summary>
        [MenuItem("Music Tycoon/Build QA Emulator Android APK")]
        public static void BuildQaEmulator() =>
            BuildApk(development: true, guest: (".emuqa", " Emulator QA", "MusicTycoon-emulator-qa.apk"));

        private static void BuildApk(bool development, (string idSuffix, string nameSuffix, string filename)? guest = null)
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
            using var address = BuildServerAddress.FromCommandLine();
            try
            {
                if (guest.HasValue)
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, previousId + guest.Value.idSuffix);
                    PlayerSettings.productName = previousName + guest.Value.nameSuffix;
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
                if (guest.HasValue)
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
