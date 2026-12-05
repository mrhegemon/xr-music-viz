namespace XrMusicViz.Core
{
    /// <summary>Shared wording for the world-space HUD and the desktop on-screen panel.</summary>
    public static class HudCopy
    {
        public static string SourceLine(string source) => "Source: " + Clean(source);

        public static string VisualLine(string visual) => "Visual: " + Clean(visual);

        public static string PaletteLine(string palette) => "Palette: " + Clean(palette);

        public static string BackgroundLine(string background) => "Background: " + Clean(background);

        public static string PinLine(bool pinned) => pinned ? "Pin: pinned" : "Pin: free";

        public static string RecenterLine() => "Recenter: overhead";

        public static string DesktopFooter =>
            "Keys   S source    V next    , previous    P palette    B background    G pin    R recenter    [ ] feel";

        public static string FeelLine(string feel) => "Feel: " + Clean(feel);

        public static string WorldBlock(
            string mode,
            string hands,
            string source,
            string visual,
            string palette,
            string background,
            bool pinned)
        {
            return SourceLine(Fit(source, 36)) + "\n"
                + VisualLine(Fit(visual, 36)) + "\n"
                + PaletteLine(Fit(palette, 28)) + "\n"
                + BackgroundLine(Fit(background, 16)) + "    " + (pinned ? "PINNED" : "free") + "\n"
                + Clean(mode) + "  ·  " + Clean(hands) + "  ·  Recenter places it overhead";
        }

        public static string WorldBlock(
            string mode,
            string hands,
            string source,
            string visual,
            string palette,
            string background,
            bool pinned,
            string music)
        {
            string block = WorldBlock(mode, hands, source, visual, palette, background, pinned);
            if (string.IsNullOrEmpty(music)) return block;
            return block + "\n" + music;
        }

        public static string Fit(string value, int max)
        {
            value = Clean(value);
            if (value.Length <= max) return value;
            return value.Substring(0, max - 3) + "...";
        }

        static string Clean(string value) => string.IsNullOrEmpty(value) ? "none" : value;
    }

    /// <summary>Pixel layout for the on-screen control panel. Origin is top-left, same as OnGUI.</summary>
    public static class ScreenHudLayout
    {
        public const float PanelWidth = 560f;
        public const float HeaderHeight = 28f;
        public const float RowHeight = 28f;
        public const float FooterHeight = 24f;
        public const int RowCount = 7;

        public static readonly string[] Labels =
        {
            "Source", "Visual", "Palette", "Background", "Pin", "Recenter", "Feel"
        };

        public static readonly string[] Actions =
        {
            "Next", "Next", "Next", "Next", "Toggle", "Place", "Cycle"
        };

        public static float PanelHeight => HeaderHeight + (RowCount * RowHeight) + FooterHeight + 8f;

        public struct RectF
        {
            public float X;
            public float Y;
            public float W;
            public float H;

            public bool Contains(float x, float y)
            {
                return x >= X && y >= Y && x < X + W && y < Y + H;
            }

            public bool Overlaps(RectF other)
            {
                return X < other.X + other.W && other.X < X + W && Y < other.Y + other.H && other.Y < Y + H;
            }

            public bool Inside(RectF outer)
            {
                return X >= outer.X && Y >= outer.Y && X + W <= outer.X + outer.W + 0.01f && Y + H <= outer.Y + outer.H + 0.01f;
            }
        }

        public static RectF Panel(float safeX, float safeTop)
        {
            return new RectF { X = safeX, Y = safeTop, W = PanelWidth, H = PanelHeight };
        }

        public static RectF RowButton(RectF panel, int row)
        {
            return new RectF
            {
                X = panel.X + panel.W - 88f,
                Y = panel.Y + HeaderHeight + (row * RowHeight),
                W = 76f,
                H = RowHeight - 4f
            };
        }

        public static RectF RowValue(RectF panel, int row)
        {
            return new RectF
            {
                X = panel.X + 118f,
                Y = panel.Y + HeaderHeight + (row * RowHeight),
                W = panel.W - 118f - 96f,
                H = RowHeight - 4f
            };
        }

        public static bool ContainsPanel(RectF panel, float x, float y)
        {
            return panel.Contains(x, y);
        }
    }
}
