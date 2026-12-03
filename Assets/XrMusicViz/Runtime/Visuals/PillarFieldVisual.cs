using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Dense circular pillar field: radial distance maps to spectrum index (Domiii-style circular layout),
    /// hanging as an overhead chandelier disc that slowly rotates.
    /// </summary>
    public sealed class PillarFieldVisual : VisualBase
    {
        const int Radius = 7;
        const float Spacing = 0.18f;
        const float MaxHeight = 0.95f;
        const float PillarWidth = 0.055f;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _disc;
        Transform[] _pillars;
        Renderer[] _renderers;
        int[] _spectrumIndex;
        float _spin;

        public override string Name => "Pillar Field";

        protected override void OnBuild()
        {
            _disc = new GameObject("Pillar Disc").transform;
            _disc.SetParent(Root, false);

            var pillars = new System.Collections.Generic.List<Transform>();
            var renderers = new System.Collections.Generic.List<Renderer>();
            var indices = new System.Collections.Generic.List<int>();
            int radiusSq = Radius * Radius;

            for (int z = -Radius; z <= Radius; z++)
            {
                for (int x = -Radius; x <= Radius; x++)
                {
                    int distSq = x * x + z * z;
                    if (distSq > radiusSq || distSq == 0) continue;

                    GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    VisualUtil.StripCollider(pillar);
                    Transform t = pillar.transform;
                    t.SetParent(_disc, false);
                    t.localPosition = new Vector3(x * Spacing, 0f, z * Spacing);

                    float dist = Mathf.Sqrt(distSq);
                    int spectrum = Mathf.Clamp(Mathf.RoundToInt(dist), 0, Context.BandCount - 1);
                    indices.Add(spectrum);
                    renderers.Add(VisualUtil.PrepRenderer(pillar, Context.BarMaterial));
                    pillars.Add(t);
                }
            }

            _pillars = pillars.ToArray();
            _renderers = renderers.ToArray();
            _spectrumIndex = indices.ToArray();
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += (12f + 40f * features.Loudness) * dt;
            _disc.localRotation = Quaternion.Euler(8f * features.Bass, _spin, 0f);
            _disc.localScale = Vector3.one * (1f + 0.08f * features.Pulse);

            for (int i = 0; i < _pillars.Length; i++)
            {
                int band = _spectrumIndex[i] % features.BandCount;
                float level = CoreMath.Clamp01(features.Bands[band]);
                if (features.Peaks[band] > level) level = Mathf.Lerp(level, features.Peaks[band], 0.35f);
                float len = Mathf.Max(0.04f, level * MaxHeight);
                Transform t = _pillars[i];
                Vector3 p = t.localPosition;
                t.localPosition = new Vector3(p.x, -len * 0.5f, p.z);
                t.localScale = new Vector3(PillarWidth, len, PillarWidth);
                // SimpleSpectrum-style: colour follows level along the palette, not only band index.
                VisualUtil.SetColor(_renderers[i], _block, VisualUtil.GlowByLevel(palette, level));
            }
        }
    }
}
