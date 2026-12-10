using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Builds an Android ARM64 APK with OpenXR + Android XR features (physical Android XR headset).
    /// The Android XR Emulator does not support Unity/OpenXR sessions.
    /// </summary>
    public static class AndroidXrBuild
    {
        const string DefaultApkPath = "Builds/AndroidXR/XRMusicViz.apk";

        [MenuItem("XR Music Viz/Build Android XR APK")]
        public static void BuildFromMenu()
        {
            BuildApk(DefaultApkPath, development: true);
        }

        /// <summary>
        /// Command-line:
        /// Unity -batchmode -nographics -projectPath . -executeMethod XrMusicViz.EditorTools.AndroidXrBuild.BuildFromBatch -quit
        /// </summary>
        public static void BuildFromBatch()
        {
            string output = GetArg("-buildOutput") ?? DefaultApkPath;
            bool development = GetArg("-development") != "0";
            BuildApk(output, development);
        }

        public static void BuildApk(string relativeOrAbsolutePath, bool development)
        {
            AndroidLaunchManifest.Use(ProjectSetup.AndroidXrProfile.AndroidXr);
            try
            {
            BuildApkInner(relativeOrAbsolutePath, development);
            }
            finally
            {
                ProjectSetup.ConfigureAndroidProfile(ProjectSetup.AndroidXrProfile.Quest);
                AndroidLaunchManifest.Use(ProjectSetup.AndroidXrProfile.Quest);
            }
        }

        static void BuildApkInner(string relativeOrAbsolutePath, bool development)
        {
            ProjectSetup.ApplyForAndroidProfile(ProjectSetup.AndroidXrProfile.AndroidXr);

            string outputPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), relativeOrAbsolutePath));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? "Builds/AndroidXR");

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = outputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = development
                    ? BuildOptions.Development | BuildOptions.AllowDebugging
                    : BuildOptions.None
            };

            Debug.Log($"XR Music Viz: building Android XR APK → {outputPath} (development={development})");
            BuildReport report = StoreTrackExclusion.Build(options, development);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"XR Music Viz: Android XR APK build failed: {summary.result} ({summary.totalErrors} errors)");
            }

            Debug.Log($"XR Music Viz: Android XR APK ready at {outputPath} ({summary.totalSize} bytes, {summary.totalTime})");
        }

        static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
