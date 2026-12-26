using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Builds a visionOS Xcode project as a windowed app (no PolySpatial; immersive needs Unity Pro).
    /// </summary>
    public static class VisionOsBuild
    {
        const string DefaultOutput = "Builds/visionOS";

        [MenuItem("XR Music Viz/Build visionOS Xcode Project")]
        public static void BuildFromMenu()
        {
            Build(DefaultOutput, development: true, simulator: true);
        }

        /// <summary>
        /// Command-line:
        /// Unity -batchmode -nographics -projectPath . -executeMethod XrMusicViz.EditorTools.VisionOsBuild.BuildFromBatch -quit
        /// Optional: -buildOutput Builds/visionOS -simulator 1
        /// </summary>
        public static void BuildFromBatch()
        {
            string output = GetArg("-buildOutput") ?? DefaultOutput;
            bool development = StoreTrackExclusion.DevelopmentBuildRequested();
            // Default to simulator on this Mac unless -simulator 0.
            bool simulator = GetArg("-simulator") != "0";
            Build(output, development, simulator);
        }

        public static void Build(string relativeOrAbsolutePath, bool development, bool simulator)
        {
            ProjectSetup.ApplyForVisionOs();

            string outputPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), relativeOrAbsolutePath));
            Directory.CreateDirectory(outputPath);

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.VisionOS, BuildTarget.VisionOS);

            // Prefer Simulator vs Device via serialized PlayerSettings (API name varies by Unity patch).
            SetVisionOsSdk(simulator);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = outputPath,
                target = BuildTarget.VisionOS,
                targetGroup = BuildTargetGroup.VisionOS,
                options = development
                    ? BuildOptions.Development | BuildOptions.AllowDebugging
                    : BuildOptions.None
            };

            VisionOsPluginFix.ExcludeArKitIosOnlyPluginsFromVisionOs();

            Debug.Log($"XR Music Viz: building visionOS → {outputPath} (simulator={simulator}, development={development})");
            BuildReport report = StoreTrackExclusion.Build(options, development);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"XR Music Viz: visionOS build failed: {summary.result} ({summary.totalErrors} errors)");
            }

            StripRoomPlanFromExportedProject(outputPath);
            Debug.Log($"XR Music Viz: visionOS Xcode project ready at {outputPath} ({summary.totalSize} bytes, {summary.totalTime})");
        }

        /// <summary>
        /// ARKit RoomPlan is iOS-only; Unity may still copy the Swift wrapper into visionOS exports.
        /// </summary>
        static void StripRoomPlanFromExportedProject(string outputPath)
        {
            string swift = Path.Combine(outputPath, "Libraries", "com.unity.xr.arkit", "Runtime", "iOS", "RoomCaptureSessionWrapper.swift");
            if (File.Exists(swift))
            {
                File.Delete(swift);
                Debug.Log($"XR Music Viz: removed RoomPlan Swift from visionOS export: {swift}");
            }

            string pbx = Path.Combine(outputPath, "Unity-VisionOS.xcodeproj", "project.pbxproj");
            if (!File.Exists(pbx))
            {
                return;
            }

            string text = File.ReadAllText(pbx);
            string[] lines = text.Split('\n');
            var kept = new System.Collections.Generic.List<string>(lines.Length);
            foreach (string line in lines)
            {
                if (line.IndexOf("RoomCaptureSessionWrapper", System.StringComparison.Ordinal) >= 0)
                {
                    continue;
                }

                kept.Add(line);
            }

            if (kept.Count != lines.Length)
            {
                File.WriteAllText(pbx, string.Join("\n", kept));
                Debug.Log("XR Music Viz: stripped RoomCaptureSessionWrapper references from visionOS pbxproj.");
            }
        }

        static void SetVisionOsSdk(bool simulator)
        {
            // VisionOSSdkVersion: 0 = Device, 1 = Simulator in Unity 6000.3 ProjectSettings.
            UnityEngine.Object[] assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogWarning("XR Music Viz: could not load ProjectSettings to set visionOS SDK.");
                return;
            }

            var so = new SerializedObject(assets[0]);
            SerializedProperty prop = so.FindProperty("VisionOSSdkVersion");
            if (prop == null)
            {
                Debug.LogWarning("XR Music Viz: VisionOSSdkVersion property missing; using editor default SDK.");
                return;
            }

            prop.intValue = simulator ? 1 : 0;
            so.ApplyModifiedPropertiesWithoutUndo();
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
