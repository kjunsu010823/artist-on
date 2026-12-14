using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MusicTycoon.Editor
{
    /// <summary>
    /// Exports the Xcode project to Builds/ios. This part works on Windows; turning it into an app needs macOS with
    /// Xcode (tools/ios-build).
    ///   Unity -batchmode -quit -projectPath src/game -buildTarget iOS
    ///         -executeMethod MusicTycoon.Editor.IosBuild.ExportDevelopment -apiServer https://test-server/
    /// </summary>
    public static class IosBuild
    {
        [MenuItem("Music Tycoon/Export Development Xcode Project")]
        public static void ExportDevelopment()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
                throw new InvalidOperationException("Switch the active build target to iOS first.");
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled)
                .Select(scene => scene.path).ToArray();
            if (scenes.Length == 0)
                throw new InvalidOperationException("Enable at least one scene in the build settings.");

            var output = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "ios"));
            var previousHttpOption = PlayerSettings.insecureHttpOption;
            using var address = BuildServerAddress.FromCommandLine();
            if (address.Address == null)
                Debug.LogWarning("No -apiServer address: enter the HTTPS test server on the login screen of the iPhone.");
            try
            {
                // An iPhone has no `adb reverse`, so only the HTTPS server is reachable.
                PlayerSettings.insecureHttpOption = InsecureHttpOption.NotAllowed;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.iOS,
                    options = BuildOptions.Development
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"Xcode export failed. See the build log ({report.summary.totalErrors} errors).");
                Debug.Log($"Xcode project: {output}");
            }
            finally
            {
                PlayerSettings.insecureHttpOption = previousHttpOption;
            }
        }
    }
}
