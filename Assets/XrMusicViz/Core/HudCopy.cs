using System;
using System.Globalization;
using System.Text;

namespace XrMusicViz.Core
{
    /// <summary>Wording shared by the on-screen controls and the headset panel.</summary>
    public static class HudCopy
    {
        public const string DesktopHint =
            "Drag to look around · scroll to zoom · ← → scenes · Tab browse · space play/pause · H hide";

        public const string TouchHint = "Drag to look around · pinch to zoom · tap to hide or show the controls";

        /// <summary>Phone AR: the camera is the view, so there is nothing to drag or pinch.</summary>
        public const string ArHint = "Walk around to look · tap to hide or show the controls";

        /// <summary>Second line of the first-run hint.</summary>
        public const string FlashNotice = "Flashing lights: choose Calm under Look to tone them down.";

        public static string Fit(string value, int max)
        {
            value = string.IsNullOrEmpty(value) ? "none" : value;
            if (value.Length <= max) return value;
            return value.Substring(0, max - 3) + "...";
        }

        /// <summary>Title of a bundled track by clip name, or a tidied clip name for anything else.</summary>
        public static string TrackTitle(string clipName)
        {
            if (TryTrack(clipName, out DemoTracks.Entry entry)) return entry.Title;
            if (string.IsNullOrEmpty(clipName)) return "Untitled";
            string tidy = clipName.Replace('-', ' ').Replace('_', ' ').Trim();
            return tidy.Length == 0 ? "Untitled" : char.ToUpperInvariant(tidy[0]) + tidy.Substring(1);
        }

        /// <summary>Artist of a bundled track, or empty.</summary>
        public static string TrackArtist(string clipName) => TryTrack(clipName, out DemoTracks.Entry entry) ? entry.Artist : string.Empty;

        /// <summary>File-name-safe key for a visual's thumbnail: "Tónandi Grove" becomes "tonandi-grove".</summary>
        public static string ThumbnailKey(string visualName)
        {
            if (string.IsNullOrEmpty(visualName)) return string.Empty;
            string decomposed = visualName.Normalize(NormalizationForm.FormD);
            var key = new StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                char lower = char.ToLowerInvariant(c);
                if ((lower >= 'a' && lower <= 'z') || (lower >= '0' && lower <= '9')) key.Append(lower);
                else if (key.Length > 0 && key[key.Length - 1] != '-') key.Append('-');
            }

            return key.ToString().TrimEnd('-');
        }

        static bool TryTrack(string clipName, out DemoTracks.Entry found)
        {
            found = default;
            if (string.IsNullOrEmpty(clipName)) return false;
            foreach (DemoTracks.Entry entry in DemoTracks.All)
            {
                int dot = entry.FileName.LastIndexOf('.');
                if (string.Equals(entry.FileName.Substring(0, dot), clipName, StringComparison.OrdinalIgnoreCase))
                {
                    found = entry;
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Points-to-pixels factor for the on-screen controls.</summary>
    public static class ScreenUiScale
    {
        /// <param name="handheld">Phones and tablets: a point is 1/160 inch. Desktops: about 1/110 inch.</param>
        public static float For(float dpi, bool handheld, int width, int height)
        {
            float shortSide = Math.Max(1, Math.Min(width, height));
            float byDpi = dpi > 1f ? dpi / (handheld ? 160f : 110f) : shortSide / (handheld ? 400f : 900f);
            // Never so large that a phone has fewer than 340 points across, or a window fewer than 600 down.
            float largest = handheld ? shortSide / 340f : Math.Max(1f, height / 600f);
            float scale = Math.Min(byDpi, Math.Min(largest, handheld ? 4f : 2.5f));
            return Math.Max(handheld ? 0.9f : 1f, scale);
        }
    }
}
