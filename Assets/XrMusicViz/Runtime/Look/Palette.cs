using System;
using UnityEngine;

namespace XrMusicViz.Look
{
    /// <summary>A named color ramp plus a background tone. Serializable so you can author palettes in the Inspector.</summary>
    [Serializable]
    public sealed class Palette
    {
        public string Name = "Custom";
        public Color Background = new Color(0.02f, 0.02f, 0.04f);
        public Color[] Stops = { Color.white };

        /// <summary>Samples the ramp at t in 0..1 (clamped), linearly between stops.</summary>
        public Color Sample(float t)
        {
            if (Stops == null || Stops.Length == 0) return Color.white;
            if (Stops.Length == 1) return Stops[0];

            float position = Mathf.Clamp01(t) * (Stops.Length - 1);
            int index = Mathf.FloorToInt(position);
            if (index >= Stops.Length - 1) return Stops[Stops.Length - 1];
            return Color.Lerp(Stops[index], Stops[index + 1], position - index);
        }

        /// <summary>Built-in looks. Okabe-Ito is the colour-blind-safe set.</summary>
        public static Palette[] Presets()
        {
            return new[]
            {
                new Palette
                {
                    Name = "Synthwave",
                    Background = new Color(0.03f, 0.00f, 0.08f),
                    // Sunset into neon. Orange sits first because a cyan-to-orange blend turns grey.
                    Stops = new[]
                    {
                        new Color(1.00f, 0.55f, 0.15f),
                        new Color(1.00f, 0.15f, 0.65f),
                        new Color(0.55f, 0.20f, 1.00f),
                        new Color(0.10f, 0.85f, 1.00f)
                    }
                },
                new Palette
                {
                    Name = "Ocean",
                    Background = new Color(0.00f, 0.02f, 0.05f),
                    Stops = new[]
                    {
                        new Color(0.05f, 0.20f, 0.60f),
                        new Color(0.00f, 0.75f, 0.75f),
                        new Color(0.60f, 1.00f, 0.95f),
                        new Color(0.95f, 1.00f, 1.00f)
                    }
                },
                new Palette
                {
                    Name = "Ember",
                    Background = new Color(0.05f, 0.01f, 0.00f),
                    Stops = new[]
                    {
                        new Color(0.55f, 0.04f, 0.00f),
                        new Color(1.00f, 0.42f, 0.00f),
                        new Color(1.00f, 0.80f, 0.20f),
                        new Color(1.00f, 0.98f, 0.90f)
                    }
                },
                new Palette
                {
                    Name = "Aurora",
                    Background = new Color(0.01f, 0.03f, 0.03f),
                    Stops = new[]
                    {
                        new Color(0.10f, 1.00f, 0.50f),
                        new Color(0.20f, 0.90f, 1.00f),
                        new Color(0.60f, 0.40f, 1.00f),
                        new Color(1.00f, 0.40f, 0.80f)
                    }
                },
                new Palette
                {
                    Name = "Okabe-Ito",
                    Background = new Color(0.02f, 0.02f, 0.02f),
                    Stops = new[]
                    {
                        new Color(0.90f, 0.62f, 0.00f),
                        new Color(0.34f, 0.71f, 0.91f),
                        new Color(0.00f, 0.62f, 0.45f),
                        new Color(0.94f, 0.89f, 0.26f),
                        new Color(0.00f, 0.45f, 0.70f),
                        new Color(0.83f, 0.37f, 0.00f),
                        new Color(0.80f, 0.47f, 0.65f)
                    }
                },
                new Palette
                {
                    Name = "Mono",
                    Background = new Color(0.00f, 0.00f, 0.00f),
                    Stops = new[]
                    {
                        new Color(0.15f, 0.15f, 0.15f),
                        new Color(0.50f, 0.50f, 0.50f),
                        new Color(0.95f, 0.95f, 0.95f)
                    }
                }
            };
        }
    }
}
