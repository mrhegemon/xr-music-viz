using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Shared ribbon school. Each subclass is one flock style in the catalog.</summary>
    public abstract class FlockVisualBase : VisualBase
    {
        readonly CreatureFlockSim _sim;
        RibbonMesh _bodies;
        Material _ribbonMat;
        ParticleSystem _motes;
        Material _particleMat;
        readonly Color _color;

        protected FlockVisualBase(FlockStyle style, Color color)
        {
            _sim = new CreatureFlockSim(style);
            _color = color;
        }

        public float SpectrumResponse => _sim.SpectrumResponse;
        public float HandResponse => _sim.HandResponse;
        public float Alignment => _sim.Alignment;
        public int AgentCount => _sim.Count;
        public Vector3 AgentPosition(int i) => CreatureDraw.Point(_sim.Points, i * _sim.Tail);

        protected override void OnBuild()
        {
            _ribbonMat = CreatureDraw.RibbonMaterial(Context.BarMaterial);
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);
            _bodies = new RibbonMesh("Flock", _sim.Count, _sim.Tail, _ribbonMat, Root);
            _motes = VisualUtil.MakeRichParticles(Root, "Flock Motes", _particleMat, 80, trails: false, lifetime: 1.1f);
            var shape = _motes.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = _sim.Bound * 0.65f;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            float width = _sim.Style == FlockStyle.Kite ? 0.05f : _sim.Style == FlockStyle.School ? 0.03f : 0.018f;
            for (int i = 0; i < _sim.Count; i++)
            {
                Color ink = VisualUtil.Emissive(palette, _color.r * 0.2f + _sim.Level[i] * 0.5f, 0.45f + _sim.Level[i], 1.8f);
                ink.r = Mathf.Lerp(ink.r, _color.r, 0.45f);
                ink.g = Mathf.Lerp(ink.g, _color.g, 0.45f);
                ink.b = Mathf.Lerp(ink.b, _color.b, 0.45f);
                _bodies.Write(i, _sim.Points, i * _sim.Tail, ink, width * (0.7f + _sim.Level[i]));
            }

            _bodies.Upload();
            CreatureDraw.SetRate(_motes, 8f + 40f * features.Treble + (features.Beat ? 24f : 0f));
            var main = _motes.main;
            main.startColor = VisualUtil.Emissive(palette, 0.55f, 0.6f, 1.6f);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_ribbonMat);
            CreatureDraw.DestroyOwned(_particleMat);
            CreatureDraw.DestroyOwned(_bodies != null ? _bodies.Mesh : null);
        }
    }

    public sealed class SporeFlockVisual : FlockVisualBase
    {
        public SporeFlockVisual() : base(FlockStyle.Spore, new Color(0.45f, 0.95f, 1f)) { }
        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.SporeFlock);
    }

    public sealed class LanternSchoolVisual : FlockVisualBase
    {
        public LanternSchoolVisual() : base(FlockStyle.School, new Color(1f, 0.78f, 0.35f)) { }
        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.LanternSchool);
    }

    public sealed class KiteSwarmVisual : FlockVisualBase
    {
        public KiteSwarmVisual() : base(FlockStyle.Kite, new Color(1f, 0.45f, 0.32f)) { }
        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.KiteSwarm);
    }

    public sealed class FireflyDriftVisual : FlockVisualBase
    {
        public FireflyDriftVisual() : base(FlockStyle.Firefly, new Color(0.75f, 1f, 0.45f)) { }
        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.FireflyDrift);
    }
}
