using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using XrMusicViz.Core;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Builds an Android ARM64 APK or App Bundle with OpenXR + Android XR features (physical Android XR headset).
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
        /// Pass an .aab path to -buildOutput for Google Play.
        /// </summary>
        public static void BuildFromBatch()
        {
            string output = GetArg("-buildOutput") ?? DefaultApkPath;
            bool development = StoreTrackExclusion.DevelopmentBuildRequested();
            bool appBundle = string.Equals(Path.GetExtension(output), ".aab", StringComparison.OrdinalIgnoreCase);
            Build(output, development, appBundle);
        }

        public static void BuildApk(string relativeOrAbsolutePath, bool development)
        {
            Build(relativeOrAbsolutePath, development, appBundle: false);
        }

        static void Build(string relativeOrAbsolutePath, bool development, bool appBundle)
        {
            bool previousAppBundle = EditorUserBuildSettings.buildAppBundle;
            int previousVersionCode = PlayerSettings.Android.bundleVersionCode;
            AndroidLaunchManifest.Use(ProjectSetup.AndroidXrProfile.AndroidXr);
            try
            {
                BuildPlayer(relativeOrAbsolutePath, development, appBundle);
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = previousAppBundle;
                PlayerSettings.Android.bundleVersionCode = previousVersionCode;
                ProjectSetup.ConfigureAndroidProfile(ProjectSetup.AndroidXrProfile.Quest);
                AndroidLaunchManifest.Use(ProjectSetup.AndroidXrProfile.Quest);
            }
        }

        static void BuildPlayer(string relativeOrAbsolutePath, bool development, bool appBundle)
        {
            ProjectSetup.ApplyForAndroidProfile(ProjectSetup.AndroidXrProfile.AndroidXr);

            string outputPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), relativeOrAbsolutePath));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? "Builds/AndroidXR");

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            if (appBundle)
            {
                // Google Play serves mobile and Android XR tracks from the same app record.
                PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, StoreIdentifiers.PhoneArApplicationId);
                PlayerSettings.Android.bundleVersionCode = checked(PlayerSettings.Android.bundleVersionCode + 1);
            }

            EditorUserBuildSettings.buildAppBundle = appBundle;
            string artifact = appBundle ? "App Bundle" : "APK";
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = outputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                // Scope this to the XR build, including the Play bundle that shares the phone ID.
                extraScriptingDefines = new[] { "VIBEVIZ_ANDROID_XR" },
                options = development
                    ? BuildOptions.Development | BuildOptions.AllowDebugging
                    : BuildOptions.None
            };

            Debug.Log($"XR Music Viz: building Android XR {artifact} → {outputPath} (development={development})");
            BuildReport report = StoreTrackExclusion.Build(options, development);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"XR Music Viz: Android XR {artifact} build failed: {summary.result} ({summary.totalErrors} errors)");
            }

            Debug.Log($"XR Music Viz: Android XR {artifact} ready at {outputPath} ({summary.totalSize} bytes, {summary.totalTime})");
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
