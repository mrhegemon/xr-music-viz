using System.IO;
using UnityEditor;
using UnityEngine;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// ARKit's RoomPlan Swift wrapper is marked compatible with VisionOS in the package meta,
    /// but RoomPlan is not available on visionOS SDKs. Disable it before visionOS builds.
    /// </summary>
    public static class VisionOsPluginFix
    {
        const string RoomCaptureAssetPath =
            "Packages/com.unity.xr.arkit/Runtime/iOS/RoomCaptureSessionWrapper.swift";

        public static void ExcludeArKitIosOnlyPluginsFromVisionOs()
        {
            PluginImporter importer = AssetImporter.GetAtPath(RoomCaptureAssetPath) as PluginImporter;
            if (importer == null)
            {
                // Package may not be resolved yet.
                return;
            }

            if (!importer.GetCompatibleWithPlatform(BuildTarget.VisionOS))
            {
                return;
            }

            importer.SetCompatibleWithPlatform(BuildTarget.VisionOS, false);
            importer.SaveAndReimport();
            Debug.Log("XR Music Viz: disabled ARKit RoomCaptureSessionWrapper for VisionOS.");
        }
    }
}
