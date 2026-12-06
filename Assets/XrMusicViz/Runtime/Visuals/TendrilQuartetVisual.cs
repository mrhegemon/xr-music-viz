using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Four radial organisms under the chandelier. Bass, low-mid, high-mid, and treble each drive one.
    /// The creature nearest the pointer reaches toward it.
    /// </summary>
    public sealed class TendrilQuartetVisual : VisualBase
    {
        static readonly float[] Hue = { 0.18f, 0.48f, 0.62f, 0.88f };

        readonly TendrilQuartetSim _sim = new TendrilQuartetSim();
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        GlowHalos _glow;
        RibbonMesh _tendrils;
        Material _ribbonMat;
        Transform[] _cores;
        Renderer[] _coreRenderers;
        ParticleSystem _motes;
        Material _particleMat;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.TendrilQuartet);
        public float SpectrumResponse => _sim.SpectrumResponse;
        public float HandResponse => _sim.HandResponse;

        public Vector3 TendrilTip(int creature, int tendril)
        {
            int index = (creature * TendrilQuartetSim.Tendrils + tendril) * TendrilQuartetSim.Segments
                + TendrilQuartetSim.Segments - 1;
            return CreatureDraw.Point(_sim.Points, index);
        }

        protected override void OnBuild()
        {
            _glow = new GlowHalos(Root, "Glow", Context.BarMaterial, 48);
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);
            _ribbonMat = CreatureDraw.RibbonMaterial(Context.BarMaterial);
            _tendrils = new RibbonMesh(
                "Tendrils",
                TendrilQuartetSim.Creatures * TendrilQuartetSim.Tendrils,
                TendrilQuartetSim.Segments,
                _ribbonMat,
                Root);

            _cores = new Transform[TendrilQuartetSim.Creatures];
            _coreRenderers = new Renderer[TendrilQuartetSim.Creatures];
            for (int i = 0; i < _cores.Length; i++)
            {
                GameObject core = CreatureDraw.Orb();
                VisualUtil.StripCollider(core);
                core.name = $"Core {i}";
                core.transform.SetParent(Root, false);
                _cores[i] = core.transform;
                _coreRenderers[i] = VisualUtil.PrepRenderer(core, Context.BarMaterial);
            }

            _motes = VisualUtil.MakeRichParticles(Root, "Quartet Motes", _particleMat, 100, trails: false, lifetime: 1.2f);
            var shape = _motes.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.9f;
            _motes.transform.localPosition = new Vector3(0f, -0.22f, 0f);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            _glow.Begin();
            int per = TendrilQuartetSim.Tendrils;
            for (int c = 0; c < TendrilQuartetSim.Creatures; c++)
            {
                float energy = _sim.GroupEnergy[c];
                Color color = VisualUtil.Emissive(palette, Hue[c], 0.35f + energy, 1.8f);
                CreatureDraw.Place(_cores[c], _sim.Core, c);
                _cores[c].localScale = Vector3.one * (0.12f + 0.22f * energy);
                CreatureDraw.SetHushed(_coreRenderers[c], _block, color, _glow);
                for (int t = 0; t < per; t++)
                {
                    int index = c * per + t;
                    _tendrils.Write(index, _sim.Points, index * TendrilQuartetSim.Segments, color, 0.012f + 0.028f * energy);
                }
            }

            _tendrils.Upload();

            int hot = 0;
            float centroid = Mathf.Clamp01(features.Centroid);
            if (centroid >= 0.75f) hot = 3;
            else if (centroid >= 0.5f) hot = 2;
            else if (centroid >= 0.25f) hot = 1;
            _cores[hot].localScale *= 1.25f;
            CreatureDraw.SetRate(_motes, 6f + 50f * features.Treble + (features.MidBeat ? 24f : 0f));
            var main = _motes.main;
            main.startColor = VisualUtil.Emissive(palette, Hue[hot], 0.6f, 2f);
            _glow.End();
        }

        protected override void OnTeardown()
        {
            _glow?.Teardown();
            _glow = null;
            CreatureDraw.DestroyOwned(_particleMat);
            CreatureDraw.DestroyOwned(_ribbonMat);
            CreatureDraw.DestroyOwned(_tendrils != null ? _tendrils.Mesh : null);
            _particleMat = null;
            _ribbonMat = null;
        }
    }
}
