using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Two glowing hubs connected by layered rainbow waveform ribbons (overhead bridge).</summary>
    public sealed class DualHubWaveBridgeVisual : VisualBase
    {
        const int Layers = 8;
        const int Points = 64;
        const float Span = 2.4f;

        LineRenderer[] _waves;
        LineRenderer[] _leftRings;
        LineRenderer[] _rightRings;
        Transform _leftHub;
        Transform _rightHub;
        Renderer _leftCore;
        Renderer _rightCore;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Vector3[] _scratch;
        float _phase;

        public override string Name => "Dual-Hub Wave Bridge";

        protected override void OnBuild()
        {
            _scratch = new Vector3[Points];
            _waves = new LineRenderer[Layers];
            for (int i = 0; i < Layers; i++)
            {
                _waves[i] = VisualUtil.MakeLine(Root, $"Wave {i}", Context.BarMaterial, 0.018f, Points);
            }

            _leftHub = CreateHub("Left Hub", new Vector3(-Span * 0.5f, -0.2f, 0f), out _leftCore);
            _rightHub = CreateHub("Right Hub", new Vector3(Span * 0.5f, -0.2f, 0f), out _rightCore);

            _leftRings = CreateAura(_leftHub, 5);
            _rightRings = CreateAura(_rightHub, 5);
        }

        Transform CreateHub(string name, Vector3 pos, out Renderer core)
        {
            var t = new GameObject(name).transform;
            t.SetParent(Root, false);
            t.localPosition = pos;
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            VisualUtil.StripCollider(sphere);
            sphere.transform.SetParent(t, false);
            sphere.transform.localScale = Vector3.one * 0.18f;
            core = VisualUtil.PrepRenderer(sphere, Context.BarMaterial);
            return t;
        }

        LineRenderer[] CreateAura(Transform hub, int count)
        {
            var lines = new LineRenderer[count];
            for (int i = 0; i < count; i++)
            {
                lines[i] = VisualUtil.MakeLine(hub, $"Aura {i}", Context.BarMaterial, 0.01f, 40);
                lines[i].loop = true;
            }
            return lines;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _phase += dt * (1.2f + 3f * features.Loudness);
            float pulse = 0.16f + 0.12f * features.Pulse;
            _leftHub.localScale = Vector3.one * (1f + 0.35f * features.Bass);
            _rightHub.localScale = Vector3.one * (1f + 0.35f * features.Treble);
            VisualUtil.SetColor(_leftCore, _block, VisualUtil.Glow(palette, 0.05f, 0.7f + features.Bass));
            VisualUtil.SetColor(_rightCore, _block, VisualUtil.Glow(palette, 0.85f, 0.7f + features.Treble));

            for (int layer = 0; layer < Layers; layer++)
            {
                float lt = layer / (float)(Layers - 1);
                for (int i = 0; i < Points; i++)
                {
                    float u = i / (float)(Points - 1);
                    float x = Mathf.Lerp(-Span * 0.5f, Span * 0.5f, u);
                    int band = Mathf.Clamp(Mathf.RoundToInt(u * (features.BandCount - 1)), 0, features.BandCount - 1);
                    float level = CoreMath.Clamp01(features.Bands[band]);
                    float y = -0.15f - lt * 0.12f
                              + Mathf.Sin(u * Mathf.PI * 6f + _phase * 2f + layer * 0.4f) * (0.08f + level * 0.45f)
                              + Mathf.Sin(u * Mathf.PI * 14f - _phase * 3f) * features.Mid * 0.12f;
                    float z = Mathf.Sin(u * Mathf.PI) * (0.15f + 0.25f * features.Pulse) * (layer % 2 == 0 ? 1f : -1f);
                    _scratch[i] = new Vector3(x, y, z);
                }
                _waves[layer].SetPositions(_scratch);
                Color c = VisualUtil.Glow(palette, lt, 0.45f + features.Loudness * 0.5f);
                _waves[layer].startColor = c;
                _waves[layer].endColor = c;
                _waves[layer].widthMultiplier = 0.01f + 0.025f * features.Loudness;
            }

            TickAura(_leftRings, palette, 0.1f, features.Bass, features);
            TickAura(_rightRings, palette, 0.9f, features.Treble, features);
            _ = pulse;
        }

        void TickAura(LineRenderer[] rings, Palette palette, float hue, float energy, AudioFeatures features)
        {
            Vector3[] pts = new Vector3[40];
            for (int r = 0; r < rings.Length; r++)
            {
                float rad = 0.25f + r * 0.18f + energy * 0.2f;
                for (int i = 0; i < pts.Length; i++)
                {
                    float a = i / (float)pts.Length * Mathf.PI * 2f;
                    float wobble = 1f + 0.12f * Mathf.Sin(a * 5f + features.Time * 3f + r);
                    pts[i] = new Vector3(Mathf.Cos(a) * rad * wobble, Mathf.Sin(a * 2f) * 0.05f * energy, Mathf.Sin(a) * rad * wobble);
                }
                rings[r].positionCount = pts.Length;
                rings[r].SetPositions(pts);
                Color c = VisualUtil.Glow(palette, hue, 0.3f + energy);
                rings[r].startColor = c;
                rings[r].endColor = c;
            }
        }
    }
}
