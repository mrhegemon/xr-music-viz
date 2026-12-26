using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Builds an Android ARM64 APK for Meta Quest. Run ProjectSetup first so OpenXR is enabled.
    /// </summary>
    public static class QuestBuild
    {
        const string DefaultApkPath = "Builds/Quest/XRMusicViz.apk";

        [MenuItem("XR Music Viz/Build Quest APK")]
        public static void BuildFromMenu()
        {
            BuildApk(DefaultApkPath, development: true);
        }

        /// <summary>
        /// Command-line:
        /// Unity -batchmode -nographics -projectPath . -executeMethod XrMusicViz.EditorTools.QuestBuild.BuildFromBatch -quit
        /// Optional: -buildOutput Builds/Quest/XRMusicViz.apk -questVersionCode 2
        /// </summary>
        public static void BuildFromBatch()
        {
            string versionArg = GetArg("-questVersionCode");
            int previousVersionCode = PlayerSettings.Android.bundleVersionCode;
            int versionCode = previousVersionCode;
            if (versionArg != null && (!int.TryParse(versionArg, out versionCode) || versionCode < 1))
                throw new ArgumentException("-questVersionCode must be a positive integer.");

            ProjectSetup.Apply();
            string output = GetArg("-buildOutput") ?? DefaultApkPath;
            bool development = StoreTrackExclusion.DevelopmentBuildRequested();
            try
            {
                PlayerSettings.Android.bundleVersionCode = versionCode;
                BuildApk(output, development);
            }
            finally
            {
                PlayerSettings.Android.bundleVersionCode = previousVersionCode;
            }
        }

        public static void BuildApk(string relativeOrAbsolutePath, bool development)
        {
            UIOrientation previousOrientation = PlayerSettings.defaultInterfaceOrientation;
            AndroidLaunchManifest.Use(ProjectSetup.AndroidXrProfile.Quest);
            try
            {
                // Unity generates the launcher orientation from PlayerSettings and can overwrite the manifest.
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
                BuildApkInner(relativeOrAbsolutePath, development);
            }
            finally
            {
                PlayerSettings.defaultInterfaceOrientation = previousOrientation;
                ProjectSetup.ConfigureAndroidProfile(ProjectSetup.AndroidXrProfile.Quest);
                AndroidLaunchManifest.Use(ProjectSetup.AndroidXrProfile.Quest);
            }
        }

        static void BuildApkInner(string relativeOrAbsolutePath, bool development)
        {
            ProjectSetup.ConfigureAndroidProfile(ProjectSetup.AndroidXrProfile.Quest);
            string outputPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), relativeOrAbsolutePath));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? "Builds/Quest");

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

            Debug.Log($"XR Music Viz: building Quest APK → {outputPath} (development={development})");
            BuildReport report = StoreTrackExclusion.Build(options, development);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"XR Music Viz: Quest APK build failed: {summary.result} ({summary.totalErrors} errors)");
            }

            Debug.Log($"XR Music Viz: Quest APK ready at {outputPath} ({summary.totalSize} bytes, {summary.totalTime})");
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
