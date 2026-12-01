using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Stacked horizontal neon halos (tiered chandelier rings) driven by band groups.</summary>
    public sealed class TieredHaloVisual : VisualBase
    {
        const int Tiers = 7;
        const int Segments = 56;

        LineRenderer[] _halos;
        Transform[] _beadRings;
        Renderer[][] _beads;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Vector3[] _scratch;
        float _spin;

        public override string Name => "Tiered Halos";

        protected override void OnBuild()
        {
            _scratch = new Vector3[Segments + 1];
            _halos = new LineRenderer[Tiers];
            _beadRings = new Transform[Tiers];
            _beads = new Renderer[Tiers][];

            for (int t = 0; t < Tiers; t++)
            {
                _halos[t] = VisualUtil.MakeLine(Root, $"Halo {t}", Context.BarMaterial, 0.02f, Segments + 1);
                _halos[t].loop = true;

                _beadRings[t] = new GameObject($"Beads {t}").transform;
                _beadRings[t].SetParent(Root, false);
                int beadCount = 12 + t * 2;
                _beads[t] = new Renderer[beadCount];
                for (int i = 0; i < beadCount; i++)
                {
                    GameObject bead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    VisualUtil.StripCollider(bead);
                    bead.transform.SetParent(_beadRings[t], false);
                    bead.transform.localScale = Vector3.one * 0.05f;
                    _beads[t][i] = VisualUtil.PrepRenderer(bead, Context.BarMaterial);
                }
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (12f + 30f * features.Loudness);

            for (int t = 0; t < Tiers; t++)
            {
                float tt = t / (float)(Tiers - 1);
                int band = Mathf.Clamp(Mathf.RoundToInt(tt * (features.BandCount - 1)), 0, features.BandCount - 1);
                float level = CoreMath.Clamp01(features.Bands[band]);
                float radius = 0.45f + tt * 1.1f + level * 0.15f;
                float y = -0.1f - tt * 1.0f - features.Pulse * 0.05f;

                for (int i = 0; i <= Segments; i++)
                {
                    float a = i / (float)Segments * Mathf.PI * 2f + _spin * 0.02f * (t % 2 == 0 ? 1f : -1f);
                    float wobble = 1f + 0.08f * Mathf.Sin(a * 4f + features.Time * 2f) * level;
                    _scratch[i] = new Vector3(Mathf.Sin(a) * radius * wobble, y, Mathf.Cos(a) * radius * wobble);
                }
                _halos[t].SetPositions(_scratch);
                Color c = VisualUtil.Glow(palette, tt, 0.4f + level);
                _halos[t].startColor = c;
                _halos[t].endColor = c;
                _halos[t].widthMultiplier = 0.012f + 0.035f * level;

                Renderer[] beads = _beads[t];
                for (int i = 0; i < beads.Length; i++)
                {
                    float a = i / (float)beads.Length * Mathf.PI * 2f + _spin * Mathf.Deg2Rad * 0.5f;
                    float br = radius * (0.95f + 0.1f * level);
                    beads[i].transform.localPosition = new Vector3(Mathf.Sin(a) * br, y, Mathf.Cos(a) * br);
                    float s = 0.04f + 0.07f * level;
                    beads[i].transform.localScale = Vector3.one * s;
                    VisualUtil.SetColor(beads[i], _block, VisualUtil.Glow(palette, tt, level));
                }
            }
        }
    }
}
