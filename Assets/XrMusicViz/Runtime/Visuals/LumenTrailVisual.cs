using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A luminous stroke. An XR hand draws by presence; a controller or the desktop mouse draws while pinching.
    /// RMS thickens the stroke, spectral centroid colours it, and beats throw sparks.
    /// </summary>
    public sealed class LumenTrailVisual : VisualBase
    {
        readonly LumenTrailSim _sim = new LumenTrailSim();
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        GlowHalos _glow;
        readonly Vector3[] _strokeScratch = new Vector3[LumenTrailSim.Capacity];
        readonly Vector3[] _wispScratch = new Vector3[LumenTrailSim.WispPoints];

        LineRenderer _stroke;
        LineRenderer _wisp;
        Transform _head;
        Renderer _headRenderer;
        TrailRenderer _headTrail;
        ParticleSystem _sparks;
        Material _particleMat;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.LumenTrail);
        public float SpectrumResponse => _sim.SpectrumResponse;
        public float HandResponse => _sim.HandResponse;
        public int StrokeCount => _sim.Count;
        public Vector3 HeadLocal => new Vector3(_sim.HeadX, _sim.HeadY, _sim.HeadZ);

        protected override void OnBuild()
        {
            _glow = new GlowHalos(Root, "Glow", Context.BarMaterial, 48);
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);
            _stroke = VisualUtil.MakeLine(Root, "Stroke", Context.BarMaterial, 0.02f, 2);
            _wisp = VisualUtil.MakeLine(Root, "Idle Wisp", Context.BarMaterial, 0.008f, LumenTrailSim.WispPoints);

            GameObject head = CreatureDraw.Orb();
            VisualUtil.StripCollider(head);
            head.name = "Pen";
            head.transform.SetParent(Root, false);
            head.transform.localScale = Vector3.one * 0.05f;
            _head = head.transform;
            _headRenderer = VisualUtil.PrepRenderer(head, VisualUtil.AdditiveMaterial(Context.BarMaterial));
            _headTrail = VisualUtil.MakeMotionTrail(head.transform, "Pen Trail", Context.BarMaterial, 0.02f, 0.45f);

            _sparks = VisualUtil.MakeRichParticles(_head, "Trail Sparks", _particleMat, 120, trails: true, lifetime: 0.7f);
            var shape = _sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.04f;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            _glow.Begin();
            Color ink = CreatureDraw.Hush(VisualUtil.Emissive(palette, _sim.ColorT, 0.55f + features.Loudness, 2.2f));
            if (_sim.Count >= 2)
            {
                _stroke.positionCount = _sim.Count;
                for (int i = 0; i < _sim.Count; i++)
                {
                    _strokeScratch[i] = CreatureDraw.Point(_sim.Stroke, i);
                }

                // SetPositions requires the array length to match positionCount.
                if (_sim.Count == _strokeScratch.Length)
                {
                    _stroke.SetPositions(_strokeScratch);
                }
                else
                {
                    for (int i = 0; i < _sim.Count; i++) _stroke.SetPosition(i, _strokeScratch[i]);
                }

                _stroke.enabled = true;
                CreatureDraw.Paint(_stroke, ink, _sim.Width * 0.5f);
            }
            else
            {
                _stroke.enabled = false;
            }

            CreatureDraw.Polyline(_wisp, _sim.Wisp, 0, LumenTrailSim.WispPoints, _wispScratch);
            Color wisp = ink;
            wisp.a = _sim.Count > 0 ? 0.25f : 0.7f;
            CreatureDraw.Paint(_wisp, wisp, _sim.Width * (_sim.Count > 0 ? 0.45f : 1f));

            _head.localPosition = HeadLocal;
            _head.localScale = Vector3.one * (0.035f + _sim.Width);
            CreatureDraw.SetHushed(_headRenderer, _block, ink, _glow);
            _headTrail.widthMultiplier = _sim.Width * 0.3f;
            _headTrail.startColor = ink;
            Color fade = ink;
            fade.a = 0f;
            _headTrail.endColor = fade;
            CreatureDraw.SetRate(_sparks, _sim.SparkRate);
            var main = _sparks.main;
            main.startColor = ink;
            main.startSize = 0.02f + _sim.Width;
            _glow.End();
        }

        protected override void OnTeardown()
        {
            _glow?.Teardown();
            _glow = null;
            CreatureDraw.DestroyOwned(_particleMat);
            _particleMat = null;
        }
    }
}
