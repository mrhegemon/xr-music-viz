using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Batch entry point that opens Main.unity in PlayMode to run MusicVizApp's choreographed
    /// dynamic simulator promo reel (-promoReel &lt;dir&gt;), then exits cleanly when soundtrack.wav is written.
    /// </summary>
    public static class PromoReelCapture
    {
        static string _markerWav;
        static double _startTime;

        [MenuItem("XR Music Viz/Capture Dynamic Promo Reel")]
        public static void CaptureFromMenu()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        public static void CaptureFromBatch()
        {
            string dir = GetArg("-promoReel") ?? Path.GetFullPath("Builds/Promo/dynamic-frames");
            Directory.CreateDirectory(dir);
            _markerWav = Path.Combine(dir, "soundtrack.wav");
            if (File.Exists(_markerWav)) File.Delete(_markerWav);
            _startTime = EditorApplication.timeSinceStartup;

            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            EditorApplication.update += PollDone;
            EditorApplication.EnterPlaymode();
        }

        static void PollDone()
        {
            if (!string.IsNullOrEmpty(_markerWav) && File.Exists(_markerWav))
            {
                EditorApplication.update -= PollDone;
                Debug.Log($"XR Music Viz: PromoReelCapture detected {_markerWav}, exiting cleanly.");
                EditorApplication.ExitPlaymode();
                EditorApplication.Exit(0);
                return;
            }

            if (EditorApplication.timeSinceStartup - _startTime > 240.0)
            {
                EditorApplication.update -= PollDone;
                Debug.LogError("XR Music Viz: PromoReelCapture timed out after 240s.");
                EditorApplication.ExitPlaymode();
                EditorApplication.Exit(1);
            }
        }

        static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }

            return null;
        }
    }
}
