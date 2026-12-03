using System;
using System.Collections.Generic;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Stable overhead-visual order. Indices already shipped on main stay put
    /// (Crown Bars at 0, Bloom Nova at 15, Radial Bars at 20, Spectrogram Panel at 21).
    /// New entries are appended.
    /// </summary>
    public static class VisualCatalogContract
    {
        public readonly struct Entry
        {
            public readonly string TypeName;
            public readonly string DisplayName;

            public Entry(string typeName, string displayName)
            {
                TypeName = typeName;
                DisplayName = displayName;
            }
        }

        public static readonly Entry[] Entries =
        {
            new Entry("CrownBarsVisual", "Crown Bars"),
            new Entry("MultiRingSpectrumVisual", "Multi-Ring Spectrum"),
            new Entry("RippleTerrainVisual", "Ripple Terrain"),
            new Entry("DualHubWaveBridgeVisual", "Dual-Hub Wave Bridge"),
            new Entry("OrbitalParticleOrbVisual", "Orbital Particle Orb"),
            new Entry("JaggedNeonRibbonVisual", "Jagged Neon Ribbons"),
            new Entry("SpiralRibbonVisual", "Spiral Ribbons"),
            new Entry("TieredHaloVisual", "Tiered Halos"),
            new Entry("PulseStarburstVisual", "Pulse Starburst"),
            new Entry("SpectrogramCanopyVisual", "Spectrogram Canopy"),
            new Entry("PillarFieldVisual", "Pillar Field"),
            new Entry("SynthwaveCanopyVisual", "Synthwave Canopy"),
            new Entry("CircularWaveHaloVisual", "Circular Wave Halo"),
            new Entry("SphereWaveCageVisual", "Sphere Wave Cage"),
            new Entry("HardCutBurstVisual", "Hard-Cut Burst"),
            new Entry("BloomNovaVisual", "Bloom Nova"),
            new Entry("StemBandLayersVisual", "Stem Band Layers"),
            new Entry("FeedbackTrailVortexVisual", "Feedback Trail Vortex"),
            new Entry("ParticleCascadeCanopyVisual", "Particle Cascade Canopy"),
            new Entry("AuroraRibbonBloomVisual", "Aurora Ribbon Bloom"),
            new Entry("RadialBarsVisual", "Radial Bars"),
            new Entry("SpectrogramPanelVisual", "Spectrogram Panel"),
            new Entry("FilamentMeadowVisual", "Filament Meadow"),
            new Entry("CrimsonBranchVisual", "Crimson Branch"),
            new Entry("TendrilQuartetVisual", "Tendril Quartet"),
            new Entry("LumenTrailVisual", "Lumen Trail"),
            new Entry("WireTerrainVisual", "Wire Terrain"),
            new Entry("NeuralVeilVisual", "Neural Veil"),
            new Entry("TonandiGroveVisual", "Tónandi Grove")
        };

        public const int FilamentMeadow = 22;
        public const int CrimsonBranch = 23;
        public const int TendrilQuartet = 24;
        public const int LumenTrail = 25;
        public const int WireTerrain = 26;
        public const int NeuralVeil = 27;
        public const int TonandiGrove = 28;

        public static int Count => Entries.Length;

        public static string DisplayName(int index)
        {
            return Entries[index].DisplayName;
        }

        public static void Validate()
        {
            if (Entries.Length != 29)
            {
                throw new InvalidOperationException("catalog length " + Entries.Length + " != 29");
            }

            var seen = new HashSet<string>();
            for (int i = 0; i < Entries.Length; i++)
            {
                if (string.IsNullOrEmpty(Entries[i].DisplayName) || string.IsNullOrEmpty(Entries[i].TypeName))
                {
                    throw new InvalidOperationException("empty catalog entry at " + i);
                }

                if (!seen.Add(Entries[i].DisplayName))
                {
                    throw new InvalidOperationException("duplicate visual name " + Entries[i].DisplayName);
                }
            }

            Expect(Entries[0].DisplayName == "Crown Bars", "index 0");
            Expect(Entries[15].DisplayName == "Bloom Nova", "index 15");
            Expect(Entries[20].DisplayName == "Radial Bars", "index 20");
            Expect(Entries[21].DisplayName == "Spectrogram Panel", "index 21");
            Expect(Entries[FilamentMeadow].DisplayName == "Filament Meadow", "filament meadow");
            Expect(Entries[CrimsonBranch].DisplayName == "Crimson Branch", "crimson branch");
            Expect(Entries[TendrilQuartet].DisplayName == "Tendril Quartet", "tendril quartet");
            Expect(Entries[LumenTrail].DisplayName == "Lumen Trail", "lumen trail");
            Expect(Entries[WireTerrain].DisplayName == "Wire Terrain", "wire terrain");
            Expect(Entries[NeuralVeil].DisplayName == "Neural Veil", "neural veil");
            Expect(Entries[TonandiGrove].DisplayName == "Tónandi Grove", "grove");
        }

        internal static void Expect(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("catalog contract failed: " + message);
        }
    }
}
