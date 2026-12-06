using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Coral-like branching organism. Mids lengthen the limbs, beats pulse the ground ring,
    /// and a nearby pointer bends the closest limb toward it. Seeds orbit the crown.
    /// </summary>
    public sealed class CrimsonBranchVisual : VisualBase
    {
        readonly CrimsonBranchSim _sim = new CrimsonBranchSim();
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        GlowHalos _glow;
        readonly Vector3[] _ringScratch = new Vector3[CrimsonBranchSim.RingPoints];
        Material _ribbonMat;

        RibbonMesh _limbs;
        LineRenderer _ring;
        Transform[] _nodes;
        Renderer[] _nodeRenderers;
        Transform[] _seeds;
        Renderer[] _seedRenderers;
        ParticleSystem _sparks;
        Material _particleMat;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.CrimsonBranch);
        public float SpectrumResponse => _sim.SpectrumResponse;
        public float HandResponse => _sim.HandResponse;
        public float RingRadius => _sim.RingRadius;
        public Vector3 Joint(int i) => CreatureDraw.Point(_sim.JointsPos, i);

        protected override void OnBuild()
        {
            _glow = new GlowHalos(Root, "Glow", Context.BarMaterial, 48);
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);
            _ribbonMat = CreatureDraw.RibbonMaterial(Context.BarMaterial);
            _limbs = new RibbonMesh("Limbs", CrimsonBranchSim.Bones, 2, _ribbonMat, Root);

            _ring = VisualUtil.MakeLine(Root, "Ground Ring", Context.BarMaterial, 0.03f, CrimsonBranchSim.RingPoints);
            _ring.loop = true;

            _nodes = new Transform[CrimsonBranchSim.Nodes];
            _nodeRenderers = new Renderer[CrimsonBranchSim.Nodes];
            for (int i = 0; i < _nodes.Length; i++)
            {
                GameObject node = CreatureDraw.Orb();
                VisualUtil.StripCollider(node);
                node.name = $"Node {i}";
                node.transform.SetParent(Root, false);
                _nodes[i] = node.transform;
                _nodeRenderers[i] = VisualUtil.PrepRenderer(node, Context.BarMaterial);
            }

            _seeds = new Transform[CrimsonBranchSim.Seeds];
            _seedRenderers = new Renderer[CrimsonBranchSim.Seeds];
            for (int i = 0; i < _seeds.Length; i++)
            {
                GameObject seed = CreatureDraw.Orb();
                VisualUtil.StripCollider(seed);
                seed.name = $"Seed {i}";
                seed.transform.SetParent(Root, false);
                _seeds[i] = seed.transform;
                _seedRenderers[i] = VisualUtil.PrepRenderer(seed, VisualUtil.AdditiveMaterial(Context.BarMaterial));
            }

            _sparks = VisualUtil.MakeRichParticles(Root, "Branch Sparks", _particleMat, 80, trails: true, lifetime: 1.1f);
            var shape = _sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;
            _sparks.transform.localPosition = new Vector3(0f, -0.15f, 0f);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            _glow.Begin();
            for (int i = 0; i < CrimsonBranchSim.Bones; i++)
            {
                int o = i * 6;
                float t = i / (float)(CrimsonBranchSim.Bones - 1);
                Color color = VisualUtil.Emissive(palette, Mathf.Lerp(0.02f, 0.18f, t), 0.45f + features.Mid, 1.9f);
                float width = 0.03f + (1f - t) * 0.045f + features.Bass * 0.02f;
                _limbs.WriteSegment(
                    i,
                    new Vector3(_sim.BoneLines[o], _sim.BoneLines[o + 1], _sim.BoneLines[o + 2]),
                    new Vector3(_sim.BoneLines[o + 3], _sim.BoneLines[o + 4], _sim.BoneLines[o + 5]),
                    color,
                    width);
            }

            _limbs.Upload();

            CreatureDraw.Polyline(_ring, _sim.Ring, 0, CrimsonBranchSim.RingPoints, _ringScratch);
            Color ring = VisualUtil.Emissive(palette, 0.08f, 0.55f + features.Pulse, 2.2f);
            CreatureDraw.Paint(_ring, CreatureDraw.Hush(ring), 0.008f + 0.015f * features.Pulse + (features.Beat ? 0.01f : 0f));

            for (int i = 0; i < _nodes.Length; i++)
            {
                CreatureDraw.Place(_nodes[i], _sim.NodePos, i);
                float scale = 0.07f + 0.1f * _sim.NodeLevel[i] + features.Pulse * 0.04f;
                _nodes[i].localScale = Vector3.one * scale;
                CreatureDraw.SetHushed(_nodeRenderers[i], _block, VisualUtil.Emissive(palette, 0.12f, 0.5f + _sim.NodeLevel[i], 2f), _glow);
            }

            for (int i = 0; i < _seeds.Length; i++)
            {
                CreatureDraw.Place(_seeds[i], _sim.SeedPos, i);
                _seeds[i].localScale = Vector3.one * (0.08f + 0.09f * features.Treble);
                CreatureDraw.SetHushed(_seedRenderers[i], _block, VisualUtil.Emissive(palette, 0.2f + i * 0.05f, 0.6f + features.Treble, 2.1f), _glow);
            }

            CreatureDraw.SetRate(_sparks, 8f + 40f * features.Treble + (features.Beat ? 36f : 0f));
            var main = _sparks.main;
            main.startColor = VisualUtil.Emissive(palette, features.Centroid, 0.7f, 2f);
            _glow.End();
        }

        protected override void OnTeardown()
        {
            _glow?.Teardown();
            _glow = null;
            CreatureDraw.DestroyOwned(_particleMat);
            CreatureDraw.DestroyOwned(_ribbonMat);
            CreatureDraw.DestroyOwned(_limbs != null ? _limbs.Mesh : null);
            _particleMat = null;
            _ribbonMat = null;
        }
    }
}
