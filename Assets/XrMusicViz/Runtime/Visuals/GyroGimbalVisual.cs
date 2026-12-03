using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Three nested rings tumbling on bass, mid, and treble.</summary>
    public sealed class GyroGimbalVisual : VisualBase
    {
        const int Points = 28;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform[] _rings;
        Transform[] _beads;
        Renderer[] _renderers;
        float _ax;
        float _ay;
        float _az;

        public override string Name => "Gyro Gimbal";

        protected override void OnBuild()
        {
            var root = new GameObject("Gyro").transform;
            root.SetParent(Root, false);
            _rings = new Transform[3];
            _beads = new Transform[3 * Points];
            _renderers = new Renderer[3 * Points];

            for (int r = 0; r < 3; r++)
            {
                var ring = new GameObject($"Ring {r}").transform;
                ring.SetParent(root, false);
                _rings[r] = ring;
                for (int i = 0; i < Points; i++)
                {
                    int idx = r * Points + i;
                    GameObject bead = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bead.name = $"Bead {idx:00}";
                    VisualUtil.StripCollider(bead);
                    bead.transform.SetParent(ring, false);
                    _renderers[idx] = VisualUtil.PrepRenderer(bead, Context.BarMaterial);
                    _beads[idx] = bead.transform;
                    float a = i / (float)Points * Mathf.PI * 2f;
                    float radius = 0.42f + r * 0.28f;
                    bead.transform.localPosition = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                    bead.transform.localScale = Vector3.one * (0.035f + r * 0.008f);
                }
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _ax += (15f + 80f * features.Bass) * dt;
            _ay += (15f + 80f * features.Mid) * dt;
            _az += (15f + 80f * features.Treble) * dt;
            _rings[0].localRotation = Quaternion.Euler(_ax, 0f, 0f);
            _rings[1].localRotation = Quaternion.Euler(0f, _ay, 70f);
            _rings[2].localRotation = Quaternion.Euler(50f, 0f, _az);
            float pulse = 1f + 0.08f * features.Pulse;

            for (int r = 0; r < 3; r++)
            {
                _rings[r].localScale = Vector3.one * pulse;
                for (int i = 0; i < Points; i++)
                {
                    int idx = r * Points + i;
                    float level = VisualUtil.SampleBand(features, i + r * 4, Points);
                    Color c = VisualUtil.Glow(palette, (r + i / (float)Points) / 3f, level);
                    VisualUtil.SetColor(_renderers[idx], _block, c);
                }
            }
        }
    }
}
