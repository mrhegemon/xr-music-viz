using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>A circular veil of falling light strands. Fall speed follows loudness and the strand's band.</summary>
    public sealed class RainVeilVisual : VisualBase
    {
        const int Count = 36;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform[] _strands;
        Renderer[] _renderers;
        float[] _phase;

        public override string Name => "Rain Veil";

        protected override void OnBuild()
        {
            var root = new GameObject("Rain Veil").transform;
            root.SetParent(Root, false);
            _strands = new Transform[Count];
            _renderers = new Renderer[Count];
            _phase = new float[Count];

            for (int i = 0; i < Count; i++)
            {
                _phase[i] = i / (float)Count;
                float angle = i / (float)Count * Mathf.PI * 2f;
                GameObject strand = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strand.name = $"Rain {i:00}";
                VisualUtil.StripCollider(strand);
                strand.transform.SetParent(root, false);
                strand.transform.localPosition = new Vector3(Mathf.Sin(angle) * 1.05f, 0f, Mathf.Cos(angle) * 1.05f);
                _renderers[i] = VisualUtil.PrepRenderer(strand, Context.BarMaterial);
                _strands[i] = strand.transform;
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            for (int i = 0; i < Count; i++)
            {
                float level = VisualUtil.SampleBand(features, i, Count);
                _phase[i] += dt * (0.35f + level * 1.4f + features.Loudness * 0.8f);
                if (_phase[i] > 1f) _phase[i] -= 1f;
                float y = Mathf.Lerp(0.15f, -1.7f, _phase[i]);
                Vector3 p = _strands[i].localPosition;
                _strands[i].localPosition = new Vector3(p.x, y, p.z);
                float h = 0.08f + level * 0.55f;
                _strands[i].localScale = new Vector3(0.018f, h, 0.018f);
                VisualUtil.SetColor(_renderers[i], _block, VisualUtil.Glow(palette, _phase[i], 0.35f + level));
            }
        }
    }
}
