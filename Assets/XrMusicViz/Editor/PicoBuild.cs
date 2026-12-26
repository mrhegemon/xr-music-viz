using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Android ARM64 APK using OpenXR. The PICO SDK is required for PICO Store packaging.
    /// The Quest loader and application id are restored after the build.
    /// </summary>
    public static class PicoBuild
    {
        const string DefaultApkPath = "Builds/Pico/XRMusicViz.apk";

        [MenuItem("XR Music Viz/Build Pico APK")]
        public static void BuildFromMenu()
        {
            BuildApk(DefaultApkPath, development: true);
        }

        /// <summary>
        /// Unity -batchmode -nographics -projectPath . -executeMethod XrMusicViz.EditorTools.PicoBuild.BuildFromBatch -quit
        /// </summary>
        public static void BuildFromBatch()
        {
            string output = GetArg("-buildOutput") ?? DefaultApkPath;
            bool development = StoreTrackExclusion.DevelopmentBuildRequested();
            BuildApk(output, development);
        }

        public static void BuildApk(string relativeOrAbsolutePath, bool development)
        {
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
            ProjectSetup.ApplyForAndroidProfile(ProjectSetup.AndroidXrProfile.Pico);
            bool usePicoSdk = ProjectSetup.IsPicoOpenXrSupportEnabled();
            if (StoreTrackExclusion.StoreBuildRequested() && !usePicoSdk)
            {
                throw new InvalidOperationException(
                    "PICO Store builds need the PICO Unity SDK in Unity OpenXR mode. See docs/store/release.md.");
            }

            if (usePicoSdk)
            {
                PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            }

            AndroidLaunchManifest.Use(ProjectSetup.AndroidXrProfile.Pico, useUnityPlayerActivity: usePicoSdk);

            string outputPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), relativeOrAbsolutePath));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? "Builds/Pico");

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

            Debug.Log($"XR Music Viz: building Pico OpenXR APK → {outputPath} (development={development})");
            BuildReport report = StoreTrackExclusion.Build(options, development);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"XR Music Viz: Pico APK build failed: {summary.result} ({summary.totalErrors} errors)");
            }

            Debug.Log($"XR Music Viz: Pico APK ready at {outputPath} ({summary.totalSize} bytes, {summary.totalTime})");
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
