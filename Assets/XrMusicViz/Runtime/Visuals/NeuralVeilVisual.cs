using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Soft hovering membrane with internal filaments. Treble extends the filaments.
    /// A nearby hand draws the body toward the pointer.
    /// </summary>
    public sealed class NeuralVeilVisual : VisualBase
    {
        readonly NeuralVeilSim _sim = new NeuralVeilSim();
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        GlowHalos _glow;
        Transform[] _blobs;
        Renderer[] _blobRenderers;
        RibbonMesh _filaments;
        Material _ribbonMat;
        ParticleSystem _motes;
        Material _particleMat;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.NeuralVeil);
        public float SpectrumResponse => _sim.SpectrumResponse;
        public float HandResponse => _sim.HandResponse;
        public Vector3 CenterLocal => new Vector3(_sim.CenterX, _sim.CenterY, _sim.CenterZ);

        public float FilamentSpan()
        {
            Vector3 a = new Vector3(_sim.FilamentLines[0], _sim.FilamentLines[1], _sim.FilamentLines[2]);
            Vector3 b = new Vector3(_sim.FilamentLines[3], _sim.FilamentLines[4], _sim.FilamentLines[5]);
            return Vector3.Distance(a, b);
        }

        protected override void OnBuild()
        {
            _glow = new GlowHalos(Root, "Glow", Context.BarMaterial, 48);
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);
            _ribbonMat = CreatureDraw.RibbonMaterial(Context.BarMaterial);
            _filaments = new RibbonMesh("Filaments", NeuralVeilSim.Filaments, 2, _ribbonMat, Root);
            Material membrane = VisualUtil.AdditiveMaterial(Context.BarMaterial);
            _blobs = new Transform[NeuralVeilSim.Blobs];
            _blobRenderers = new Renderer[NeuralVeilSim.Blobs];
            for (int i = 0; i < _blobs.Length; i++)
            {
                GameObject blob = CreatureDraw.Orb();
                VisualUtil.StripCollider(blob);
                blob.name = $"Membrane {i}";
                blob.transform.SetParent(Root, false);
                _blobs[i] = blob.transform;
                _blobRenderers[i] = VisualUtil.PrepRenderer(blob, membrane);
            }

            _motes = VisualUtil.MakeRichParticles(Root, "Veil Motes", _particleMat, XrDeviceBudget.VeilParticles, trails: true, lifetime: 1.5f);
            var shape = _motes.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.9f;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            _glow.Begin();
            Color body = VisualUtil.Emissive(palette, 0.12f, 0.35f + features.Bass * 0.4f, 1.4f);
            body.a = 0.35f + 0.25f * features.Loudness;
            Color core = VisualUtil.Emissive(palette, 0.55f, 0.5f + features.Treble, 2f);
            for (int i = 0; i < _blobs.Length; i++)
            {
                CreatureDraw.Place(_blobs[i], _sim.BlobPos, i);
                _blobs[i].localScale = Vector3.one * _sim.BlobScale[i];
                CreatureDraw.SetHushed(_blobRenderers[i], _block, i == 0 ? core : body, _glow);
            }

            for (int i = 0; i < NeuralVeilSim.Filaments; i++)
            {
                int o = i * 6;
                _filaments.WriteSegment(
                    i,
                    new Vector3(_sim.FilamentLines[o], _sim.FilamentLines[o + 1], _sim.FilamentLines[o + 2]),
                    new Vector3(_sim.FilamentLines[o + 3], _sim.FilamentLines[o + 4], _sim.FilamentLines[o + 5]),
                    core,
                    0.012f + 0.02f * features.Treble);
            }

            _filaments.Upload();

            _motes.transform.localPosition = CenterLocal;
            CreatureDraw.SetRate(_motes, _sim.MoteRate);
            var main = _motes.main;
            main.startColor = core;
            _glow.End();
        }

        protected override void OnTeardown()
        {
            _glow?.Teardown();
            _glow = null;
            CreatureDraw.DestroyOwned(_particleMat);
            CreatureDraw.DestroyOwned(_ribbonMat);
            CreatureDraw.DestroyOwned(_filaments != null ? _filaments.Mesh : null);
            _particleMat = null;
            _ribbonMat = null;
        }
    }
}
