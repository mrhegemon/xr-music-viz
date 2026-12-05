using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Room-scale hanging meadow. Blades are one ribbon mesh so Quest 3, a modern iPhone,
    /// and XREAL Aura can draw hundreds of strands without a draw call each.
    /// Bass sways, mids flutter, a nearby hand parts the grass. Taller stalks carry seed heads.
    /// </summary>
    public sealed class FilamentMeadowVisual : VisualBase
    {
        readonly FilamentMeadowSim _sim = new FilamentMeadowSim();
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        RibbonMesh _blades;
        RibbonMesh _stalks;
        Transform[] _heads;
        Renderer[] _headRenderers;
        ParticleSystem _motes;
        Material _ribbonMat;
        Material _particleMat;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.FilamentMeadow);
        public float SpectrumResponse => _sim.SpectrumResponse;
        public float HandResponse => _sim.HandResponse;
        public int RibbonVertices => _blades != null ? _blades.Vertices.Length : 0;

        public Vector3 BladeTip(int index)
        {
            int point = index * FilamentMeadowSim.Segments + FilamentMeadowSim.Segments - 1;
            return CreatureDraw.Point(_sim.Points, point);
        }

        protected override void OnBuild()
        {
            _ribbonMat = CreatureDraw.RibbonMaterial(Context.BarMaterial);
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);
            _blades = new RibbonMesh("Blades", FilamentMeadowSim.Filaments, FilamentMeadowSim.Segments, _ribbonMat, Root);
            _stalks = new RibbonMesh("Stalks", FilamentMeadowSim.Stalks, FilamentMeadowSim.Segments, _ribbonMat, Root);

            _heads = new Transform[FilamentMeadowSim.Stalks];
            _headRenderers = new Renderer[FilamentMeadowSim.Stalks];
            for (int i = 0; i < _heads.Length; i++)
            {
                GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                VisualUtil.StripCollider(head);
                head.name = $"Seed {i}";
                head.transform.SetParent(Root, false);
                _heads[i] = head.transform;
                _headRenderers[i] = VisualUtil.PrepRenderer(head, Context.BarMaterial);
            }

            _motes = VisualUtil.MakeRichParticles(Root, "Meadow Motes", _particleMat, XrDeviceBudget.MeadowParticles, trails: true, lifetime: 1.6f);
            var shape = _motes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(XrDeviceBudget.MeadowExtentX, 0.8f, XrDeviceBudget.MeadowExtentZ);
            _motes.transform.localPosition = new Vector3(0f, -0.8f, 0f);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            for (int i = 0; i < FilamentMeadowSim.Filaments; i++)
            {
                float level = _sim.Levels[i];
                Color tip = VisualUtil.Emissive(palette, 0.6f + 0.35f * level, 0.55f + level, 2.1f);
                Color root = VisualUtil.Emissive(palette, 0.15f, 0.12f, 0.6f);
                root.a = 0.18f;
                _blades.WriteGradient(i, _sim.Points, i * FilamentMeadowSim.Segments, root, tip, 0.004f, 0.011f + 0.016f * level);
            }

            _blades.Upload();

            for (int i = 0; i < FilamentMeadowSim.Stalks; i++)
            {
                Color stalk = VisualUtil.Emissive(palette, 0.7f, 0.5f + features.Mid, 1.7f);
                Color stem = stalk * 0.45f;
                stem.a = 0.5f;
                _stalks.WriteGradient(i, _sim.StalkPoints, i * FilamentMeadowSim.Segments, stem, stalk, 0.03f, 0.012f + 0.01f * features.Mid);
                int tip = i * FilamentMeadowSim.Segments + FilamentMeadowSim.Segments - 1;
                CreatureDraw.Place(_heads[i], _sim.StalkPoints, tip);
                _heads[i].localScale = Vector3.one * (0.07f + 0.08f * features.Mid + (features.Beat ? 0.03f : 0f));
                VisualUtil.SetColor(_headRenderers[i], _block, stalk);
            }

            _stalks.Upload();
            CreatureDraw.SetRate(_motes, _sim.MoteRate);
            var main = _motes.main;
            main.startColor = VisualUtil.Emissive(palette, 0.8f, 0.55f + features.Treble, 2f);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_ribbonMat);
            CreatureDraw.DestroyOwned(_particleMat);
            CreatureDraw.DestroyOwned(_blades != null ? _blades.Mesh : null);
            CreatureDraw.DestroyOwned(_stalks != null ? _stalks.Mesh : null);
            _ribbonMat = null;
            _particleMat = null;
        }
    }
}
