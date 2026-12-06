using System.IO;
using NUnit.Framework;
using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;
using XrMusicViz.Visuals;

namespace XrMusicViz.Tests
{
    /// <summary>
    /// Each Tónandi creature must move when the spectrum changes and when a hand point is supplied.
    /// Geometry is read back from the renderers so a stubbed scalar cannot pass on its own.
    /// </summary>
    public sealed class TonandiCreatureTests
    {
        [Test]
        public void Catalog_KeepsExistingIndicesAndAppendsTheSixNames()
        {
            VisualCatalogContract.Validate();
            string source = File.ReadAllText(Path.Combine(Application.dataPath, "XrMusicViz/Runtime/App/MusicVizApp.cs"));
            VisualCatalogChecks.ValidateAppSource(source);

            Assert.That(VisualCatalogContract.DisplayName(0), Is.EqualTo("Crown Bars"));
            Assert.That(VisualCatalogContract.DisplayName(15), Is.EqualTo("Bloom Nova"));
            Assert.That(VisualCatalogContract.DisplayName(20), Is.EqualTo("Radial Bars"));
            Assert.That(VisualCatalogContract.DisplayName(21), Is.EqualTo("Spectrogram Panel"));
            Assert.That(new FilamentMeadowVisual().Name, Is.EqualTo("Filament Meadow"));
            Assert.That(new CrimsonBranchVisual().Name, Is.EqualTo("Crimson Branch"));
            Assert.That(new TendrilQuartetVisual().Name, Is.EqualTo("Tendril Quartet"));
            Assert.That(new LumenTrailVisual().Name, Is.EqualTo("Lumen Trail"));
            Assert.That(new WireTerrainVisual().Name, Is.EqualTo("Wire Terrain"));
            Assert.That(new NeuralVeilVisual().Name, Is.EqualTo("Neural Veil"));
            Assert.That(new TonandiGroveVisual().Name, Is.EqualTo("Tónandi Grove"));
            Assert.That(new SporeFlockVisual().Name, Is.EqualTo("Spore Flock"));
            Assert.That(new LanternSchoolVisual().Name, Is.EqualTo("Lantern School"));
            Assert.That(new KiteSwarmVisual().Name, Is.EqualTo("Kite Swarm"));
            Assert.That(new FireflyDriftVisual().Name, Is.EqualTo("Firefly Drift"));
            Assert.That(VisualCatalogContract.SporeFlock, Is.EqualTo(41));
            Assert.That(VisualCatalogContract.FireflyDrift, Is.EqualTo(44));
            Assert.That(VisualCatalogContract.FilamentMeadow, Is.EqualTo(22));
            Assert.That(VisualCatalogContract.NeuralVeil, Is.EqualTo(27));
            Assert.That(VisualCatalogContract.TonandiGrove, Is.EqualTo(28));
        }

        [Test]
        public void Sims_UpdateFromAFakeSpectrumAndAFakeHand()
        {
            Assert.DoesNotThrow(TonandiSimChecks.Run);
        }

        [Test]
        public void FilamentMeadow_GrowsWithBassAndPartsForAHand()
        {
            var visual = new FilamentMeadowVisual();
            Transform root = Build(visual);
            Palette palette = Palette.Presets()[0];
            visual.Tick(Tone(0.05f, 0.05f, 0.05f, false), palette, 0.05f);
            float low = visual.SpectrumResponse;
            Assert.That(visual.HandResponse, Is.LessThan(0.001f));
            visual.Tick(Tone(0.92f, 0.88f, 0.9f, true), palette, 0.05f);
            Assert.That(visual.SpectrumResponse, Is.GreaterThan(low + 0.25f));
            Assert.That(visual.RibbonVertices, Is.GreaterThan(2000));
            Assert.That(visual.BladeTip(40).y, Is.LessThan(-0.4f));
            visual.SetHandPoints(Pinch(0.02f, -0.2f, 0.02f), default);
            visual.Tick(Tone(0.92f, 0.88f, 0.9f, true), palette, 0.05f);
            Assert.That(visual.HandResponse, Is.GreaterThan(0.12f));
            Cleanup(visual, root);
        }

        [Test]
        public void CrimsonBranch_LengthensWithMidsAndBendsTowardAHand()
        {
            var visual = new CrimsonBranchVisual();
            Transform root = Build(visual);
            Palette palette = Palette.Presets()[0];
            visual.Tick(Tone(0.05f, 0.05f, 0.05f, false), palette, 0.05f);
            float low = visual.SpectrumResponse;
            float quietRing = visual.RingRadius;
            visual.Tick(Tone(0.92f, 0.88f, 0.9f, true), palette, 0.05f);
            Assert.That(visual.SpectrumResponse, Is.GreaterThan(low + 0.08f));
            Assert.That(visual.RingRadius, Is.GreaterThan(quietRing));
            Assert.That(root.Find("Ground Ring").GetComponent<LineRenderer>().positionCount, Is.EqualTo(CrimsonBranchSim.RingPoints));
            // Aim at the first joint, as the core check does: the branch grew since the fixed point was chosen.
            Vector3 joint = visual.Joint(1);
            visual.SetHandPoints(Pinch(joint.x + 0.05f, joint.y + 0.2f, joint.z + 0.7f), default);
            visual.Tick(Tone(0.92f, 0.88f, 0.9f, true), palette, 0.05f);
            Assert.That(visual.HandResponse, Is.GreaterThan(0.05f));
            Cleanup(visual, root);
        }

        [Test]
        public void TendrilQuartet_EachClusterReachesAndTheNearestFollowsAHand()
        {
            var visual = new TendrilQuartetVisual();
            Transform root = Build(visual);
            Palette palette = Palette.Presets()[0];
            visual.Tick(Tone(0.05f, 0.05f, 0.05f, false), palette, 0.05f);
            float low = visual.SpectrumResponse;
            visual.Tick(Tone(0.92f, 0.88f, 0.9f, true), palette, 0.05f);
            Assert.That(visual.SpectrumResponse, Is.GreaterThan(low + 0.2f));
            Vector3 tip = visual.TendrilTip(0, 0);
            Assert.That(tip.magnitude, Is.GreaterThan(0.8f));
            visual.SetHandPoints(Pinch(
                TendrilQuartetSim.CenterX[0] + 0.35f,
                TendrilQuartetSim.CenterY[0],
                TendrilQuartetSim.CenterZ[0]), default);
            visual.Tick(Tone(0.92f, 0.88f, 0.9f, true), palette, 0.05f);
            Assert.That(visual.HandResponse, Is.GreaterThan(0.15f));
            Cleanup(visual, root);
        }

        [Test]
        public void LumenTrail_ThickensWithRmsAndDrawsAPinchStroke()
        {
            var visual = new LumenTrailVisual();
            Transform root = Build(visual);
            Palette palette = Palette.Presets()[0];
            visual.Tick(Tone(0.05f, 0.05f, 0.05f, false), palette, 0.05f);
            float low = visual.SpectrumResponse;
            Assert.That(visual.StrokeCount, Is.EqualTo(0));
            visual.Tick(Tone(0.92f, 0.88f, 0.9f, true), palette, 0.05f);
            Assert.That(visual.SpectrumResponse, Is.GreaterThan(low + 0.04f));
            Assert.That(visual.StrokeCount, Is.EqualTo(0));
            visual.SetHandPoints(Pinch(-0.4f, -0.25f, 0.1f), default);
            visual.Tick(Tone(0.92f, 0.88f, 0.9f, true), palette, 0.05f);
            visual.SetHandPoints(Pinch(0.35f, -0.2f, -0.15f), default);
            visual.Tick(Tone(0.92f, 0.88f, 0.9f, true), palette, 0.05f);
            Assert.That(visual.StrokeCount, Is.GreaterThanOrEqualTo(2));
            Assert.That(visual.HeadLocal.x, Is.EqualTo(0.35f).Within(0.001f));
            LineRenderer stroke = root.Find("Stroke").GetComponent<LineRenderer>();
            Assert.That(stroke.enabled, Is.True);
            Assert.That(stroke.positionCount, Is.GreaterThanOrEqualTo(2));
            Cleanup(visual, root);
        }

        [Test]
        public void WireTerrain_RisesWithTheSpectrumAndPinchLiftsMoreThanAPush()
        {
            var visual = new WireTerrainVisual();
            Transform root = Build(visual);
            Palette palette = Palette.Presets()[0];
            AudioFeatures loud = Tone(0.92f, 0.88f, 0.9f, true);
            visual.Tick(Tone(0.05f, 0.05f, 0.05f, false), palette, 0.05f);
            float low = visual.SpectrumResponse;
            visual.Tick(loud, palette, 0.05f);
            Assert.That(visual.SpectrumResponse, Is.GreaterThan(low + 0.2f));
            int cx = WireTerrainSim.Width / 2;
            int cz = WireTerrainSim.Height / 2;
            float audioOnly = visual.VertexHeight(cx, cz);
            visual.SetHandPoints(new VisualHandPoint
            {
                Active = true,
                LocalPosition = new Vector3(0f, -0.3f, 0f),
                Pinching = false,
                Strength = 0.35f
            }, default);
            visual.Tick(loud, palette, 0.05f);
            float pushed = visual.VertexHeight(cx, cz);
            visual.SetHandPoints(Pinch(0f, -0.3f, 0f), default);
            visual.Tick(loud, palette, 0.05f);
            float pinched = visual.VertexHeight(cx, cz);
            Assert.That(pushed, Is.GreaterThan(audioOnly));
            Assert.That(pinched, Is.GreaterThan(pushed));
            Assert.That(visual.HandResponse, Is.GreaterThan(0.3f));
            Cleanup(visual, root);
        }

        [Test]
        public void NeuralVeil_ExtendsWithTrebleAndLeansTowardAHand()
        {
            var visual = new NeuralVeilVisual();
            Transform root = Build(visual);
            Palette palette = Palette.Presets()[0];
            visual.Tick(Tone(0.05f, 0.05f, 0.05f, false), palette, 0.05f);
            float low = visual.SpectrumResponse;
            visual.Tick(Tone(0.92f, 0.88f, 0.9f, true), palette, 0.05f);
            Assert.That(visual.SpectrumResponse, Is.GreaterThan(low + 0.2f));
            float restX = visual.CenterLocal.x;
            Assert.That(visual.FilamentSpan(), Is.GreaterThan(0.8f));
            visual.SetHandPoints(Pinch(0.45f, -0.1f, 0.05f), default);
            visual.Tick(Tone(0.92f, 0.88f, 0.9f, true), palette, 0.05f);
            Assert.That(visual.HandResponse, Is.GreaterThan(0.12f));
            Assert.That(visual.CenterLocal.x, Is.GreaterThan(restX + 0.05f));
            Cleanup(visual, root);
        }

        [Test]
        public void TonandiGrove_FillsTheVolumeInsideTheDrawBudget()
        {
            var visual = new TonandiGroveVisual();
            Transform root = Build(visual);
            Palette palette = Palette.Presets()[0];
            AudioFeatures loud = Tone(0.92f, 0.88f, 0.9f, true);
            visual.Tick(loud, palette, 0.05f);
            int renderers = root.GetComponentsInChildren<Renderer>(true).Length;
            Assert.That(renderers, Is.GreaterThan(20));
            Assert.That(renderers, Is.LessThan(XrDeviceBudget.GroveRendererCeiling));
            Assert.That(TonandiGroveLayout.SpanX(), Is.GreaterThan(8f));
            visual.SetHandPoints(Pinch(
                TonandiGroveLayout.X[TonandiGroveLayout.Meadow],
                TonandiGroveLayout.Y[TonandiGroveLayout.Meadow] - 0.2f,
                TonandiGroveLayout.Z[TonandiGroveLayout.Meadow]), default);
            visual.Tick(loud, palette, 0.05f);
            Assert.That(visual.Meadow.HandResponse, Is.GreaterThan(0.12f));
            Assert.That(visual.SpectrumResponse, Is.GreaterThan(0.2f));
            Cleanup(visual, root);
        }

        [Test]
        public void Flocks_SpeedUpWithBassAndAnswerAHand()
        {
            Assert.DoesNotThrow(FlockChecks.Run);
            var visual = new SporeFlockVisual();
            Transform root = Build(visual);
            Palette palette = Palette.Presets()[0];
            for (int i = 0; i < 20; i++) visual.Tick(Tone(0.05f, 0.05f, 0.05f, false), palette, 0.05f);
            float low = visual.SpectrumResponse;
            for (int i = 0; i < 20; i++) visual.Tick(Tone(0.92f, 0.84f, 0.7f, false), palette, 0.05f);
            Assert.That(visual.SpectrumResponse, Is.GreaterThan(low));
            Assert.That(visual.Alignment, Is.GreaterThan(0.1f));
            Vector3 agent = visual.AgentPosition(0); // the flock no longer centres on the origin
            visual.SetHandPoints(Pinch(agent.x, agent.y + 0.2f, agent.z), default);
            visual.Tick(Tone(0.92f, 0.84f, 0.7f, false), palette, 0.05f);
            Assert.That(visual.HandResponse, Is.GreaterThan(0.02f));
            Assert.That(visual.AgentCount, Is.EqualTo(48));
            Cleanup(visual, root);
        }

        static Transform Build(VisualBase visual)
        {
            var root = new GameObject(visual.Name).transform;
            Shader shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material material = shader != null ? new Material(shader) : null;
            visual.Build(root, new VisualContext
            {
                BarMaterial = material,
                TexturedMaterial = material,
                BandCount = 48
            });
            return root;
        }

        static void Cleanup(VisualBase visual, Transform root)
        {
            visual.Teardown();
            if (root != null) Object.DestroyImmediate(root.gameObject);
        }

        static VisualHandPoint Pinch(float x, float y, float z)
        {
            return new VisualHandPoint
            {
                Active = true,
                LocalPosition = new Vector3(x, y, z),
                Pinching = true,
                Strength = 1f
            };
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
            }

            for (int i = 0; i < features.Waveform.Length; i++)
            {
                features.Waveform[i] = Mathf.Sin(i * 0.21f) * (0.2f + bass);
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
    }
}
