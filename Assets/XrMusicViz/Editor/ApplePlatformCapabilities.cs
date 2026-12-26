using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Ensures Apple platforms (iOS, visionOS, macOS simulator) carry microphone /
    /// camera usage strings and macOS audio-input entitlements for mic + future loopback.
    /// Does not implement loopback capture — only capability plumbing for the audio stream.
    /// </summary>
    public sealed class ApplePlatformCapabilities : IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;

        const string MicrophoneReason =
            "XR Music Viz analyses live audio on the device (microphone, and system audio when you allow capture) to draw visuals. Audio is not recorded or uploaded.";
        const string CameraReason =
            "XR Music Viz uses the camera for AR placement of the music visualizer in your space.";

        public void OnPostprocessBuild(BuildReport report)
        {
            BuildTarget target = report.summary.platform;
            string output = report.summary.outputPath;

            if (target == BuildTarget.iOS || target == BuildTarget.VisionOS)
            {
                EnsureAppleUsageDescriptions(output);
                if (target == BuildTarget.iOS)
                {
                    LinkIosFrameworksAfterIl2Cpp(output);
                }

                return;
            }

            if (target == BuildTarget.StandaloneOSX)
            {
                EnsureMacUsageDescriptions(output);
                EnsureMacEntitlements(output);
            }
        }

        /// <summary>
        /// UnityFramework links il2cpp.a last. Append ARKit and the system frameworks after it,
        /// as separate -framework pairs. PBXProject collapses a repeated "-framework" token.
        /// Batch exports also need <c>-buildTarget iOS</c> so ARKit's native archive is copied.
        /// </summary>
        static void LinkIosFrameworksAfterIl2Cpp(string xcodeProjectPath)
        {
            // The iOS Xcode extension is optional on editors building other platforms.
            string projPath = Path.Combine(xcodeProjectPath, "Unity-iPhone.xcodeproj", "project.pbxproj");
            if (!File.Exists(projPath)) return;

            // PBXProject collapses repeated "-framework" entries, which leaves the framework
            // names as loose files on the link line. Write each flag as its own pair.
            string text = File.ReadAllText(projPath);
            // The pbxproj stores the path as a quoted string, so the line contains \" around it.
            const string anchor = "\"\\\"$CONFIGURATION_BUILD_DIR/il2cpp.a\\\"\",";
            const string flags =
                "\"\\\"$CONFIGURATION_BUILD_DIR/il2cpp.a\\\"\",\n" +
                "\t\t\t\t\t\"-framework\",\n\t\t\t\t\tFoundation,\n" +
                "\t\t\t\t\t\"-framework\",\n\t\t\t\t\tARKit,\n" +
                "\t\t\t\t\t\"-framework\",\n\t\t\t\t\tCoreAudio,\n" +
                "\t\t\t\t\t\"-framework\",\n\t\t\t\t\tAudioToolbox,\n" +
                "\t\t\t\t\t\"-framework\",\n\t\t\t\t\tAVFoundation,\n" +
                "\t\t\t\t\t\"-framework\",\n\t\t\t\t\tUIKit,\n" +
                "\t\t\t\t\t\"-framework\",\n\t\t\t\t\tCoreVideo,\n" +
                "\t\t\t\t\t\"-framework\",\n\t\t\t\t\tMetal,\n" +
                "\t\t\t\t\t\"-framework\",\n\t\t\t\t\tQuartzCore,";
            if (text.Contains(anchor) && !text.Contains("\"-framework\",\n\t\t\t\t\tARKit,"))
            {
                text = text.Replace(anchor, flags);
                File.WriteAllText(projPath, text);
            }

            Debug.Log("XR Music Viz: linked ARKit and Foundation after il2cpp.a in UnityFramework.");
        }

        static void EnsureAppleUsageDescriptions(string xcodeProjectPath)
        {
            string infoPlist = FindInfoPlist(xcodeProjectPath);
            if (string.IsNullOrEmpty(infoPlist))
            {
                Debug.LogWarning("XR Music Viz: Info.plist not found in Apple export; skipping usage-string merge.");
                return;
            }

            MergePlistString(infoPlist, "NSMicrophoneUsageDescription", MicrophoneReason);
            MergePlistString(infoPlist, "NSCameraUsageDescription", CameraReason);
            Debug.Log($"XR Music Viz: ensured mic/camera usage strings in {infoPlist}");
        }

        static void EnsureMacUsageDescriptions(string appPath)
        {
            string infoPlist = Path.Combine(appPath, "Contents", "Info.plist");
            if (!File.Exists(infoPlist))
            {
                Debug.LogWarning($"XR Music Viz: macOS Info.plist missing at {infoPlist}");
                return;
            }

            MergePlistString(infoPlist, "NSMicrophoneUsageDescription", MicrophoneReason);
            MergePlistString(infoPlist, "NSCameraUsageDescription", CameraReason);
            Debug.Log($"XR Music Viz: ensured macOS mic/camera usage strings in {infoPlist}");
        }

        static void EnsureMacEntitlements(string appPath)
        {
            string source = Path.GetFullPath(Path.Combine(
                Directory.GetCurrentDirectory(),
                "Assets/Plugins/OSX/XRMusicViz.entitlements"));
            if (!File.Exists(source))
            {
                Debug.LogWarning("XR Music Viz: Assets/Plugins/OSX/XRMusicViz.entitlements missing.");
                return;
            }

            string destDir = Path.Combine(appPath, "Contents");
            Directory.CreateDirectory(destDir);
            string dest = Path.Combine(destDir, "XRMusicViz.entitlements");
            File.Copy(source, dest, overwrite: true);
            Debug.Log($"XR Music Viz: copied macOS audio-input entitlements → {dest}");
        }

        static string FindInfoPlist(string root)
        {
            string direct = Path.Combine(root, "Info.plist");
            if (File.Exists(direct)) return direct;

            // Unity sometimes nests under the product name.
            if (!Directory.Exists(root)) return null;
            foreach (string candidate in Directory.EnumerateFiles(root, "Info.plist", SearchOption.AllDirectories))
            {
                // Prefer the top-level Unity-iPhone / Unity-VisionOS Info.plist, not Pods.
                if (candidate.IndexOf($"{Path.DirectorySeparatorChar}Pods{Path.DirectorySeparatorChar}") >= 0)
                {
                    continue;
                }

                return candidate;
            }

            return null;
        }

        /// <summary>
        /// Inserts or replaces a string value for <paramref name="key"/> in a text/xml plist.
        /// Avoids a hard dependency on Xcode API packages so visionOS/iOS both work.
        /// </summary>
        internal static void MergePlistString(string plistPath, string key, string value)
        {
            string text = File.ReadAllText(plistPath, Encoding.UTF8);
            string keyTag = $"<key>{key}</key>";
            string valueTag = $"\t<string>{EscapeXml(value)}</string>";
            int keyIndex = text.IndexOf(keyTag, System.StringComparison.Ordinal);
            if (keyIndex >= 0)
            {
                int afterKey = keyIndex + keyTag.Length;
                int stringStart = text.IndexOf("<string>", afterKey, System.StringComparison.Ordinal);
                int stringEnd = stringStart >= 0
                    ? text.IndexOf("</string>", stringStart, System.StringComparison.Ordinal)
                    : -1;
                if (stringStart >= 0 && stringEnd > stringStart)
                {
                    string updated = text.Substring(0, stringStart)
                        + $"<string>{EscapeXml(value)}</string>"
                        + text.Substring(stringEnd + "</string>".Length);
                    File.WriteAllText(plistPath, updated, Encoding.UTF8);
                    return;
                }
            }

            const string dictClose = "</dict>";
            int close = text.LastIndexOf(dictClose, System.StringComparison.Ordinal);
            if (close < 0)
            {
                Debug.LogWarning($"XR Music Viz: could not merge {key} into {plistPath}");
                return;
            }

            string insertion = $"\t{keyTag}\n{valueTag}\n";
            text = text.Insert(close, insertion);
            File.WriteAllText(plistPath, text, Encoding.UTF8);
        }

        static string EscapeXml(string value)
        {
            return value
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;")
                .Replace("'", "&apos;");
        }

        [MenuItem("XR Music Viz/Apply Apple Platform Capabilities")]
        public static void ApplyFromMenu()
        {
            PlayerSettings.iOS.microphoneUsageDescription = MicrophoneReason;
            PlayerSettings.iOS.cameraUsageDescription = CameraReason;
            // Standalone / visionOS reuse the same ProjectSettings usage-description fields in Unity 6.
            SetProjectSettingsString("microphoneUsageDescription", MicrophoneReason);
            SetProjectSettingsString("cameraUsageDescription", CameraReason);
            AssetDatabase.SaveAssets();
            Debug.Log("XR Music Viz: Apple mic/camera usage descriptions applied to PlayerSettings.");
        }

        static void SetProjectSettingsString(string propertyName, string value)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null) return;
            prop.stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
