using UnityEngine;

namespace XrMusicViz.App
{
    /// <summary>
    /// Remembers the listener's choices between runs. Off in batch mode, under the capture and demo command
    /// line switches, and when a test sets <see cref="Disabled"/>, so automated runs always start the same.
    /// </summary>
    public static class UserSettings
    {
        public static bool Disabled;

        const string Prefix = "xrmv.";

        static bool Off => Disabled || Application.isBatchMode;

        public static string GetString(string key, string fallback) => Off ? fallback : PlayerPrefs.GetString(Prefix + key, fallback);

        public static int GetInt(string key, int fallback) => Off ? fallback : PlayerPrefs.GetInt(Prefix + key, fallback);

        public static void SetString(string key, string value)
        {
            if (!Off) PlayerPrefs.SetString(Prefix + key, value ?? string.Empty);
        }

        public static void SetInt(string key, int value)
        {
            if (!Off) PlayerPrefs.SetInt(Prefix + key, value);
        }

        public static void Save()
        {
            if (!Off) PlayerPrefs.Save();
        }
    }
}
