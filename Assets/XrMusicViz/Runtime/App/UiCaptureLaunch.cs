#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.IO;
using UnityEngine;

namespace XrMusicViz.App
{
    /// <summary>
    /// How a player or the editor asks for one PNG per UI screen.
    /// Command line: -uiCapture &lt;dir&gt; -uiCaptureQuit -uiCaptureHold 2 -uiCaptureNote "quest 3"
    /// Android intent extras use the same names (uiCapture=persistent writes under persistentDataPath).
    /// A file named ui-capture.request in persistentDataPath also starts a tour (deleted once read).
    /// </summary>
    public static class UiCaptureLaunch
    {
        public const string RequestFileName = "ui-capture.request";

        public static bool Completed { get; set; }

        public static bool TryConsume(out string directory, out bool quit, out float holdSeconds, out string note)
        {
            directory = null;
            quit = false;
            holdSeconds = 0f;
            note = "";

            if (TryCommandLine(out directory, out quit, out holdSeconds, out note)) return true;
            if (TryAndroidIntent(out directory, out quit, out holdSeconds, out note)) return true;
            if (TryRequestFile(out directory, out quit, out holdSeconds, out note)) return true;
            return false;
        }

        public static string PersistentDirectory()
        {
            return Path.Combine(Application.persistentDataPath, "ui-screens");
        }

        static bool TryCommandLine(out string directory, out bool quit, out float holdSeconds, out string note)
        {
            directory = ArgValue("-uiCapture");
            quit = HasArg("-uiCaptureQuit");
            holdSeconds = ParseFloat(ArgValue("-uiCaptureHold"), 0f);
            note = ArgValue("-uiCaptureNote") ?? "";
            if (string.IsNullOrEmpty(directory)) return false;
            directory = Resolve(directory);
            return true;
        }

        static bool TryRequestFile(out string directory, out bool quit, out float holdSeconds, out string note)
        {
            directory = null;
            quit = false;
            holdSeconds = 0f;
            note = "";
            string path = Path.Combine(Application.persistentDataPath, RequestFileName);
            if (!File.Exists(path)) return false;

            string text;
            try
            {
                text = File.ReadAllText(path);
                File.Delete(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("XR Music Viz: ui capture request could not be read: " + ex.Message);
                return false;
            }

            string[] lines = text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length > 0 && !lines[0].Equals("quit", StringComparison.OrdinalIgnoreCase))
            {
                directory = Resolve(lines[0].Trim());
            }
            else
            {
                directory = PersistentDirectory();
            }

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Equals("quit", StringComparison.OrdinalIgnoreCase)) quit = true;
                else if (line.StartsWith("hold=", StringComparison.OrdinalIgnoreCase))
                    holdSeconds = ParseFloat(line.Substring(5), 0f);
                else if (line.StartsWith("note=", StringComparison.OrdinalIgnoreCase))
                    note = line.Substring(5);
            }

            return !string.IsNullOrEmpty(directory);
        }

        static bool TryAndroidIntent(out string directory, out bool quit, out float holdSeconds, out string note)
        {
            directory = null;
            quit = false;
            holdSeconds = 0f;
            note = "";
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                {
                    if (intent == null) return false;
                    string value = intent.Call<string>("getStringExtra", "uiCapture");
                    if (string.IsNullOrEmpty(value)) return false;
                    directory = value == "persistent" ? PersistentDirectory() : value;
                    string quitValue = intent.Call<string>("getStringExtra", "uiCaptureQuit");
                    quit = quitValue == "1" || string.Equals(quitValue, "true", StringComparison.OrdinalIgnoreCase);
                    holdSeconds = ParseFloat(intent.Call<string>("getStringExtra", "uiCaptureHold"), 0f);
                    note = intent.Call<string>("getStringExtra", "uiCaptureNote") ?? "";
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("XR Music Viz: ui capture intent failed: " + ex.Message);
                return false;
            }
#else
            return false;
#endif
        }

        static string Resolve(string value)
        {
            if (string.IsNullOrEmpty(value) || value == "persistent") return PersistentDirectory();
            return value;
        }

        static string ArgValue(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }

            return null;
        }

        static bool HasArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }

        static float ParseFloat(string value, float fallback)
        {
            if (string.IsNullOrEmpty(value)) return fallback;
            return float.TryParse(value, out float parsed) ? parsed : fallback;
        }
    }
}
#endif
