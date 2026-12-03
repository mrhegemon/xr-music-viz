using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Comets on tilted orbits. Speed follows treble; trails thicken on beats.</summary>
    public sealed class CometHaloVisual : VisualBase
    {
        const int Count = 10;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform[] _comets;
        Renderer[] _renderers;
        TrailRenderer[] _trails;
        float[] _inclination;
        float _angle;

        public override string Name => "Comet Halo";

        protected override void OnBuild()
        {
            var hub = new GameObject("Comet Halo").transform;
            hub.SetParent(Root, false);
            _comets = new Transform[Count];
            _renderers = new Renderer[Count];
            _trails = new TrailRenderer[Count];
            _inclination = new float[Count];

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Core";
            VisualUtil.StripCollider(core);
            core.transform.SetParent(hub, false);
            core.transform.localScale = Vector3.one * 0.12f;
            VisualUtil.PrepRenderer(core, Context.BarMaterial);

            for (int i = 0; i < Count; i++)
            {
                _inclination[i] = (i / (float)Count) * 140f - 70f;
                var comet = new GameObject($"Comet {i:00}").transform;
                comet.SetParent(hub, false);
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                body.name = "Body";
                VisualUtil.StripCollider(body);
                body.transform.SetParent(comet, false);
                _renderers[i] = VisualUtil.PrepRenderer(body, Context.BarMaterial);
                _comets[i] = comet;
                _trails[i] = VisualUtil.MakeMotionTrail(comet, "Trail", Context.BarMaterial, 0.03f, 0.55f);
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _angle += (25f + 90f * features.Treble) * dt;
            float radius = 0.55f + 0.45f * features.Loudness;

            for (int i = 0; i < Count; i++)
            {
                float a = (_angle + i * (360f / Count)) * Mathf.Deg2Rad;
                float level = VisualUtil.SampleBand(features, i, Count);
                Quaternion tilt = Quaternion.Euler(_inclination[i], i * 18f, 0f);
                Vector3 local = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a * 2f) * 0.18f * features.Bass, Mathf.Sin(a) * radius);
                _comets[i].localPosition = tilt * local;
                _renderers[i].transform.localScale = Vector3.one * (0.04f + level * 0.07f);
                Color c = VisualUtil.Emissive(palette, i / (float)(Count - 1), level, 1.6f);
                VisualUtil.SetColor(_renderers[i], _block, c);
                _trails[i].startColor = c;
                _trails[i].endColor = new Color(c.r, c.g, c.b, 0f);
                _trails[i].time = 0.25f + 0.45f * level + (features.Beat ? 0.2f : 0f);
                _trails[i].widthMultiplier = 0.015f + 0.04f * level;
            }
        }
    }
}
