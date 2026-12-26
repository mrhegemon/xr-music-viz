using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Builds a macOS Standalone player for Meta XR Simulator (OpenXR runtime on desktop).
    /// </summary>
    public static class SimulatorBuild
    {
        const string DefaultAppPath = "Builds/Simulator/XRMusicViz.app";

        [MenuItem("XR Music Viz/Build macOS Simulator Player")]
        public static void BuildFromMenu()
        {
            BuildMac(DefaultAppPath, development: true);
        }

        /// <summary>
        /// Command-line:
        /// Unity -batchmode -nographics -projectPath . -executeMethod XrMusicViz.EditorTools.SimulatorBuild.BuildMacFromBatch -quit
        /// Optional: -buildOutput Builds/Simulator/XRMusicViz.app
        /// </summary>
        public static void BuildMacFromBatch()
        {
            ProjectSetup.Apply();
            string output = GetArg("-buildOutput") ?? DefaultAppPath;
            bool development = StoreTrackExclusion.DevelopmentBuildRequested();
            BuildMac(output, development);
        }

        public static void BuildMac(string relativeOrAbsolutePath, bool development)
        {
            string outputPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), relativeOrAbsolutePath));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? "Builds/Simulator");

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = outputPath,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = development
                    ? BuildOptions.Development | BuildOptions.AllowDebugging
                    : BuildOptions.None
            };

            Debug.Log($"XR Music Viz: building macOS Standalone → {outputPath} (development={development})");
            BuildReport report = StoreTrackExclusion.Build(options, development);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"XR Music Viz: macOS build failed: {summary.result} ({summary.totalErrors} errors)");
            }

            CopyMacOpenXrLoaderIntoAppBundle(outputPath);

            Debug.Log($"XR Music Viz: macOS player ready at {outputPath} ({summary.totalSize} bytes, {summary.totalTime})");
        }

        /// <summary>
        /// Unity ships the Khronos loader separately from UnityOpenXR.dylib; Meta XR Simulator needs it in Contents/Plugins.
        /// </summary>
        static void CopyMacOpenXrLoaderIntoAppBundle(string appPath)
        {
            string packageRoot = Path.Combine(Directory.GetCurrentDirectory(), "Library", "PackageCache");
            string loaderSrc = Directory.Exists(packageRoot)
                ? Directory.EnumerateFiles(packageRoot, "libopenxr_loader.dylib", SearchOption.AllDirectories)
                    .FirstOrDefault(p => p.Contains("RuntimeLoaders" + Path.DirectorySeparatorChar + "osx"))
                : null;

            if (string.IsNullOrEmpty(loaderSrc) || !File.Exists(loaderSrc))
            {
                throw new Exception(
                    "XR Music Viz: could not find com.unity.xr.openxr macOS libopenxr_loader.dylib under PackageCache; " +
                    "Meta XR Simulator needs it or the player stays Flat ('Failed to load openxr runtime loader').");
            }

            // Unity macOS player layout uses PlugIns (capital I).
            string pluginsDir = Path.Combine(appPath, "Contents", "PlugIns");
            Directory.CreateDirectory(pluginsDir);
            string dest = Path.Combine(pluginsDir, "openxr_loader.dylib");
            File.Copy(loaderSrc, dest, overwrite: true);
            File.Copy(loaderSrc, Path.Combine(pluginsDir, "libopenxr_loader.dylib"), overwrite: true);
            Debug.Log($"XR Music Viz: copied OpenXR loader → {dest}");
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