using System;
using System.Collections.Generic;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Stable visual order. Indices 0–19 stay put so existing captures and the PlayMode smoke test
    /// (Bloom Nova at 15) keep working. New chandeliers are inserted before the legacy pair.
    /// </summary>
    public static class VisualCatalogContract
    {
        public static readonly string[] OrderedNames =
        {
            "Crown Bars",
            "Multi-Ring Spectrum",
            "Ripple Terrain",
            "Dual-Hub Wave Bridge",
            "Orbital Particle Orb",
            "Jagged Neon Ribbons",
            "Spiral Ribbons",
            "Tiered Halos",
            "Pulse Starburst",
            "Spectrogram Canopy",
            "Pillar Field",
            "Synthwave Canopy",
            "Circular Wave Halo",
            "Sphere Wave Cage",
            "Hard-Cut Burst",
            "Bloom Nova",
            "Stem Band Layers",
            "Feedback Trail Vortex",
            "Particle Cascade Canopy",
            "Aurora Ribbon Bloom",
            "Crystal Drops",
            "Helix Lanterns",
            "Pendulum Crown",
            "Arc Lattice",
            "Lotus Canopy",
            "Comet Halo",
            "Rain Veil",
            "Kaleidoscope Fan",
            "Gyro Gimbal",
            "Constellation Mobile",
            "Wave Curtain",
            "Chroma Flower",
            "Radial Bars",
            "Spectrogram Panel"
        };

        public static void Validate()
        {
            if (OrderedNames.Length < 22)
            {
                throw new InvalidOperationException("catalog shrank below the pre-expansion set");
            }

            var seen = new HashSet<string>();
            for (int i = 0; i < OrderedNames.Length; i++)
            {
                string name = OrderedNames[i];
                if (string.IsNullOrEmpty(name))
                {
                    throw new InvalidOperationException("empty visual name at " + i);
                }

                if (!seen.Add(name))
                {
                    throw new InvalidOperationException("duplicate visual name " + name);
                }
            }

            Expect(OrderedNames[0] == "Crown Bars", "index 0");
            Expect(OrderedNames[15] == "Bloom Nova", "index 15");
            Expect(OrderedNames[19] == "Aurora Ribbon Bloom", "index 19");
            Expect(OrderedNames[20] == "Crystal Drops", "expansion start");
            Expect(OrderedNames[OrderedNames.Length - 2] == "Radial Bars", "legacy radial");
            Expect(OrderedNames[OrderedNames.Length - 1] == "Spectrogram Panel", "legacy panel");
        }

        static void Expect(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("catalog contract failed: " + message);
        }
    }
}
