using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// One bar per analysis band, standing on a ring below eye level. Height follows the band level,
    /// colour follows the palette across the ring, and the whole ring pulses on beats.
    /// </summary>
    public sealed class RadialBarsVisual : VisualBase
    {
        const float Radius = 1.4f;
        const float MaxHeight = 1.3f;
        const float BarWidth = 0.05f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _ring;
        Transform[] _bars;
        Renderer[] _renderers;
        float _spin;

        public override string Name => "Radial Bars";

        protected override void OnBuild()
        {
            int count = Context.BandCount;
            _spin = 0f;
            _ring = new GameObject("Ring").transform;
            _ring.SetParent(Root, false);
            // Hang below the overhead stage so looking up reads as a chandelier.
            _ring.localPosition = new Vector3(0f, -0.15f, 0f);

            _bars = new Transform[count];
            _renderers = new Renderer[count];
            for (int i = 0; i < count; i++)
            {
                GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = $"Bar {i:00}";
                Object.Destroy(bar.GetComponent<Collider>());

                float angle = i / (float)count * Mathf.PI * 2f;
                Transform t = bar.transform;
                t.SetParent(_ring, false);
                t.localPosition = new Vector3(Mathf.Sin(angle) * Radius, 0f, Mathf.Cos(angle) * Radius);
                t.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);

                Renderer r = bar.GetComponent<Renderer>();
                r.sharedMaterial = Context.BarMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;

                _bars[i] = t;
                _renderers[i] = r;
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += (10f + 40f * features.Loudness) * dt;
            _ring.localRotation = Quaternion.Euler(0f, _spin, 0f);
            _ring.localScale = Vector3.one * (1f + 0.08f * features.Pulse);

            int count = _bars.Length;
            for (int i = 0; i < count; i++)
            {
                float level = CoreMath.Clamp01(features.Bands[i]);
                float height = Mathf.Max(0.02f, level * MaxHeight);

                Transform t = _bars[i];
                Vector3 p = t.localPosition;
                t.localPosition = new Vector3(p.x, height * 0.5f, p.z);   // base stays on the ring plane
                t.localScale = new Vector3(BarWidth, height, BarWidth);

                Color c = palette.Sample(i / (float)Mathf.Max(1, count - 1)) * (0.25f + 0.75f * level);
                _block.SetColor(ColorId, c);
                _block.SetColor(BaseColorId, c);
                _renderers[i].SetPropertyBlock(_block);
            }
        }
    }
}
