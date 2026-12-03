using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz/Visuals
{
    /// <summary>
    /// Overhead aurora of layered ribbons with bloom particle sheets and trailing stems for bass/mid/treble.
    /// </summary>
    public sealed class AuroraRibbonBloomVisual : VisualBase
    {
        const int Ribbons = 7;
        const int Points = 80;

        LineRenderer[] _ribbons;
        LineRenderer[] _stems;
        ParticleSystem _sheet;
        ParticleSystem _embers;
        Renderer[] _bloomShells;
        Material _particleMat;
        Material _additiveMat;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Vector3[] _scratch;
        float _phase;

        public override string Name => "Aurora Ribbon Bloom";

        protected override void OnBuild()
        {
            _scratch = new Vector3[Points];
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);
            _additiveMat = VisualUtil.AdditiveMaterial(Context.BarMaterial);

            var core = new GameObject("Aurora Core").transform;
            core.SetParent(Root, false);
            core.localPosition = new Vector3(0f, -0.2f, 0f);
            _bloomShells = VisualUtil.MakeBloomShells(core, _additiveMat != null ? _additiveMat : Context.BarMaterial, 3, 0.28f);

            _ribbons = new LineRenderer[Ribbons];
            for (int i = 0; i < Ribbons; i++)
            {
                _ribbons[i] = VisualUtil.MakeLine(Root, $"Aurora {i}", Context.BarMaterial, 0.035f, Points);
            }

            _stems = new LineRenderer[3];
            for (int i = 0; i < 3; i++)
            {
                _stems[i] = VisualUtil.MakeLine(Root, $"Stem {i}", Context.BarMaterial, 0.02f, 24);
            }

            _sheet = VisualUtil.MakeRichParticles(Root, "Aurora Sheet", _particleMat, 260, trails: true, lifetime: 2.4f);
            var sheetShape = _sheet.shape;
            sheetShape.shapeType = ParticleSystemShapeType.Box;
            sheetShape.scale = new Vector3(2.4f, 0.35f, 1.2f);
            _sheet.transform.localPosition = new Vector3(0f, -0.35f, 0f);

            _embers = VisualUtil.MakeRichParticles(Root, "Aurora Embers", _particleMat, 140, trails: true, lifetime: 1.5f);
            var emberShape = _embers.shape;
            emberShape.shapeType = ParticleSystemShapeType.Sphere;
            emberShape.radius = 0.55f;
            _embers.transform.localPosition = new Vector3(0f, -0.4f, 0f);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _phase += dt * (1.2f + 3.5f * features.Loudness);

            for (int s = 0; s < _bloomShells.Length; s++)
            {
                float t = s / (float)Mathf.Max(1, _bloomShells.Length - 1);
                _bloomShells[s].transform.localScale = Vector3.one * ((0.28f + t * 0.45f) * (1f + 0.35f * features.Pulse));
                Color c = VisualUtil.Emissive(palette, 0.55f + t * 0.2f, 0.4f + features.Loudness, 1.7f - t * 0.3f);
                c.a = 0.1f + 0.15f * (1f - t);
                VisualUtil.SetColor(_bloomShells[s], _block, c);
            }

            for (int r = 0; r < Ribbons; r++)
            {
                float layer = r / (float)(Ribbons - 1);
                float mirror = r % 2 == 0 ? 1f : -1f;
                for (int i = 0; i < Points; i++)
                {
                    float u = i / (float)(Points - 1);
                    int band = Mathf.Clamp(Mathf.RoundToInt(u * (features.BandCount - 1)), 0, features.BandCount - 1);
                    float level = features.Bands[band];
                    float x = Mathf.Lerp(-1.6f, 1.6f, u);
                    float wave = Mathf.Sin(u * 6f + _phase * 2f + layer * 2f) * (0.15f + 0.25f * features.Mid);
                    wave += Mathf.Sin(u * 18f - _phase * 4f) * 0.05f * features.Treble;
                    float y = -0.15f - layer * 0.14f + level * 0.55f * mirror + wave;
                    float z = Mathf.Sin(u * Mathf.PI) * (0.55f + 0.25f * features.Bass) * mirror
                              + Mathf.Cos(_phase + u * 4f) * 0.08f;
                    _scratch[i] = new Vector3(x, y, z);
                }
                _ribbons[r].SetPositions(_scratch);
                Color c = VisualUtil.Emissive(palette, layer, 0.45f + features.Loudness * 0.5f, 1.8f);
                _ribbons[r].startColor = c;
                _ribbons[r].endColor = VisualUtil.Glow(palette, 1f - layer, 0.45f + features.Pulse);
                _ribbons[r].widthMultiplier = 0.012f + 0.045f * (0.4f + features.Loudness);
            }

            DrawStem(_stems[0], features.Bass, features, palette, 0.1f, -0.55f);
            DrawStem(_stems[1], features.Mid, features, palette, 0.45f, -0.7f);
            DrawStem(_stems[2], features.Treble, features, palette, 0.8f, -0.85f);

            var sheetEmission = _sheet.emission;
            sheetEmission.rateOverTime = 30f + 180f * features.Loudness + (features.MidBeat ? 90f : 0f);
            var sheetMain = _sheet.main;
            sheetMain.startColor = VisualUtil.Emissive(palette, 0.5f, features.Loudness, 2f);

            var emberEmission = _embers.emission;
            emberEmission.rateOverTime = 15f + 120f * features.Treble + (features.TrebleBeat ? 80f : 0f);
            var emberMain = _embers.main;
            emberMain.startColor = VisualUtil.Emissive(palette, 0.75f, 0.5f + features.Treble, 2.3f);
        }

        void DrawStem(LineRenderer line, float energy, AudioFeatures features, Palette palette, float hue, float yBase)
        {
            const int n = 24;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                float a = u * Mathf.PI * 4f + features.Time * (1f + energy);
                float rad = 0.08f + u * (0.35f + energy * 0.4f);
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * rad, yBase - u * 0.35f, Mathf.Sin(a) * rad));
            }
            Color c = VisualUtil.Glow(palette, hue, 0.35f + energy);
            line.startColor = c;
            line.endColor = new Color(c.r, c.g, c.b, 0.15f);
            line.widthMultiplier = 0.01f + 0.03f * energy;
        }

        protected override void OnTeardown()
        {
            if (_particleMat != null && _particleMat != Context.BarMaterial) Object.Destroy(_particleMat);
            _particleMat = null;
            _additiveMat = null;
        }
    }
}
