using System;

namespace XrMusicViz.Core
{
    /// <summary>Engine-free checks that each Tónandi creature moves with a fake spectrum and a fake hand.</summary>
    public static class TonandiSimChecks
    {
        public static void Run()
        {
            AudioFeatures quiet = Tone(0.05f, 0.05f, 0.05f, false);
            AudioFeatures loud = Tone(0.92f, 0.88f, 0.90f, true);
            CheckMeadow(quiet, loud);
            CheckBranch(quiet, loud);
            CheckQuartet(quiet, loud);
            CheckTrail(quiet, loud);
            CheckWire(quiet, loud);
            CheckVeil(quiet, loud);
            CheckScale();
        }

        static void CheckScale()
        {
            Expect(XrDeviceBudget.MeadowColumns * XrDeviceBudget.MeadowRows >= 500, "meadow density");
            Expect(XrDeviceBudget.MeadowExtentX >= 5f, "meadow width");
            Expect(XrDeviceBudget.WireWidth * XrDeviceBudget.WireHeight >= 1000, "wire density");
            Expect(XrDeviceBudget.WireExtentX >= 5f, "wire width");
            Expect(XrDeviceBudget.QuartetTendrils >= 24, "quartet tendrils");
            Expect(XrDeviceBudget.BranchScale >= 1.8f, "branch scale");
            Expect(XrDeviceBudget.TrailCapacity >= 160, "trail length");
            Expect(XrDeviceBudget.GroveRendererCeiling <= 100, "grove draw ceiling");
            Expect(TonandiGroveLayout.SpanX() >= 8f, "grove span " + TonandiGroveLayout.SpanX());
        }

        static void CheckMeadow(AudioFeatures quiet, AudioFeatures loud)
        {
            var sim = new FilamentMeadowSim();
            sim.Tick(quiet, default, default, 0.05f);
            float low = sim.SpectrumResponse;
            Expect(sim.HandResponse < 0.001f, "meadow idle hand");
            sim.Tick(loud, default, default, 0.05f);
            Expect(sim.SpectrumResponse > low + 0.25f, "meadow spectrum " + sim.SpectrumResponse);
            sim.Tick(loud, CreatureHand.At(0.02f, -0.2f, 0.02f), default, 0.05f);
            Expect(sim.HandResponse > 0.12f, "meadow hand " + sim.HandResponse);
        }

        static void CheckBranch(AudioFeatures quiet, AudioFeatures loud)
        {
            var sim = new CrimsonBranchSim();
            sim.Tick(quiet, default, default, 0.05f);
            float low = sim.SpectrumResponse;
            float quietRing = sim.RingRadius;
            Expect(sim.HandResponse < 0.001f, "branch idle hand");
            sim.Tick(loud, default, default, 0.05f);
            Expect(sim.SpectrumResponse > low + 0.08f, "branch spectrum " + sim.SpectrumResponse);
            Expect(sim.RingRadius > quietRing, "branch beat ring");
            float jx = sim.JointsPos[3];
            float jy = sim.JointsPos[4];
            float jz = sim.JointsPos[5];
            sim.Tick(loud, CreatureHand.At(jx + 0.05f, jy + 0.2f, jz + 0.7f), default, 0.05f);
            Expect(sim.HandResponse > 0.05f, "branch hand " + sim.HandResponse);
        }

        static void CheckQuartet(AudioFeatures quiet, AudioFeatures loud)
        {
            var sim = new TendrilQuartetSim();
            sim.Tick(quiet, default, default, 0.05f);
            float low = sim.SpectrumResponse;
            Expect(sim.HandResponse < 0.001f, "quartet idle hand");
            sim.Tick(loud, default, default, 0.05f);
            Expect(sim.SpectrumResponse > low + 0.2f, "quartet spectrum " + sim.SpectrumResponse);
            Expect(sim.GroupEnergy[3] > sim.GroupEnergy[0] * 0.5f, "quartet treble group");
            var hand = CreatureHand.At(
                TendrilQuartetSim.CenterX[0] + 0.35f,
                TendrilQuartetSim.CenterY[0],
                TendrilQuartetSim.CenterZ[0]);
            sim.Tick(loud, hand, default, 0.05f);
            Expect(sim.HandResponse > 0.15f, "quartet hand " + sim.HandResponse);
        }

        static void CheckTrail(AudioFeatures quiet, AudioFeatures loud)
        {
            var sim = new LumenTrailSim();
            sim.Tick(quiet, default, default, 0.05f);
            float low = sim.SpectrumResponse;
            Expect(sim.HandResponse == 0f, "trail idle hand");
            sim.Tick(loud, default, default, 0.05f);
            Expect(sim.SpectrumResponse > low + 0.04f, "trail width " + sim.SpectrumResponse);
            Expect(sim.Count == 0, "trail does not draw without a pinch");
            sim.Tick(loud, CreatureHand.At(-0.4f, -0.25f, 0.1f), default, 0.05f);
            sim.Tick(loud, CreatureHand.At(0.35f, -0.2f, -0.15f), default, 0.05f);
            Expect(sim.Count >= 2, "trail stroke " + sim.Count);
            Expect(Math.Abs(sim.HeadX - 0.35f) < 0.001f, "trail head follows the hand");
        }

        static void CheckWire(AudioFeatures quiet, AudioFeatures loud)
        {
            var sim = new WireTerrainSim();
            sim.Tick(quiet, default, default, 0.05f);
            float low = sim.SpectrumResponse;
            Expect(sim.HandResponse < 0.001f, "wire idle hand");
            sim.Tick(loud, default, default, 0.05f);
            Expect(sim.SpectrumResponse > low + 0.2f, "wire spectrum " + sim.SpectrumResponse);
            sim.Tick(loud, CreatureHand.At(0f, -0.3f, 0f), default, 0.05f);
            Expect(sim.HandResponse > 0.3f, "wire pinch " + sim.HandResponse);
            int cx = WireTerrainSim.Width / 2;
            int cz = WireTerrainSim.Height / 2;
            float center = sim.Positions[(cz * WireTerrainSim.Width + cx) * 3 + 1];
            var hover = new WireTerrainSim();
            hover.Tick(loud, CreatureHand.At(0f, -0.3f, 0f, pinch: false, strength: 0.35f), default, 0.05f);
            Expect(sim.HandResponse > hover.HandResponse, "pinch lifts more than a push");
            Expect(center > -0.4f, "wire center rose");
        }

        static void CheckVeil(AudioFeatures quiet, AudioFeatures loud)
        {
            var sim = new NeuralVeilSim();
            sim.Tick(quiet, default, default, 0.05f);
            float low = sim.SpectrumResponse;
            Expect(sim.HandResponse < 0.001f, "veil idle hand");
            sim.Tick(loud, default, default, 0.05f);
            Expect(sim.SpectrumResponse > low + 0.2f, "veil treble " + sim.SpectrumResponse);
            Expect(sim.Uniforms[0].Values[2] > 0.9f, "veil kick swell " + sim.Uniforms[0].Values[2]);
            float rest = sim.CenterX;
            sim.Tick(loud, CreatureHand.At(0.45f, -0.1f, 0.05f), default, 0.05f);
            Expect(sim.Uniforms[0].Values[2] < 0.9f, "veil kick swell is not raised again at once " + sim.Uniforms[0].Values[2]);
            Expect(sim.HandResponse > 0.12f, "veil hand " + sim.HandResponse);
            Expect(sim.CenterX > rest + 0.05f, "veil membrane moved toward the hand");
        }

        static AudioFeatures Tone(float bass, float mid, float treble, bool beat)
        {
            var features = new AudioFeatures(48, 128);
            for (int i = 0; i < features.BandCount; i++)
            {
                float t = i / (float)(features.BandCount - 1);
                float level = t < 0.34f ? bass : t < 0.67f ? mid : treble;
                features.Bands[i] = level;
                features.Peaks[i] = level;
                features.BandBeats[i] = beat && i % 11 == 0;
            }

            for (int i = 0; i < features.Waveform.Length; i++)
            {
                features.Waveform[i] = (float)Math.Sin(i * 0.21) * (0.2f + bass);
            }

            features.Bass = bass;
            features.Mid = mid;
            features.Treble = treble;
            features.Loudness = (bass + mid + treble) / 3f;
            features.Rms = features.Loudness;
            features.Centroid = treble;
            features.Flux = beat ? 0.8f : 0.08f;
            features.Beat = beat;
            features.MidBeat = beat;
            features.TrebleBeat = beat;
            features.BeatStrength = beat ? 1f : 0f;
            features.Pulse = beat ? 1f : 0.04f;
            features.Time = 1f;
            return features;
        }

        static void Expect(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("tonandi sim check failed: " + message);
        }
    }
}
