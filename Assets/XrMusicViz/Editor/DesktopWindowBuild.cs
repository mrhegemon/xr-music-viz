using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.XR.OpenXR;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR.Management;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Windowed standalone player that stays Flat (no OpenXR startup). For desktop and windowed play.
    /// Meta XR Simulator builds stay on <see cref="SimulatorBuild"/>, which keeps the OpenXR loader.
    /// </summary>
    public static class DesktopWindowBuild
    {
        // OpenXR adds its settings to the player even with InitManagerOnStart disabled.
        // Only the windowed build should skip these assets. Simulator and XR builds need them.
        static bool _buildingFlat;

        sealed class FlatPlayerSettings : IPreprocessBuildWithReport
        {
            public int callbackOrder => int.MaxValue;

            public void OnPreprocessBuild(BuildReport report)
            {
                if (!_buildingFlat || report.summary.platformGroup != BuildTargetGroup.Standalone) return;
                var preload = PlayerSettings.GetPreloadedAssets();
                PlayerSettings.SetPreloadedAssets(Array.FindAll(preload, asset =>
                    !(asset is OpenXRSettings) && !(asset is XRGeneralSettings)));
                Debug.Log("XR Music Viz: excluded XR startup settings from windowed player.");
            }
        }

        [MenuItem("XR Music Viz/Build Desktop Windowed Player")]
        public static void BuildFromMenu()
        {
            Build(null, development: true);
        }

        /// <summary>
        /// Unity -batchmode -nographics -projectPath . -executeMethod XrMusicViz.EditorTools.DesktopWindowBuild.BuildFromBatch -quit
        /// Optional: -buildOutput Builds/Desktop/XRMusicViz
        /// </summary>
        public static void BuildFromBatch()
        {
            bool development = StoreTrackExclusion.DevelopmentBuildRequested();
            Build(GetArg("-buildOutput"), development);
        }

        public static void Build(string relativeOrAbsolutePath, bool development)
        {
            BuildTarget target = HostStandaloneTarget();
            string relative = string.IsNullOrEmpty(relativeOrAbsolutePath)
                ? DefaultRelativePath(target)
                : relativeOrAbsolutePath;
            string outputPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), relative));
            string parent = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);

            var previousAssets = PlayerSettings.GetPreloadedAssets();
            XRGeneralSettings xr = StandaloneSettings();
            bool previousInit = xr != null && xr.InitManagerOnStart;
            if (xr != null) xr.InitManagerOnStart = false;

            FullScreenMode previousMode = PlayerSettings.fullScreenMode;
            bool previousResize = PlayerSettings.resizableWindow;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;

            try
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, target);
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/Main.unity" },
                    locationPathName = outputPath,
                    target = target,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = development
                        ? BuildOptions.Development | BuildOptions.AllowDebugging
                        : BuildOptions.None
                };

                Debug.Log($"XR Music Viz: building windowed desktop player → {outputPath} ({target}, development={development})");
                _buildingFlat = true;
                BuildReport report = StoreTrackExclusion.Build(options, development);
                BuildSummary summary = report.summary;
                if (summary.result != BuildResult.Succeeded)
                {
                    throw new Exception($"XR Music Viz: desktop player build failed: {summary.result} ({summary.totalErrors} errors)");
                }

                Debug.Log($"XR Music Viz: windowed player ready at {outputPath} ({summary.totalSize} bytes, {summary.totalTime})");
            }
            finally
            {
                _buildingFlat = false;
                PlayerSettings.SetPreloadedAssets(previousAssets);
                if (xr != null) xr.InitManagerOnStart = previousInit;
                PlayerSettings.fullScreenMode = previousMode;
                PlayerSettings.resizableWindow = previousResize;
            }
        }

        static BuildTarget HostStandaloneTarget()
        {
#if UNITY_EDITOR_OSX
            return BuildTarget.StandaloneOSX;
#elif UNITY_EDITOR_WIN
            return BuildTarget.StandaloneWindows64;
#else
            return BuildTarget.StandaloneLinux64;
#endif
        }

        static string DefaultRelativePath(BuildTarget target)
        {
            if (target == BuildTarget.StandaloneOSX) return "Builds/Desktop/XRMusicViz.app";
            if (target == BuildTarget.StandaloneWindows64) return "Builds/Desktop/XRMusicViz.exe";
            return "Builds/Desktop/XRMusicViz";
        }

        static XRGeneralSettings StandaloneSettings()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget per))
            {
                return null;
            }

            return per.SettingsForBuildTarget(BuildTargetGroup.Standalone);
        }

        static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }

            return null;
        }
    }
}
