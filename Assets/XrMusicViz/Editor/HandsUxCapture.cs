using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;
using XrMusicViz.App;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Editor helper for Hands UX documentation screenshots (Game view).
    /// Prefer Meta XR Simulator SessionCapture for headset-mirrored frames.
    /// </summary>
    public static class HandsUxCapture
    {
        [MenuItem("XR Music Viz/Capture Hands UX Screenshots")]
        public static void CaptureFromMenu()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorApplication.EnterPlaymode();
            }
        }

        /// <summary>
        /// Unity -batchmode -projectPath . -executeMethod XrMusicViz.EditorTools.HandsUxCapture.CaptureFromBatch
        /// Optional: -captureDir /abs/path -captureSeconds 4
        /// Note: needs a graphics device (omit -nographics) for ScreenCapture.
        /// </summary>
        public static void CaptureFromBatch()
        {
            string dir = GetArg("-captureDir") ?? Path.GetFullPath("Builds/HandsUxCapture");
            float seconds = 4f;
            string sec = GetArg("-captureSeconds");
            if (!string.IsNullOrEmpty(sec)) float.TryParse(sec, out seconds);
            Directory.CreateDirectory(dir);

            var host = new GameObject("HandsUxCaptureHost").AddComponent<CaptureHost>();
            host.Configure(dir, seconds);
            EditorApplication.EnterPlaymode();
        }

        sealed class CaptureHost : MonoBehaviour
        {
            string _dir;
            float _seconds;
            bool _started;

            public void Configure(string dir, float seconds)
            {
                _dir = dir;
                _seconds = seconds;
                DontDestroyOnLoad(gameObject);
            }

            void Update()
            {
                if (_started || !EditorApplication.isPlaying) return;
                if (Time.realtimeSinceStartup < 2.5f) return;
                _started = true;
                StartCoroutine(Run());
            }

            IEnumerator Run()
            {
                yield return new WaitForSecondsRealtime(0.5f);
                MusicVizApp app = FindFirstObjectByType<MusicVizApp>();
                if (app != null) app.SelectVisualByIndex(0);

                float interval = 1f / 6f;
                int frames = Mathf.Max(3, Mathf.RoundToInt(_seconds * 6f));
                for (int i = 0; i < frames; i++)
                {
                    yield return new WaitForEndOfFrame();
                    Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(_dir, $"editor-hud_{i:D3}.png"), tex.EncodeToPNG());
                    Destroy(tex);
                    if (app != null && i == 2) app.SelectVisualByIndex(1);
                    if (app != null && i == 4) app.SelectVisualByIndex(2);
                    yield return new WaitForSecondsRealtime(interval);
                }

                Debug.Log($"XR Music Viz: Hands UX editor capture → {_dir}");
                EditorApplication.ExitPlaymode();
                EditorApplication.Exit(0);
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
