using System;
using System.Collections.Generic;

namespace XrMusicViz.Core
{
    /// <summary>
    /// One catalog for both sets.
    /// Indices 0–28 are the order shipped on main: Crown Bars at 0, Bloom Nova at 15,
    /// Radial Bars at 20, Spectrogram Panel at 21, Tónandi creatures at 22–28.
    /// The twelve expansion chandeliers stay in their original order and follow the grove
    /// (29–40). They cannot also occupy 20–31: those slots are the shipped legacy pair and
    /// the Tónandi set. Relative order inside each set is unchanged.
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
            new Entry("TonandiGroveVisual", "Tónandi Grove"),
            new Entry("CrystalDropChandelierVisual", "Crystal Drops"),
            new Entry("HelixLanternVisual", "Helix Lanterns"),
            new Entry("PendulumCrownVisual", "Pendulum Crown"),
            new Entry("ArcLatticeVisual", "Arc Lattice"),
            new Entry("LotusCanopyVisual", "Lotus Canopy"),
            new Entry("CometHaloVisual", "Comet Halo"),
            new Entry("RainVeilVisual", "Rain Veil"),
            new Entry("KaleidoscopeFanVisual", "Kaleidoscope Fan"),
            new Entry("GyroGimbalVisual", "Gyro Gimbal"),
            new Entry("ConstellationMobileVisual", "Constellation Mobile"),
            new Entry("WaveCurtainVisual", "Wave Curtain"),
            new Entry("ChromaFlowerVisual", "Chroma Flower"),
            new Entry("SporeFlockVisual", "Spore Flock"),
            new Entry("LanternSchoolVisual", "Lantern School"),
            new Entry("KiteSwarmVisual", "Kite Swarm"),
            new Entry("FireflyDriftVisual", "Firefly Drift")
        };

        public const int FilamentMeadow = 22;
        public const int CrimsonBranch = 23;
        public const int TendrilQuartet = 24;
        public const int LumenTrail = 25;
        public const int WireTerrain = 26;
        public const int NeuralVeil = 27;
        public const int TonandiGrove = 28;

        public const int CrystalDrops = 29;
        public const int HelixLanterns = 30;
        public const int PendulumCrown = 31;
        public const int ArcLattice = 32;
        public const int LotusCanopy = 33;
        public const int CometHalo = 34;
        public const int RainVeil = 35;
        public const int KaleidoscopeFan = 36;
        public const int GyroGimbal = 37;
        public const int ConstellationMobile = 38;
        public const int WaveCurtain = 39;
        public const int ChromaFlower = 40;
        public const int SporeFlock = 41;
        public const int LanternSchool = 42;
        public const int KiteSwarm = 43;
        public const int FireflyDrift = 44;

        public static int Count => Entries.Length;

        public static string DisplayName(int index)
        {
            return Entries[index].DisplayName;
        }

        public static void Validate()
        {
            if (Entries.Length != 45)
            {
                throw new InvalidOperationException("catalog length " + Entries.Length + " != 45");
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
            Expect(Entries[19].DisplayName == "Aurora Ribbon Bloom", "index 19");
            Expect(Entries[20].DisplayName == "Radial Bars", "index 20");
            Expect(Entries[21].DisplayName == "Spectrogram Panel", "index 21");
            Expect(Entries[FilamentMeadow].DisplayName == "Filament Meadow", "filament meadow");
            Expect(Entries[CrimsonBranch].DisplayName == "Crimson Branch", "crimson branch");
            Expect(Entries[TendrilQuartet].DisplayName == "Tendril Quartet", "tendril quartet");
            Expect(Entries[LumenTrail].DisplayName == "Lumen Trail", "lumen trail");
            Expect(Entries[WireTerrain].DisplayName == "Wire Terrain", "wire terrain");
            Expect(Entries[NeuralVeil].DisplayName == "Neural Veil", "neural veil");
            Expect(Entries[TonandiGrove].DisplayName == "Tónandi Grove", "grove");
            Expect(Entries[CrystalDrops].DisplayName == "Crystal Drops", "crystal drops");
            Expect(Entries[HelixLanterns].DisplayName == "Helix Lanterns", "helix");
            Expect(Entries[PendulumCrown].DisplayName == "Pendulum Crown", "pendulum");
            Expect(Entries[ArcLattice].DisplayName == "Arc Lattice", "arc");
            Expect(Entries[LotusCanopy].DisplayName == "Lotus Canopy", "lotus");
            Expect(Entries[CometHalo].DisplayName == "Comet Halo", "comet");
            Expect(Entries[RainVeil].DisplayName == "Rain Veil", "rain");
            Expect(Entries[KaleidoscopeFan].DisplayName == "Kaleidoscope Fan", "fan");
            Expect(Entries[GyroGimbal].DisplayName == "Gyro Gimbal", "gyro");
            Expect(Entries[ConstellationMobile].DisplayName == "Constellation Mobile", "constellation");
            Expect(Entries[WaveCurtain].DisplayName == "Wave Curtain", "curtain");
            Expect(Entries[ChromaFlower].DisplayName == "Chroma Flower", "flower");
            Expect(Entries[SporeFlock].DisplayName == "Spore Flock", "spore flock");
            Expect(Entries[LanternSchool].DisplayName == "Lantern School", "lantern school");
            Expect(Entries[KiteSwarm].DisplayName == "Kite Swarm", "kite swarm");
            Expect(Entries[FireflyDrift].DisplayName == "Firefly Drift", "firefly drift");
            Expect(FireflyDrift == Entries.Length - 1, "firefly drift is last");
        }

        internal static void Expect(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("catalog contract failed: " + message);
        }
    }
}
