using System.IO;
using UnityEditor;
using UnityEngine;
using XrMusicViz.Core;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Rewrites the Android launcher categories for Quest, phone AR, or Android XR, then the build restores Quest
    /// so the working tree matches the committed manifest.
    /// </summary>
    public static class AndroidLaunchManifest
    {
        public const string AssetPath = "Assets/Plugins/Android/AndroidManifest.xml";

        public static void Use(ProjectSetup.AndroidXrProfile profile, bool useUnityPlayerActivity = false)
        {
            AndroidLaunchProfile.Kind kind = profile switch
            {
                ProjectSetup.AndroidXrProfile.ArCore => AndroidLaunchProfile.Kind.PhoneAr,
                ProjectSetup.AndroidXrProfile.AndroidXr => AndroidLaunchProfile.Kind.AndroidXr,
                ProjectSetup.AndroidXrProfile.Pico => AndroidLaunchProfile.Kind.Pico,
                _ => AndroidLaunchProfile.Kind.Quest
            };

            string path = Path.Combine(Directory.GetCurrentDirectory(), AssetPath);
            File.WriteAllText(path, AndroidLaunchProfile.ManifestXml(kind, useUnityPlayerActivity));
            AssetDatabase.ImportAsset(AssetPath);
            Debug.Log($"XR Music Viz: Android manifest launcher profile = {kind}.");
        }
    }
}
