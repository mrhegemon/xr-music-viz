using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Upper and lower rings joined by arcs that flare on bass and mid beats.</summary>
    public sealed class ArcLatticeVisual : VisualBase
    {
        const int Count = 16;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        readonly Vector3[] _upper = new Vector3[Count];
        readonly Vector3[] _lower = new Vector3[Count];
        Transform _spin;
        Transform[] _nodes;
        Renderer[] _renderers;
        LineRenderer[] _arcs;
        float _flash;

        public override string Name => "Arc Lattice";

        protected override void OnBuild()
        {
            _spin = new GameObject("Arc Lattice").transform;
            _spin.SetParent(Root, false);
            _nodes = new Transform[Count * 2];
            _renderers = new Renderer[Count * 2];
            _arcs = new LineRenderer[Count * 2];

            for (int i = 0; i < Count * 2; i++)
            {
                GameObject node = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                node.name = $"Node {i:00}";
                VisualUtil.StripCollider(node);
                node.transform.SetParent(_spin, false);
                _renderers[i] = VisualUtil.PrepRenderer(node, Context.BarMaterial);
                _nodes[i] = node.transform;
            }

            for (int i = 0; i < _arcs.Length; i++)
            {
                _arcs[i] = VisualUtil.MakeLine(_spin, $"Arc {i:00}", Context.BarMaterial, 0.012f, 8);
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (features.Beat || features.MidBeat) _flash = 1f;
            _flash = Mathf.Max(0f, _flash - dt * 1.6f);
            _spin.localRotation = Quaternion.Euler(8f * features.Bass, features.Time * 14f, 0f);
            float radius = 0.85f + 0.15f * features.Pulse;

            for (int i = 0; i < Count; i++)
            {
                float a = i / (float)Count * Mathf.PI * 2f;
                _upper[i] = new Vector3(Mathf.Sin(a) * radius, 0.05f, Mathf.Cos(a) * radius);
                float b = a + 0.2f;
                float lowR = radius * (0.55f + 0.2f * VisualUtil.SampleBand(features, i, Count));
                _lower[i] = new Vector3(Mathf.Sin(b) * lowR, -0.85f - 0.35f * features.Bass, Mathf.Cos(b) * lowR);
                PlaceNode(i, _upper[i], VisualUtil.SampleBand(features, i, Count), palette, i / (float)Count);
                PlaceNode(Count + i, _lower[i], VisualUtil.SampleBand(features, i + 2, Count), palette, 0.5f + i / (float)(Count * 2f));
            }

            for (int i = 0; i < Count; i++)
            {
                DrawArc(_arcs[i], _upper[i], _lower[i], palette, i / (float)Count, 0.01f + 0.02f * _flash);
                int next = (i + 1) % Count;
                DrawArc(_arcs[Count + i], _upper[i], _lower[next], palette, 0.5f, 0.008f + 0.025f * features.Treble);
            }
        }

        void PlaceNode(int index, Vector3 position, float level, Palette palette, float t)
        {
            _nodes[index].localPosition = position;
            _nodes[index].localScale = Vector3.one * (0.035f + level * 0.07f);
            VisualUtil.SetColor(_renderers[index], _block, VisualUtil.Glow(palette, t, level));
        }

        static void DrawArc(LineRenderer line, Vector3 a, Vector3 b, Palette palette, float t, float width)
        {
            Vector3 mid = (a + b) * 0.5f;
            mid += Vector3.up * 0.18f + (a - b).normalized * 0.02f;
            for (int p = 0; p < 8; p++)
            {
                float u = p / 7f;
                Vector3 ab = Vector3.Lerp(a, b, u);
                Vector3 bulge = Vector3.Lerp(Vector3.Lerp(a, mid, u), Vector3.Lerp(mid, b, u), u);
                line.SetPosition(p, Vector3.Lerp(ab, bulge, 0.85f));
            }

            Color c = palette.Sample(t);
            c.a = 0.9f;
            line.startColor = c;
            line.endColor = c;
            line.widthMultiplier = width;
        }
    }
}
