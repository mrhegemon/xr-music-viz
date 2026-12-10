using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A two-ink screen print: a 3.6 m by 2.2 m sheet of halftone dots on a 45 degree lattice, each ink with its own
    /// colours and the second printed a third of a dot off the first, so that where they overlap they overprint in a
    /// darker colour, like a risograph. A large sun stands in the sky, cut by stripes low down, and the music's mountain
    /// stands in front of it, its dots shrinking from the foot to the skyline in a halftone ramp.
    ///
    /// The three bands do three different things. The kick sends elliptical ripples out from the sun, wide enough that
    /// a whole ring is on the poster for most of its life, and swells the sun. The mids lift the shoulders of the
    /// mountain, swell the row of dots that follows its skyline and the sun's halo. The treble lights the row along the
    /// top edge, sends runs of larger dots flicking along it and lets sparkles up above the mountain. The mountain is
    /// the spectrum, lows in the middle, highs at the sides, with slopes rather than cliffs.
    ///
    /// One mesh, one draw call, no per-frame mesh writes: <see cref="HalftonePulseDriver"/> works out the few numbers
    /// the shader needs and the shader sizes and colours every dot from them. Nothing is allocated after Build.
    /// </summary>
    public sealed class HalftonePulseVisual : VisualBase
    {
        // The lattice is declared again at the top of XrHalftonePulse.shader (STEP, HALF_W, HALF_H).
        const int GridColumns = 90;           // columns and rows of the fine grid; dots sit where column + row is even
        const int GridRows = 56;
        const float Step = HalftonePulseDriver.Step;
        const int Sparkles = 90;
        const float SheetHalfWidth = 1.9f;    // the sheet the keyline frames; the dots cover 1.8 by 1.12
        const float SheetHalfHeight = 1.2f;
        const float KeyInset = 0.03f;
        const float KeyHalfWidth = 0.0035f;

        static readonly int ColsId = Shader.PropertyToID("_Cols");
        static readonly int RipRId = Shader.PropertyToID("_RipR");
        static readonly int RipAId = Shader.PropertyToID("_RipA");
        static readonly int RipXId = Shader.PropertyToID("_RipX");
        static readonly int FlkXId = Shader.PropertyToID("_FlkX");
        static readonly int FlkAId = Shader.PropertyToID("_FlkA");
        static readonly int SunId = Shader.PropertyToID("_Sun");
        static readonly int WaveId = Shader.PropertyToID("_Wave");
        static readonly int MoodId = Shader.PropertyToID("_Mood");
        static readonly int HitsId = Shader.PropertyToID("_Hits");
        static readonly int ColA0Id = Shader.PropertyToID("_ColA0");
        static readonly int ColA1Id = Shader.PropertyToID("_ColA1");
        static readonly int ColB0Id = Shader.PropertyToID("_ColB0");
        static readonly int ColB1Id = Shader.PropertyToID("_ColB1");
        static readonly int ColKeyId = Shader.PropertyToID("_ColKey");

        readonly HalftonePulseDriver _driver = new HalftonePulseDriver();
        readonly Vector4[] _cols = new Vector4[HalftonePulseDriver.ColumnVectors];
        readonly float[] _ramp = new float[HalftonePulseDriver.InkSamples * 3];

        GameObject _body;
        Mesh _mesh;
        Material _material;
        Renderer _renderer;
        Palette _rampPalette;

        public override string Name => "Halftone Pulse";

        public override VisualFraming Framing => new VisualFraming(2.25f, 0f, 0f, StagePlacement.Panel, SheetHalfWidth, SheetHalfHeight, 0.05f);

        protected override void OnBuild()
        {
            _driver.Reset();
            _rampPalette = null;
            for (int v = 0; v < _cols.Length; v++) _cols[v] = Vector4.zero;

            Shader shader = Shader.Find("XrMusicViz/HalftonePulse");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/HalftonePulse is missing.");
                return;
            }

            _material = new Material(shader) { name = "Halftone Pulse" };
            _mesh = BuildMesh();
            _body = new GameObject("Halftone Pulse");
            _body.transform.SetParent(Root, false);
            _body.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _body.AddComponent<MeshRenderer>();
            _renderer = VisualUtil.PrepRenderer(_body, _material);
            _renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            _renderer.enabled = false; // the first Tick gives the shader its numbers
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;

            if (!ReferenceEquals(palette, _rampPalette))
            {
                SampleRamp(palette);
                _rampPalette = palette;
            }

            _driver.Tick(features, dt);
            Apply(_driver);
            _renderer.enabled = true;
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_body);
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _body = null;
            _mesh = null;
            _material = null;
            _renderer = null;
            _rampPalette = null;
        }

        // The driver picks its two inks from a coarse copy of the palette's ramp, once per palette.
        void SampleRamp(Palette palette)
        {
            int samples = HalftonePulseDriver.InkSamples;
            for (int k = 0; k < samples; k++)
            {
                Color c = palette.Sample(k / (float)(samples - 1));
                _ramp[k * 3] = c.r;
                _ramp[k * 3 + 1] = c.g;
                _ramp[k * 3 + 2] = c.b;
            }

            _driver.SetRamp(_ramp);
        }

        void Apply(HalftonePulseDriver d)
        {
            float[] cols = d.Cols;
            for (int v = 0; v < _cols.Length; v++)
            {
                int at = v * 4;
                _cols[v] = new Vector4(cols[at], cols[at + 1], cols[at + 2], cols[at + 3]);
            }

            _material.SetVectorArray(ColsId, _cols);
            _material.SetVector(RipRId, new Vector4(d.RingRadius[0], d.RingRadius[1], d.RingRadius[2], d.RingRadius[3]));
            _material.SetVector(RipAId, new Vector4(d.RingStrength[0], d.RingStrength[1], d.RingStrength[2], d.RingStrength[3]));
            _material.SetVector(RipXId, new Vector4(d.RingStretch[0], d.RingStretch[1], d.RingStretch[2], d.RingStretch[3]));
            _material.SetVector(FlkXId, new Vector4(d.FlickX[0], d.FlickX[1], d.FlickX[2], d.FlickX[3]));
            _material.SetVector(FlkAId, new Vector4(d.FlickStrength[0], d.FlickStrength[1], d.FlickStrength[2], d.FlickStrength[3]));
            _material.SetVector(SunId, new Vector4(d.SunY, d.SunRadius, d.SunCorona, d.SunPop));
            _material.SetVector(WaveId, new Vector4(d.Phase1, d.Phase2, d.WaveStrength, d.Slit));
            _material.SetVector(MoodId, new Vector4(d.Idle, d.Breath, d.Treble, d.TrebleHit));
            _material.SetVector(HitsId, new Vector4(d.Kick, d.MidHit, d.MidLevel, d.Clock));
            _material.SetColor(ColA0Id, new Color(d.InkA0[0], d.InkA0[1], d.InkA0[2], 1f));
            _material.SetColor(ColA1Id, new Color(d.InkA1[0], d.InkA1[1], d.InkA1[2], 1f));
            _material.SetColor(ColB0Id, new Color(d.InkB0[0], d.InkB0[1], d.InkB0[2], 1f));
            _material.SetColor(ColB1Id, new Color(d.InkB1[0], d.InkB1[1], d.InkB1[2], 1f));
            _material.SetColor(ColKeyId, new Color(d.Paper[0], d.Paper[1], d.Paper[2], 1f));
        }

        static float Hash(float a, float b)
        {
            float x = Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.547f;
            return x - Mathf.Floor(x);
        }

        /// <summary>
        /// One quad per dot, in paint order: four keyline bars, the first ink on every lattice site, the second ink on
        /// the same sites, then the sparkles. The vertex position is the dot's centre, uv0 the corner and uv1 =
        /// (kind, seed, extra, extra); see the top of the shader. The shader sizes and places everything, so the
        /// bounds are given by hand.
        /// </summary>
        static Mesh BuildMesh()
        {
            int sites = GridColumns * GridRows / 2;
            int quads = 4 + sites + sites + Sparkles;
            var vertices = new Vector3[quads * 4];
            var corners = new Vector2[quads * 4];
            var data = new Vector4[quads * 4];
            var triangles = new int[quads * 6];
            int q = 0;

            float lengthX = SheetHalfWidth - KeyInset;
            float lengthY = SheetHalfHeight - KeyInset;
            AddQuad(vertices, corners, data, triangles, q++, new Vector3(0f, lengthY, 0f), new Vector4(0f, 0f, lengthX + KeyHalfWidth, KeyHalfWidth));
            AddQuad(vertices, corners, data, triangles, q++, new Vector3(0f, -lengthY, 0f), new Vector4(0f, 0f, lengthX + KeyHalfWidth, KeyHalfWidth));
            AddQuad(vertices, corners, data, triangles, q++, new Vector3(lengthX, 0f, 0f), new Vector4(0f, 0f, KeyHalfWidth, lengthY + KeyHalfWidth));
            AddQuad(vertices, corners, data, triangles, q++, new Vector3(-lengthX, 0f, 0f), new Vector4(0f, 0f, KeyHalfWidth, lengthY + KeyHalfWidth));

            for (int ink = 1; ink <= 2; ink++)
            {
                for (int j = 0; j < GridRows; j++)
                {
                    for (int i = 0; i < GridColumns; i++)
                    {
                        if (((i + j) & 1) != 0) continue;
                        var at = new Vector3((i - 0.5f * (GridColumns - 1)) * Step, (j - 0.5f * (GridRows - 1)) * Step, 0f);
                        AddQuad(vertices, corners, data, triangles, q++, at, new Vector4(ink, Hash(i, j), 0f, 0f));
                    }
                }
            }

            for (int s = 0; s < Sparkles; s++)
            {
                float foot = ((s + 0.5f) / Sparkles * 2f - 1f) * (HalftonePulseDriver.HalfWidth - 0.05f);
                float seed = Hash(s + 200, 7f);
                float seed2 = Mathf.Sin((s + 400) * 78.233f + 3f * 12.9898f) * 43758.547f;
                seed2 -= Mathf.Floor(seed2);
                AddQuad(vertices, corners, data, triangles, q++, new Vector3(foot, 0f, 0f), new Vector4(3f, seed, seed2, 0f));
            }

            var mesh = new Mesh { name = "Halftone Pulse" };
            mesh.vertices = vertices;
            mesh.uv = corners;
            mesh.SetUVs(1, data);
            mesh.triangles = triangles;
            // The sheet and its keyline, the largest dots and the soft pixel round each, with a little to spare.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2f * SheetHalfWidth + 0.1f, 2f * SheetHalfHeight + 0.1f, 0.1f));
            return mesh;
        }

        static void AddQuad(Vector3[] vertices, Vector2[] corners, Vector4[] data, int[] triangles, int q, Vector3 at, Vector4 kind)
        {
            int v = q * 4;
            for (int c = 0; c < 4; c++)
            {
                vertices[v + c] = at;
                corners[v + c] = new Vector2(c == 1 || c == 2 ? 1f : -1f, c >= 2 ? 1f : -1f);
                data[v + c] = kind;
            }

            int t = q * 6;
            triangles[t] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = v + 2;
            triangles[t + 3] = v;
            triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
        }
    }
}
