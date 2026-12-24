using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Line mesh shared by the SoundSpectrum-family scenes. Rebuilt each frame, one draw.</summary>
    sealed class FamilyLines
    {
        readonly Vector3[] _verts;
        readonly Color[] _colors;
        readonly int[] _indices;
        readonly Mesh _mesh;
        int _count;

        public FamilyLines(string name, int maxSegments, Transform parent, Material material)
        {
            _verts = new Vector3[maxSegments * 2];
            _colors = new Color[maxSegments * 2];
            _indices = new int[maxSegments * 2];
            for (int i = 0; i < _indices.Length; i++) _indices[i] = i;
            _mesh = new Mesh { name = name };
            _mesh.MarkDynamic();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Clear() => _count = 0;

        public void Segment(Vector3 a, Vector3 b, Color color)
        {
            if (_count + 2 > _verts.Length) return;
            _verts[_count] = a;
            _verts[_count + 1] = b;
            _colors[_count] = color;
            _colors[_count + 1] = color;
            _count += 2;
        }

        public void Upload()
        {
            _mesh.Clear();
            if (_count == 0) return;
            _mesh.SetVertices(_verts, 0, _count);
            _mesh.SetColors(_colors, 0, _count);
            _mesh.SetIndices(_indices, 0, _count, MeshTopology.Lines, 0, false);
            _mesh.RecalculateBounds();
        }

        public void Release() => CreatureDraw.DestroyOwned(_mesh);
    }

    static class FamilyDraw
    {
        public static Material Material(VisualContext context) => BarsKit.Owned("XrMusicViz/WaveNeon", context.BarMaterial);

        public static float Wave(AudioFeatures features, int i, int n)
        {
            if (features.Waveform == null || features.Waveform.Length == 0 || n <= 1) return 0f;
            int at = Mathf.Clamp(i * (features.Waveform.Length - 1) / (n - 1), 0, features.Waveform.Length - 1);
            return features.Waveform[at];
        }

        public static float Band(AudioFeatures features, int i, int n)
        {
            if (features.Bands == null || features.Bands.Length == 0 || n <= 1) return 0f;
            int at = Mathf.Clamp(i * (features.Bands.Length - 1) / (n - 1), 0, features.Bands.Length - 1);
            return features.Bands[at];
        }
    }

    /// <summary>G-Force rotating corridor: waveform rings recede and turn with the tone.</summary>
    public sealed class RotatingCorridorVisual : VisualBase
    {
        const int Rings = 18;
        const int Sides = 48;
        FamilyLines _lines;
        Material _material;
        float _spin;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.RotatingCorridor);
        public override VisualFraming Framing => new VisualFraming(2.4f, 0f, 0f, StagePlacement.Room);

        protected override void OnBuild()
        {
            _material = FamilyDraw.Material(Context);
            _lines = new FamilyLines("Corridor", Rings * Sides, Root, _material);
        }

        protected override void OnTeardown()
        {
            _lines?.Release();
            if (_material != null) CreatureDraw.DestroyOwned(_material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (0.4f + features.Centroid);
            _lines.Clear();
            for (int r = 0; r < Rings; r++)
            {
                float z = 0.4f + r * 0.28f;
                float radius = 0.35f + r * 0.08f + features.Bass * 0.12f;
                Color color = BarsKit.Lit(palette, r / (float)(Rings - 1));
                Vector3 prev = Vector3.zero;
                for (int s = 0; s <= Sides; s++)
                {
                    float u = s / (float)Sides;
                    float ang = u * Mathf.PI * 2f + _spin + r * 0.15f;
                    float wave = FamilyDraw.Wave(features, s % Sides, Sides);
                    float rad = radius + wave * (0.08f + features.Loudness * 0.18f);
                    var p = new Vector3(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad, z);
                    if (s > 0) _lines.Segment(prev, p, color);
                    prev = p;
                }
            }

            _lines.Upload();
        }
    }

    /// <summary>WhiteCap morphing wireframe: a sphere pulls toward a box and a torus with the music.</summary>
    public sealed class MorphWireVisual : VisualBase
    {
        const int Lat = 14;
        const int Lon = 28;
        FamilyLines _lines;
        Material _material;
        float _phase;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.MorphWire);

        protected override void OnBuild()
        {
            _material = FamilyDraw.Material(Context);
            _lines = new FamilyLines("Morph wire", Lat * Lon * 2, Root, _material);
        }

        protected override void OnTeardown()
        {
            _lines?.Release();
            if (_material != null) CreatureDraw.DestroyOwned(_material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _phase += dt * (0.3f + features.Mid);
            float toBox = Mathf.Clamp01(features.Bass);
            float toTorus = Mathf.Clamp01(features.Treble);
            _lines.Clear();
            for (int y = 0; y <= Lat; y++)
            {
                for (int x = 0; x < Lon; x++)
                {
                    Vector3 a = Point(x, y, toBox, toTorus, features);
                    Vector3 b = Point(x + 1, y, toBox, toTorus, features);
                    Vector3 c = Point(x, Mathf.Min(y + 1, Lat), toBox, toTorus, features);
                    Color color = BarsKit.Lit(palette, y / (float)Lat);
                    _lines.Segment(a, b, color);
                    if (y < Lat) _lines.Segment(a, c, color);
                }
            }

            _lines.Upload();
        }

        Vector3 Point(int x, int y, float toBox, float toTorus, AudioFeatures features)
        {
            float u = (x % Lon) / (float)Lon * Mathf.PI * 2f + _phase;
            float v = y / (float)Lat * Mathf.PI;
            var sphere = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
            var box = new Vector3(Mathf.Sign(sphere.x) * Mathf.Pow(Mathf.Abs(sphere.x), 0.35f), Mathf.Sign(sphere.y) * Mathf.Pow(Mathf.Abs(sphere.y), 0.35f), Mathf.Sign(sphere.z) * Mathf.Pow(Mathf.Abs(sphere.z), 0.35f));
            float ring = 0.72f + 0.28f * Mathf.Cos(v);
            var torus = new Vector3(Mathf.Cos(u) * ring, Mathf.Sin(v) * 0.28f, Mathf.Sin(u) * ring);
            Vector3 p = Vector3.Lerp(sphere, box, toBox * 0.85f);
            p = Vector3.Lerp(p, torus, toTorus * 0.7f);
            float wave = FamilyDraw.Wave(features, x % Lon, Lon);
            return p * (1.15f + wave * 0.12f + features.Loudness * 0.08f);
        }
    }

    /// <summary>G-Force flow field: the previous ring of points is warped and drawn again.</summary>
    public sealed class FlowWarpVisual : VisualBase
    {
        const int Count = 96;
        readonly Vector3[] _points = new Vector3[Count];
        FamilyLines _lines;
        Material _material;
        bool _seeded;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.FlowWarp);

        protected override void OnBuild()
        {
            _material = FamilyDraw.Material(Context);
            _lines = new FamilyLines("Flow warp", Count, Root, _material);
        }

        protected override void OnTeardown()
        {
            _lines?.Release();
            if (_material != null) CreatureDraw.DestroyOwned(_material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (!_seeded)
            {
                for (int i = 0; i < Count; i++)
                {
                    float a = i / (float)Count * Mathf.PI * 2f;
                    _points[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.8f;
                }

                _seeded = true;
            }

            float swirl = 0.4f + features.Mid * 1.4f;
            float pull = features.Bass * 0.35f;
            _lines.Clear();
            for (int i = 0; i < Count; i++)
            {
                Vector3 p = _points[i];
                float wave = FamilyDraw.Wave(features, i, Count);
                var next = new Vector3(
                    p.x * (1f - pull * dt) - p.y * swirl * dt + wave * 0.15f,
                    p.y * (1f - pull * dt) + p.x * swirl * dt,
                    p.z + wave * 0.05f);
                if (next.sqrMagnitude > 4f) next *= 0.5f;
                _lines.Segment(p, next, BarsKit.Lit(palette, i / (float)Count));
                _points[i] = next;
            }

            _lines.Upload();
        }
    }

    /// <summary>Aeon Electric Star: a star whose points leap with the spectrum.</summary>
    public sealed class ElectricStarVisual : VisualBase
    {
        const int Points = 16;
        FamilyLines _lines;
        Material _material;
        float _spin;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.ElectricStar);

        protected override void OnBuild()
        {
            _material = FamilyDraw.Material(Context);
            _lines = new FamilyLines("Electric star", Points * 3, Root, _material);
        }

        protected override void OnTeardown()
        {
            _lines?.Release();
            if (_material != null) CreatureDraw.DestroyOwned(_material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (0.2f + features.Treble);
            _lines.Clear();
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= Points * 2; i++)
            {
                int k = i % (Points * 2);
                float band = FamilyDraw.Band(features, k, Points * 2);
                float radius = (k % 2 == 0 ? 1.15f : 0.42f) + band * 0.55f + (features.Beat ? 0.08f : 0f);
                float ang = k / (float)(Points * 2) * Mathf.PI * 2f + _spin;
                var p = new Vector3(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius, band * 0.2f);
                if (i > 0) _lines.Segment(prev, p, BarsKit.Lit(palette, band));
                if (k % 2 == 0) _lines.Segment(Vector3.zero, p, BarsKit.Lit(palette, 0.2f));
                prev = p;
            }

            _lines.Upload();
        }
    }

    /// <summary>Aeon Cosmic Gate: rings open on the beat and sparks pass through.</summary>
    public sealed class CosmicGateVisual : VisualBase
    {
        const int Rings = 7;
        const int Sides = 40;
        FamilyLines _lines;
        Material _material;
        float _open;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.CosmicGate);

        protected override void OnBuild()
        {
            _material = FamilyDraw.Material(Context);
            _lines = new FamilyLines("Cosmic gate", Rings * Sides + 24, Root, _material);
        }

        protected override void OnTeardown()
        {
            _lines?.Release();
            if (_material != null) CreatureDraw.DestroyOwned(_material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            float target = 0.35f + features.Loudness * 0.8f + (features.Beat ? 0.25f : 0f);
            _open = Mathf.Lerp(_open, target, 1f - Mathf.Exp(-dt * 6f));
            _lines.Clear();
            for (int r = 0; r < Rings; r++)
            {
                float radius = 0.25f + r * 0.16f * _open;
                Color color = BarsKit.Lit(palette, r / (float)(Rings - 1));
                Vector3 prev = Vector3.zero;
                for (int s = 0; s <= Sides; s++)
                {
                    float ang = s / (float)Sides * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius, r * 0.04f);
                    if (s > 0) _lines.Segment(prev, p, color);
                    prev = p;
                }
            }

            for (int i = 0; i < 24; i++)
            {
                float band = FamilyDraw.Band(features, i, 24);
                float z = Mathf.Repeat(Time.time * (0.4f + band) + i * 0.17f, 1.6f) - 0.8f;
                float ang = i * 0.7f;
                var a = new Vector3(Mathf.Cos(ang) * 0.15f, Mathf.Sin(ang) * 0.15f, z);
                _lines.Segment(a, a + new Vector3(0f, 0f, 0.12f + band * 0.2f), BarsKit.Lit(palette, band));
            }

            _lines.Upload();
        }
    }

    /// <summary>Aeon Tesla Magi: arcs jump between nodes when the highs hit.</summary>
    public sealed class TeslaMagiVisual : VisualBase
    {
        const int Nodes = 8;
        FamilyLines _lines;
        Material _material;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.TeslaMagi);

        protected override void OnBuild()
        {
            _material = FamilyDraw.Material(Context);
            _lines = new FamilyLines("Tesla", Nodes * 8, Root, _material);
        }

        protected override void OnTeardown()
        {
            _lines?.Release();
            if (_material != null) CreatureDraw.DestroyOwned(_material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _lines.Clear();
            var nodes = new Vector3[Nodes];
            for (int i = 0; i < Nodes; i++)
            {
                float ang = i / (float)Nodes * Mathf.PI * 2f + Time.time * 0.15f;
                float band = FamilyDraw.Band(features, i, Nodes);
                nodes[i] = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang) * 0.7f, Mathf.Sin(ang * 2f) * 0.2f) * (0.9f + band * 0.25f);
            }

            for (int i = 0; i < Nodes; i++)
            {
                int j = (i + 1 + (features.TrebleBeat ? 2 : 0)) % Nodes;
                Vector3 a = nodes[i];
                Vector3 b = nodes[j];
                Vector3 prev = a;
                int steps = 6;
                for (int s = 1; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    Vector3 p = Vector3.Lerp(a, b, t);
                    float jag = FamilyDraw.Wave(features, i * steps + s, Nodes * steps) * (0.04f + features.Treble * 0.12f);
                    p += new Vector3(jag, -jag, jag * 0.5f);
                    _lines.Segment(prev, p, BarsKit.Lit(palette, features.Treble));
                    prev = p;
                }
            }

            _lines.Upload();
        }
    }

    /// <summary>Winter Wonders Light EQ: bars grow out from the centre.</summary>
    public sealed class LightEqVisual : VisualBase
    {
        const int Bars = 32;
        FamilyLines _lines;
        Material _material;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.LightEq);

        protected override void OnBuild()
        {
            _material = FamilyDraw.Material(Context);
            _lines = new FamilyLines("Light EQ", Bars, Root, _material);
        }

        protected override void OnTeardown()
        {
            _lines?.Release();
            if (_material != null) CreatureDraw.DestroyOwned(_material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _lines.Clear();
            for (int i = 0; i < Bars; i++)
            {
                float band = FamilyDraw.Band(features, i, Bars);
                float ang = i / (float)Bars * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                float inner = 0.12f + features.Bass * 0.05f;
                float outer = inner + 0.15f + band * 0.9f;
                _lines.Segment(dir * inner, dir * outer, BarsKit.Lit(palette, i / (float)(Bars - 1)));
            }

            _lines.Upload();
        }
    }

    /// <summary>Aeon Flashlights: beams sweep and brighten with the spectrum.</summary>
    public sealed class FlashlightsVisual : VisualBase
    {
        const int Beams = 12;
        FamilyLines _lines;
        Material _material;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.Flashlights);

        protected override void OnBuild()
        {
            _material = FamilyDraw.Material(Context);
            _lines = new FamilyLines("Flashlights", Beams * 3, Root, _material);
        }

        protected override void OnTeardown()
        {
            _lines?.Release();
            if (_material != null) CreatureDraw.DestroyOwned(_material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _lines.Clear();
            for (int i = 0; i < Beams; i++)
            {
                float band = FamilyDraw.Band(features, i, Beams);
                float ang = i / (float)Beams * Mathf.PI * 2f + Time.time * (0.3f + features.Centroid);
                var dir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang) * 0.65f, Mathf.Sin(ang));
                float length = 0.6f + band * 1.4f;
                Color color = BarsKit.Lit(palette, band);
                _lines.Segment(Vector3.zero, dir * length, color);
                Vector3 side = Vector3.Cross(dir, Vector3.up).normalized * (0.04f + band * 0.08f);
                _lines.Segment(dir * length * 0.7f - side, dir * length, color);
                _lines.Segment(dir * length * 0.7f + side, dir * length, color);
            }

            _lines.Upload();
        }
    }
}
