using XrMusicViz.Core;

namespace XrMusicViz.Visuals
{
    /// <summary>Ordered chandelier catalog. Names must match <see cref="VisualCatalogContract"/>.</summary>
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
                new RadialBarsVisual(),
                new SpectrogramPanelVisual()
            };
        }
    }
}
