using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Hanging crystal drops on a slow crown. Each drop lengthens and sways with its band.</summary>
    public sealed class CrystalDropChandelierVisual : VisualBase
    {
        const int Count = 24;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _ring;
        Transform[] _drops;
        Transform[] _strings;
        Renderer[] _dropRenderers;
        Renderer[] _stringRenderers;
        float[] _angles;
        float _spin;

        public override string Name => "Crystal Drops";

        protected override void OnBuild()
        {
            _ring = new GameObject("Crystal Crown").transform;
            _ring.SetParent(Root, false);
            _drops = new Transform[Count];
            _strings = new Transform[Count];
            _dropRenderers = new Renderer[Count];
            _stringRenderers = new Renderer[Count];
            _angles = new float[Count];

            for (int i = 0; i < Count; i++)
            {
                float angle = i / (float)Count * Mathf.PI * 2f;
                _angles[i] = angle;
                float radius = 0.72f + (i % 3) * 0.22f;

                var strand = new GameObject($"Strand {i:00}").transform;
                strand.SetParent(_ring, false);
                strand.localPosition = new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);

                GameObject cord = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cord.name = "Cord";
                VisualUtil.StripCollider(cord);
                cord.transform.SetParent(strand, false);
                _stringRenderers[i] = VisualUtil.PrepRenderer(cord, Context.BarMaterial);
                _strings[i] = cord.transform;

                GameObject drop = GameObject.CreatePrimitive(i % 2 == 0 ? PrimitiveType.Sphere : PrimitiveType.Cube);
                drop.name = "Crystal";
                VisualUtil.StripCollider(drop);
                drop.transform.SetParent(strand, false);
                _dropRenderers[i] = VisualUtil.PrepRenderer(drop, Context.BarMaterial);
                _drops[i] = drop.transform;
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += (6f + 18f * features.Treble) * dt;
            _ring.localRotation = Quaternion.Euler(0f, _spin, Mathf.Sin(features.Time * 0.7f) * 6f * features.Bass);

            for (int i = 0; i < Count; i++)
            {
                float level = VisualUtil.SampleBand(features, i, Count);
                float hang = 0.25f + level * 1.15f;
                float sway = Mathf.Sin(features.Time * (1.3f + i * 0.07f) + _angles[i]) * (0.04f + 0.16f * features.Bass);
                _strings[i].localScale = new Vector3(0.012f, hang, 0.012f);
                _strings[i].localPosition = new Vector3(sway, -hang * 0.5f, sway * 0.35f);
                float gem = 0.05f + level * 0.11f + (features.Beat ? 0.04f : 0f);
                _drops[i].localScale = Vector3.one * gem;
                _drops[i].localPosition = new Vector3(sway * 1.4f, -hang, 0f);
                _drops[i].localRotation = Quaternion.Euler(features.Time * 40f + i * 15f, _spin, 0f);
                Color c = VisualUtil.Glow(palette, i / (float)(Count - 1), level);
                VisualUtil.SetColor(_dropRenderers[i], _block, c);
                Color cord = c;
                cord.a = 0.85f;
                VisualUtil.SetColor(_stringRenderers[i], _block, cord * 0.55f);
            }
        }
    }
}
