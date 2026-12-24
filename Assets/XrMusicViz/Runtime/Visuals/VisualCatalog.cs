using XrMusicViz.Core;

namespace XrMusicViz.Visuals
{
    /// <summary>Ordered catalog. Names and order match <see cref="VisualCatalogContract"/>.</summary>
    public static class VisualCatalog
    {
        public static VisualBase[] CreateAll()
        {
            return new VisualBase[]
            {
                new CrownBarsVisual(),
                new MultiRingSpectrumVisual(),
                new RippleTerrainVisual(),
                new DualHubWaveBridgeVisual(),
                new OrbitalParticleOrbVisual(),
                new JaggedNeonRibbonVisual(),
                new SpiralRibbonVisual(),
                new TieredHaloVisual(),
                new PulseStarburstVisual(),
                new SpectrogramCanopyVisual(),
                new PillarFieldVisual(),
                new SynthwaveCanopyVisual(),
                new CircularWaveHaloVisual(),
                new SphereWaveCageVisual(),
                new HardCutBurstVisual(),
                new BloomNovaVisual(),
                new StemBandLayersVisual(),
                new FeedbackTrailVortexVisual(),
                new ParticleCascadeCanopyVisual(),
                new AuroraRibbonBloomVisual(),
                new RadialBarsVisual(),
                new SpectrogramPanelVisual(),
                new FilamentMeadowVisual(),
                new CrimsonBranchVisual(),
                new TendrilQuartetVisual(),
                new LumenTrailVisual(),
                new WireTerrainVisual(),
                new NeuralVeilVisual(),
                new TonandiGroveVisual(),
                new CrystalDropChandelierVisual(),
                new HelixLanternVisual(),
                new PendulumCrownVisual(),
                new ArcLatticeVisual(),
                new LotusCanopyVisual(),
                new CometHaloVisual(),
                new RainVeilVisual(),
                new KaleidoscopeFanVisual(),
                new GyroGimbalVisual(),
                new ConstellationMobileVisual(),
                new WaveCurtainVisual(),
                new ChromaFlowerVisual(),
                new SporeFlockVisual(),
                new LanternSchoolVisual(),
                new KiteSwarmVisual(),
                new FireflyDriftVisual(),
                new AuroraVeilVisual(),
                new SpiralGalaxyVisual(),
                new RipplePoolVisual(),
                new ResonanceOrbVisual(),
                new SilkWavesVisual(),
                new PortalRingsVisual(),
                new MandalaVisual(),
                new BeatFireworksVisual(),
                new SkylineEqualizerVisual(),
                new PhosphorScopeVisual(),
                new LaserHallVisual(),
                new FlowStormVisual(),
                new CrystalGardenVisual(),
                new HalftonePulseVisual(),
                new InkMarbleVisual(),
                new PhosphorChandelierVisual(),
                new RoomSurfaceVisual()
            };
        }
    }
}
