using System;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Where spectrum bars sit on a detected floor, wall or table.
    /// Bars run along the longer side of the surface and grow out along its normal.
    /// </summary>
    public static class RoomSurfaceLayout
    {
        public const int MaxPlanes = 6;
        public const int MaxBars = 16;
        public const float MinBarWidth = 0.18f;

        /// <summary>How many bars fit on a surface this wide, between 4 and <see cref="MaxBars"/>.</summary>
        public static int BarCount(float widthMetres)
        {
            if (widthMetres < MinBarWidth) return 0;
            int count = (int)Math.Floor(widthMetres / MinBarWidth);
            if (count < 4) count = 4;
            if (count > MaxBars) count = MaxBars;
            if (count * MinBarWidth > widthMetres + 0.001f && count > 4) count--;
            return count;
        }

        /// <summary>Centre of bar <paramref name="index"/> along a surface of this width, origin at the middle.</summary>
        public static float BarCenter(int index, int count, float widthMetres)
        {
            if (count <= 0) return 0f;
            float span = widthMetres * 0.86f;
            float step = span / count;
            return -span * 0.5f + step * (index + 0.5f);
        }

        /// <summary>Bar height in metres from a band level, bass and a kick.</summary>
        public static float BarHeight(float band, float bass, bool beat)
        {
            float level = band < 0f ? 0f : band > 1f ? 1f : band;
            float low = bass < 0f ? 0f : bass > 1f ? 1f : bass;
            float height = 0.04f + level * 0.42f + low * 0.08f;
            if (beat) height += 0.06f;
            return height;
        }

        /// <summary>True when the surface is wide enough and tall enough to carry bars.</summary>
        public static bool Usable(float widthMetres, float heightMetres)
        {
            return widthMetres >= 0.35f && heightMetres >= 0.25f;
        }
    }
}
