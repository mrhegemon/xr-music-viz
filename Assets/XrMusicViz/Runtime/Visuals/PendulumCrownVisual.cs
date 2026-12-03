using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>A ring of pendulums. Swing angle tracks each band; a beat kicks them outward together.</summary>
    public sealed class PendulumCrownVisual : VisualBase
    {
        const int Count = 18;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _crown;
        Transform[] _pivots;
        Transform[] _bobs;
        Renderer[] _renderers;
        float[] _yaw;
        float _kick;

        public override string Name => "Pendulum Crown";

        protected override void OnBuild()
        {
            _crown = new GameObject("Pendulum Crown").transform;
            _crown.SetParent(Root, false);
            _pivots = new Transform[Count];
            _bobs = new Transform[Count];
            _renderers = new Renderer[Count];
            _yaw = new float[Count];

            for (int i = 0; i < Count; i++)
            {
                float angle = i / (float)Count * Mathf.PI * 2f;
                var pivot = new GameObject($"Pivot {i:00}").transform;
                pivot.SetParent(_crown, false);
                pivot.localPosition = new Vector3(Mathf.Sin(angle) * 0.95f, 0f, Mathf.Cos(angle) * 0.95f);
                _yaw[i] = angle * Mathf.Rad2Deg;
                pivot.localRotation = Quaternion.Euler(0f, _yaw[i], 0f);
                _pivots[i] = pivot;

                GameObject rod = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rod.name = "Rod";
                VisualUtil.StripCollider(rod);
                rod.transform.SetParent(pivot, false);
                rod.transform.localScale = new Vector3(0.012f, 0.7f, 0.012f);
                rod.transform.localPosition = new Vector3(0f, -0.35f, 0f);
                VisualUtil.PrepRenderer(rod, Context.BarMaterial);

                GameObject bob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bob.name = "Bob";
                VisualUtil.StripCollider(bob);
                bob.transform.SetParent(pivot, false);
                _renderers[i] = VisualUtil.PrepRenderer(bob, Context.BarMaterial);
                _bobs[i] = bob.transform;
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (features.Beat) _kick = Mathf.Max(_kick, 0.35f + features.BeatStrength);
            _kick = Mathf.Max(0f, _kick - dt * 0.8f);
            _crown.localRotation = Quaternion.Euler(0f, features.Time * 8f, 0f);

            for (int i = 0; i < Count; i++)
            {
                float level = VisualUtil.SampleBand(features, i, Count);
                float swing = Mathf.Sin(features.Time * (1.6f + i * 0.11f)) * (18f + 50f * level + _kick * 40f);
                _pivots[i].localRotation = Quaternion.Euler(0f, _yaw[i], swing);
                float hang = 0.62f + level * 0.35f;
                _bobs[i].localPosition = new Vector3(0f, -hang, 0f);
                _bobs[i].localScale = Vector3.one * (0.06f + level * 0.08f);
                VisualUtil.SetColor(_renderers[i], _block, VisualUtil.GlowByLevel(palette, 0.25f + 0.75f * level));
            }
        }
    }
}
