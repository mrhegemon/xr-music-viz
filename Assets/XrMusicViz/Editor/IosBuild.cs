using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Builds an iOS Xcode project with ARKit enabled (device or Simulator).
    /// </summary>
    public static class IosBuild
    {
        const string DefaultOutput = "Builds/iOS";

        [MenuItem("XR Music Viz/Build iOS Xcode Project")]
        public static void BuildFromMenu()
        {
            Build(DefaultOutput, development: true, simulator: false);
        }

        [MenuItem("XR Music Viz/Build iOS Simulator Xcode Project")]
        public static void BuildSimulatorFromMenu()
        {
            Build(DefaultOutput + "Simulator", development: true, simulator: true);
        }

        /// <summary>
        /// Command-line (device, ARKit native plugin included):
        /// Unity -batchmode -nographics -buildTarget iOS -projectPath . -executeMethod XrMusicViz.EditorTools.IosBuild.BuildFromBatch -quit
        /// Optional: -buildOutput Builds/iOS -simulator 1
        /// -buildTarget iOS is required. Without it the editor is still compiled for the previous target and ARKit omits libUnityARKit.a.
        /// </summary>
        public static void BuildFromBatch()
        {
            string output = GetArg("-buildOutput") ?? DefaultOutput;
            bool development = StoreTrackExclusion.DevelopmentBuildRequested();
            bool simulator = GetArg("-simulator") == "1";
            Build(output, development, simulator);
        }

        public static void Build(string relativeOrAbsolutePath, bool development, bool simulator)
        {
            ProjectSetup.ApplyForIos();

            string outputPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), relativeOrAbsolutePath));
            Directory.CreateDirectory(outputPath);

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);
            EditorUserBuildSettings.iOSXcodeBuildConfig = development
                ? XcodeBuildConfig.Debug
                : XcodeBuildConfig.Release;
            EditorUserBuildSettings.symlinkSources = false;

            // SDK selection: Device vs Simulator. Apple Silicon Macs need ARM64 simulator slices.
            PlayerSettings.iOS.sdkVersion = simulator
                ? iOSSdkVersion.SimulatorSDK
                : iOSSdkVersion.DeviceSDK;
            if (simulator)
            {
                // PlayerSettings.iOS has no public simulatorArchitecture setter in 6000.3; write the asset field.
                // 0 = Intel x86_64, 1 = ARM64, 2 = Universal (Unity ProjectSettings).
                SetProjectSettingsInt("iOSSimulatorArchitecture", 1);
            }

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = outputPath,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = development
                    ? BuildOptions.Development | BuildOptions.AllowDebugging
                    : BuildOptions.None
            };

            Debug.Log($"XR Music Viz: building iOS → {outputPath} (simulator={simulator}, development={development})");
            BuildReport report = StoreTrackExclusion.Build(options, development);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"XR Music Viz: iOS build failed: {summary.result} ({summary.totalErrors} errors)");
            }

            Debug.Log($"XR Music Viz: iOS Xcode project ready at {outputPath} ({summary.totalSize} bytes, {summary.totalTime})");
        }

        static void SetProjectSettingsInt(string propertyName, int value)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogWarning($"XR Music Viz: could not load ProjectSettings to set {propertyName}.");
                return;
            }

            var so = new SerializedObject(assets[0]);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null)
            {
                Debug.LogWarning($"XR Music Viz: ProjectSettings property '{propertyName}' missing.");
                return;
            }

            prop.intValue = value;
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
