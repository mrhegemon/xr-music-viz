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
    /// Four flocks follow (41–44), then eight shader-drawn scenes (45–52).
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
            new Entry("FireflyDriftVisual", "Firefly Drift"),
            new Entry("AuroraVeilVisual", "Aurora Veil"),
            new Entry("SpiralGalaxyVisual", "Spiral Galaxy"),
            new Entry("RipplePoolVisual", "Ripple Pool"),
            new Entry("ResonanceOrbVisual", "Resonance Orb"),
            new Entry("SilkWavesVisual", "Silk Waves"),
            new Entry("PortalRingsVisual", "Portal Rings"),
            new Entry("MandalaVisual", "Mandala"),
            new Entry("BeatFireworksVisual", "Beat Fireworks"),
            new Entry("SkylineEqualizerVisual", "Skyline Equalizer"),
            new Entry("PhosphorScopeVisual", "Phosphor Scope"),
            new Entry("LaserHallVisual", "Laser Hall"),
            new Entry("FlowStormVisual", "Flow Storm"),
            new Entry("CrystalGardenVisual", "Crystal Garden"),
            new Entry("HalftonePulseVisual", "Halftone Pulse"),
            new Entry("InkMarbleVisual", "Ink Marble"),
            new Entry("PhosphorChandelierVisual", "Phosphor Chandelier"),
            new Entry("RoomSurfaceVisual", "Room Surfaces"),
            new Entry("RotatingCorridorVisual", "Rotating Corridor"),
            new Entry("MorphWireVisual", "Morph Wire"),
            new Entry("FlowWarpVisual", "Flow Warp"),
            new Entry("ElectricStarVisual", "Electric Star"),
            new Entry("CosmicGateVisual", "Cosmic Gate"),
            new Entry("TeslaMagiVisual", "Tesla Magi"),
            new Entry("LightEqVisual", "Light EQ"),
            new Entry("FlashlightsVisual", "Flashlights"),
            new Entry("AestrethraVisual", "Aestrethra"),
            new Entry("MandelbulbVisual", "Mandelbulb"),
            new Entry("MandelboxVisual", "Mandelbox"),
            new Entry("JuliaOrbVisual", "Julia Orb"),
            new Entry("PulsarRidgeVisual", "Pulsar Ridge"),
            new Entry("MobiusRidgeVisual", "Mobius Ridge"),
            new Entry("VinylGroovesVisual", "Vinyl Grooves"),
            new Entry("RadarSweepVisual", "Radar Sweep"),
            new Entry("SpectralTotemVisual", "Spectral Totem"),
            new Entry("WaveDucksVisual", "Wave Ducks")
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

        public const int AuroraVeil = 45;
        public const int SpiralGalaxy = 46;
        public const int RipplePool = 47;
        public const int ResonanceOrb = 48;
        public const int SilkWaves = 49;
        public const int PortalRings = 50;
        public const int Mandala = 51;
        public const int BeatFireworks = 52;

        public const int SkylineEqualizer = 53;
        public const int PhosphorScope = 54;
        public const int LaserHall = 55;
        public const int FlowStorm = 56;
        public const int CrystalGarden = 57;
        public const int HalftonePulse = 58;
        public const int InkMarble = 59;
        public const int PhosphorChandelier = 60;
        public const int RoomSurfaces = 61;
        public const int RotatingCorridor = 62;
        public const int MorphWire = 63;
        public const int FlowWarp = 64;
        public const int ElectricStar = 65;
        public const int CosmicGate = 66;
        public const int TeslaMagi = 67;
        public const int LightEq = 68;
        public const int Flashlights = 69;
        public const int Aestrethra = 70;
        public const int Mandelbulb = 71;
        public const int Mandelbox = 72;
        public const int JuliaOrb = 73;
        public const int PulsarRidge = 74;
        public const int MobiusRidge = 75;
        public const int VinylGrooves = 76;
        public const int RadarSweep = 77;
        public const int SpectralTotem = 78;
        public const int WaveDucks = 79;

        public static int Count => Entries.Length;

        public static string DisplayName(int index)
        {
            return Entries[index].DisplayName;
        }

        public static void Validate()
        {
            if (Entries.Length != WaveDucks + 1)
            {
                throw new InvalidOperationException("catalog length " + Entries.Length + " != " + (WaveDucks + 1));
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
            Expect(Entries[AuroraVeil].DisplayName == "Aurora Veil", "aurora veil");
            Expect(Entries[SpiralGalaxy].DisplayName == "Spiral Galaxy", "spiral galaxy");
            Expect(Entries[RipplePool].DisplayName == "Ripple Pool", "ripple pool");
            Expect(Entries[ResonanceOrb].DisplayName == "Resonance Orb", "resonance orb");
            Expect(Entries[SilkWaves].DisplayName == "Silk Waves", "silk waves");
            Expect(Entries[PortalRings].DisplayName == "Portal Rings", "portal rings");
            Expect(Entries[Mandala].DisplayName == "Mandala", "mandala");
            Expect(Entries[BeatFireworks].DisplayName == "Beat Fireworks", "beat fireworks");
            Expect(Entries[SkylineEqualizer].DisplayName == "Skyline Equalizer", "skyline equalizer");
            Expect(Entries[PhosphorScope].DisplayName == "Phosphor Scope", "phosphor scope");
            Expect(Entries[LaserHall].DisplayName == "Laser Hall", "laser hall");
            Expect(Entries[FlowStorm].DisplayName == "Flow Storm", "flow storm");
            Expect(Entries[CrystalGarden].DisplayName == "Crystal Garden", "crystal garden");
            Expect(Entries[HalftonePulse].DisplayName == "Halftone Pulse", "halftone pulse");
            Expect(Entries[InkMarble].DisplayName == "Ink Marble", "ink marble");
            Expect(Entries[PhosphorChandelier].DisplayName == "Phosphor Chandelier", "phosphor chandelier");
            Expect(Entries[RoomSurfaces].DisplayName == "Room Surfaces", "room surfaces");
            Expect(Entries[RotatingCorridor].DisplayName == "Rotating Corridor", "rotating corridor");
            Expect(Entries[MorphWire].DisplayName == "Morph Wire", "morph wire");
            Expect(Entries[FlowWarp].DisplayName == "Flow Warp", "flow warp");
            Expect(Entries[ElectricStar].DisplayName == "Electric Star", "electric star");
            Expect(Entries[CosmicGate].DisplayName == "Cosmic Gate", "cosmic gate");
            Expect(Entries[TeslaMagi].DisplayName == "Tesla Magi", "tesla magi");
            Expect(Entries[LightEq].DisplayName == "Light EQ", "light eq");
            Expect(Entries[Flashlights].DisplayName == "Flashlights", "flashlights");
            Expect(Entries[Aestrethra].DisplayName == "Aestrethra", "aestrethra");
            Expect(Entries[Mandelbulb].DisplayName == "Mandelbulb", "mandelbulb");
            Expect(Entries[Mandelbox].DisplayName == "Mandelbox", "mandelbox");
            Expect(Entries[JuliaOrb].DisplayName == "Julia Orb", "julia orb");
            Expect(Entries[PulsarRidge].DisplayName == "Pulsar Ridge", "pulsar ridge");
            Expect(Entries[MobiusRidge].DisplayName == "Mobius Ridge", "mobius ridge");
            Expect(Entries[VinylGrooves].DisplayName == "Vinyl Grooves", "vinyl grooves");
            Expect(Entries[RadarSweep].DisplayName == "Radar Sweep", "radar sweep");
            Expect(Entries[SpectralTotem].DisplayName == "Spectral Totem", "spectral totem");
            Expect(Entries[WaveDucks].DisplayName == "Wave Ducks", "wave ducks");
            Expect(WaveDucks == Entries.Length - 1, "wave ducks is last");
        }

        internal static void Expect(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("catalog contract failed: " + message);
        }
    }
}
