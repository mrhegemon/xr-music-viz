using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A twelve-fold lotus mandala drawn by the XrMusicViz/Mandala shader: one mesh and one draw call. The rings
    /// lie on a shallow dome, with the heart standing proud of it, so the layers part as the viewer moves. The
    /// great petals are filled with light that pools along their edges and spills over the gold petals behind
    /// them. Each kick flashes the petals, swells the rings and throws a ripple outward that pushes the pattern
    /// as it passes, the mids open the petals, the highs light their points, the crown draws the spectrum, and
    /// every ring turns faster as the music builds.
    /// </summary>
    public sealed class MandalaVisual : VisualBase
    {
        const float OuterRadius = 1.5f;   // edge of the mesh, metres; the pattern ends just inside it
        const float OuterHole = 0.5f;     // the outer mesh starts here, under the rim of the core
        const float CoreRadius = 0.545f;  // room for the core to swell on a kick
        const float CoreDepth = 0.22f;    // the heart stands this far toward the viewer
        const int OuterSides = 64;
        const int CoreSides = 48;
        const int Bars = 8;               // spectrum ticks per half-sector; the shader's _Crown[8]

        static readonly int ColPetalId = Shader.PropertyToID("_ColPetal");
        static readonly int ColUnderId = Shader.PropertyToID("_ColUnder");
        static readonly int ColLineId = Shader.PropertyToID("_ColLine");
        static readonly int ColTipId = Shader.PropertyToID("_ColTip");
        static readonly int ColHeartId = Shader.PropertyToID("_ColHeart");
        static readonly int ColWeaveId = Shader.PropertyToID("_ColWeave");
        static readonly int SpinId = Shader.PropertyToID("_Spin");
        static readonly int SpinCoreId = Shader.PropertyToID("_SpinCore");
        static readonly int PetalId = Shader.PropertyToID("_Petal");
        static readonly int UnderId = Shader.PropertyToID("_Under");
        static readonly int LotusId = Shader.PropertyToID("_Lotus");
        static readonly int BudId = Shader.PropertyToID("_Bud");
        static readonly int LevelId = Shader.PropertyToID("_Level");
        static readonly int HitId = Shader.PropertyToID("_Hit");
        static readonly int CoreId = Shader.PropertyToID("_Core");
        static readonly int WaveAtId = Shader.PropertyToID("_WaveAt");
        static readonly int WaveAmpId = Shader.PropertyToID("_WaveAmp");
        static readonly int LumId = Shader.PropertyToID("_Lum");
        static readonly int WarpId = Shader.PropertyToID("_Warp");
        static readonly int CrownId = Shader.PropertyToID("_Crown");
        static readonly int CrownPeakId = Shader.PropertyToID("_CrownPeak");

        readonly Vector4[] _crown = new Vector4[Bars];
        Pose _pose;
        GameObject _disc;
        Mesh _mesh;
        Material _material;
        Renderer _renderer;

        public override string Name => "Mandala";

        public override VisualFraming Framing => new VisualFraming(1.48f, 0f, 0f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _pose = new Pose();

            Shader shader = Shader.Find("XrMusicViz/Mandala");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/Mandala is missing.");
                return;
            }

            _material = new Material(shader) { name = "Mandala" };
            _mesh = BuildMesh();
            _disc = new GameObject("Mandala");
            _disc.transform.SetParent(Root, false);
            _disc.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _disc.AddComponent<MeshRenderer>();
            _renderer = VisualUtil.PrepRenderer(_disc, _material);
            _renderer.enabled = false; // the first Tick gives the shader its shapes
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            _pose.Advance(features, dt);
            _pose.Paint(palette);

            _material.SetColor(ColPetalId, _pose.Petals);
            _material.SetColor(ColUnderId, _pose.Undersides);
            _material.SetColor(ColLineId, _pose.Lines);
            _material.SetColor(ColTipId, _pose.Tips);
            _material.SetColor(ColHeartId, _pose.Heart);
            _material.SetColor(ColWeaveId, _pose.Weave);

            _material.SetVector(SpinId, _pose.Spin);
            _material.SetVector(SpinCoreId, _pose.SpinCore);
            _material.SetVector(PetalId, _pose.Petal);
            _material.SetVector(UnderId, _pose.Under);
            _material.SetVector(LotusId, _pose.Lotus);
            _material.SetVector(BudId, _pose.Bud);
            _material.SetVector(LevelId, _pose.Level);
            _material.SetVector(HitId, _pose.Hit);
            _material.SetVector(CoreId, _pose.Core);
            _material.SetVector(WaveAtId, _pose.WaveAt);
            _material.SetVector(WaveAmpId, _pose.WaveAmp);
            _material.SetVector(LumId, _pose.Lum);
            _material.SetVector(WarpId, _pose.Warp);

            // Arrays reach the shader unconverted, like vertex colours.
            for (int i = 0; i < Bars; i++)
            {
                Color light = CreatureDraw.ToVertex(_pose.CrownColor[i]) * _pose.CrownGain[i];
                _crown[i] = new Vector4(light.r, light.g, light.b, _pose.CrownEnd[i]);
            }
            _material.SetVectorArray(CrownId, _crown);
            _material.SetFloatArray(CrownPeakId, _pose.CrownPeak);
            _renderer.enabled = true;
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_disc);
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _disc = null;
            _mesh = null;
            _material = null;
            _renderer = null;
            _pose = null;
        }

        static Mesh BuildMesh()
        {
            Shape.Geometry(out Vector3[] vertices, out Vector3[] uvs, out int[] triangles);
            var mesh = new Mesh { name = "Mandala", vertices = vertices };
            mesh.SetUVs(0, uvs);
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The mesh as plain arrays, so the checks can build it without the engine.</summary>
        static class Shape
        {
            // Rings of the dome the pattern lies on. It is flat where the petals are and falls away toward the crown.
            static readonly float[] DomeRings = { 0.5f, 0.58f, 0.7f, 0.84f, 1.0f, 1.17f, 1.34f, OuterRadius };

            /// <summary>Height of the dome (toward the viewer is negative) at a distance from the middle.</summary>
            static float Dome(float radius)
            {
                float t = Mathf.Clamp01((radius - OuterHole) / (OuterRadius - OuterHole));
                return -0.1f + 0.26f * t * Mathf.Sqrt(t);
            }

            /// <summary>
            /// Rings of vertices for the outer pattern, lifted onto the dome, and a flat disc for the heart a little
            /// toward the viewer. uv.xy repeats the place in the plane in metres and uv.z marks the heart, so one
            /// material draws both in one call.
            /// </summary>
            public static void Geometry(out Vector3[] vertices, out Vector3[] uvs, out int[] triangles)
            {
                int rings = DomeRings.Length;
                vertices = new Vector3[OuterSides * rings + CoreSides + 1];
                uvs = new Vector3[vertices.Length];
                triangles = new int[OuterSides * (rings - 1) * 6 + CoreSides * 3];
                int t = 0;

                // Push the rims out so the flat sides of the polygon still clear the circle.
                float push = 1f / Mathf.Cos(Mathf.PI / OuterSides);
                for (int k = 0; k < rings; k++)
                {
                    float z = Dome(DomeRings[k]);
                    for (int i = 0; i < OuterSides; i++)
                    {
                        float angle = i * 2f * Mathf.PI / OuterSides;
                        var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        Place(vertices, uvs, k * OuterSides + i, dir * (DomeRings[k] * push), z, 0f);
                    }
                }

                for (int k = 0; k < rings - 1; k++)
                {
                    for (int i = 0; i < OuterSides; i++)
                    {
                        int a = k * OuterSides + i;
                        int b = k * OuterSides + (i + 1) % OuterSides;
                        int c = a + OuterSides;
                        int d = b + OuterSides;
                        triangles[t++] = a;
                        triangles[t++] = d;
                        triangles[t++] = c;
                        triangles[t++] = a;
                        triangles[t++] = b;
                        triangles[t++] = d;
                    }
                }

                int centre = OuterSides * rings;
                Place(vertices, uvs, centre, Vector2.zero, -CoreDepth, 1f);
                float coreRim = CoreRadius / Mathf.Cos(Mathf.PI / CoreSides);
                for (int i = 0; i < CoreSides; i++)
                {
                    float angle = i * 2f * Mathf.PI / CoreSides;
                    var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Place(vertices, uvs, centre + 1 + i, dir * coreRim, -CoreDepth, 1f);

                    triangles[t++] = centre;
                    triangles[t++] = centre + 1 + (i + 1) % CoreSides;
                    triangles[t++] = centre + 1 + i;
                }
            }

            static void Place(Vector3[] vertices, Vector3[] uvs, int index, Vector2 at, float depth, float core)
            {
                vertices[index] = new Vector3(at.x, at.y, depth);
                uvs[index] = new Vector3(at.x, at.y, core);
            }
        }

        /// <summary>Everything the shader needs for one frame, worked out from the music. Holds no engine objects.</summary>
        sealed class Pose
        {
            const float Sector = Mathf.PI / 6f;
            const int Waves = 3;
            const float WaveSeconds = 1.1f;

            // Laid out as the shader's uniforms of the same names.
            public Vector4 Spin, SpinCore, Petal, Under, Lotus, Bud, Level, Hit, Core, WaveAt, WaveAmp, Lum, Warp;
            public Color Petals, Undersides, Lines, Tips, Heart, Weave;
            public readonly Color[] CrownColor = new Color[Bars];
            public readonly float[] CrownGain = new float[Bars];
            public readonly float[] CrownEnd = new float[Bars];
            public readonly float[] CrownPeak = new float[Bars];

            readonly float[] _waveAge = { WaveSeconds, WaveSeconds, WaveSeconds };
            readonly float[] _waveStrength = new float[Waves];
            int _nextWave;
            float _idleWaveIn = 0.6f;
            float _clock;
            float _idle = 1f;
            float _bass, _low, _mid, _high, _treble, _kick, _snap, _spark, _bloom;
            float _spinRings, _spinPetals, _spinScallop, _spinCrown, _spinLotus, _spinWeave;

            public void Advance(AudioFeatures f, float dt)
            {
                dt = Mathf.Clamp(dt, 0f, 0.1f);
                _clock = Mathf.Repeat(_clock + dt, 400f * Mathf.PI); // every idle rate below completes whole cycles
                // Settle into the idle breathing gently, wake from it at once.
                _idle = Mathf.MoveTowards(_idle, f.Silent ? 1f : 0f, dt * (f.Silent ? 0.8f : 4f));

                _bass = Follow(_bass, Mathf.Lerp(Mathf.Clamp01(f.Bass), Breathe(1.1f, 0f, 0.28f, 0.18f), _idle), 25f, 7f, dt);
                _low = Follow(_low, Mathf.Lerp(Average(f, 0.25f, 0.45f), Breathe(0.8f, 1.2f, 0.3f, 0.18f), _idle), 20f, 6f, dt);
                _mid = Follow(_mid, Mathf.Lerp(Mathf.Clamp01(f.Mid), Breathe(0.65f, 2.4f, 0.32f, 0.2f), _idle), 20f, 6f, dt);
                _high = Follow(_high, Mathf.Lerp(Average(f, 0.55f, 0.75f), Breathe(0.9f, 3.6f, 0.3f, 0.18f), _idle), 20f, 6f, dt);
                _treble = Follow(_treble, Mathf.Lerp(Mathf.Clamp01(f.Treble), Breathe(1.4f, 4.8f, 0.4f, 0.3f), _idle), 30f, 4.5f, dt); // slow fall: no flicker

                float live = 1f - _idle;
                _kick = Follow(_kick, Mathf.Clamp01(f.BassHit) * live, 45f, 14f, dt);
                _snap = Follow(_snap, Mathf.Clamp01(f.MidHit) * live, 45f, 14f, dt);
                _spark = Follow(_spark, Mathf.Clamp01(f.TrebleHit) * live, 45f, 14f, dt);
                // The petals hold a kick for about a third of a second, so it shows in most frames of a beat.
                _bloom = Follow(_bloom, Mathf.Clamp01(f.BassHit) * live, 40f, 4.5f, dt);

                Turn(f, dt);
                ThrowWaves(f, dt);
                Shapes();
                Crown(f);
            }

            // Degrees per second follow the slow energy trend. The fastest ring (the lotus, 1.4x) stays under 20.
            void Turn(AudioFeatures f, float dt)
            {
                float energy = Mathf.Clamp01(f.Energy);
                float speed = Mathf.Lerp(1.5f + 12.5f * energy * Mathf.Sqrt(energy), 2.4f, _idle);
                float turn = speed * Mathf.Deg2Rad * dt;

                // The pattern repeats every sector, so wrapping there is seamless and stays precise.
                _spinRings = Mathf.Repeat(_spinRings - 0.7f * turn, Sector);
                _spinPetals = Mathf.Repeat(_spinPetals + 0.55f * turn, Sector);
                _spinScallop = Mathf.Repeat(_spinScallop + 0.25f * turn, Sector);
                _spinCrown = Mathf.Repeat(_spinCrown - 0.18f * turn, Sector);
                _spinLotus = Mathf.Repeat(_spinLotus + 1.4f * turn, Sector);
                _spinWeave = Mathf.Repeat(_spinWeave - turn, Sector);
            }

            // Each bass beat sends a ripple outward; in silence a faint one leaves now and then.
            void ThrowWaves(AudioFeatures f, float dt)
            {
                for (int i = 0; i < Waves; i++) _waveAge[i] = Mathf.Min(WaveSeconds, _waveAge[i] + dt);

                if (f.Beat && !f.Silent)
                {
                    Throw(0.6f + 0.4f * Mathf.Clamp01(f.BeatStrength));
                }
                else if (_idle >= 1f)
                {
                    _idleWaveIn -= dt;
                    if (_idleWaveIn <= 0f)
                    {
                        Throw(0.32f);
                        _idleWaveIn = 3.5f;
                    }
                }

                Vector4 at = default, strength = default;
                for (int i = 0; i < Waves; i++)
                {
                    float age = _waveAge[i];
                    float left = 1f - age / WaveSeconds;
                    at[i] = 0.47f + 0.88f * age;
                    // Fades slowly enough to still be seen as it passes the petal points and the crown.
                    strength[i] = _waveStrength[i] * left * Mathf.Sqrt(left) * Mathf.Clamp01(age / 0.04f);
                }
                WaveAt = at;
                WaveAmp = strength;
            }

            void Throw(float strength)
            {
                _waveAge[_nextWave] = 0f;
                _waveStrength[_nextWave] = strength;
                _nextWave = (_nextWave + 1) % Waves;
            }

            void Shapes()
            {
                Level = new Vector4(_bass, _low, _mid, _high);
                Hit = new Vector4(_kick, _snap, _spark, Mathf.Clamp01(_treble * _treble + 0.95f * _spark));

                // The great petals open with the mids and bloom with each kick; stretch the middle of the range so it shows.
                float opening = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.75f, _mid));
                Petal = Arcs(0.42f, 0.92f + 0.1f * opening + 0.03f * _snap + 0.035f * _bloom, 0.124f + 0.026f * opening + 0.012f * _bloom);
                Under = Arcs(0.46f, 1.045f + 0.05f * _high + 0.02f * _bloom, 0.08f + 0.014f * _high);
                Lotus = Arcs(0.02f, 0.185f + 0.034f * _bass + 0.02f * _kick, 0.033f + 0.01f * _bass);
                Bud = Arcs(0.05f, 0.226f + 0.022f * _bass + 0.014f * _kick, 0.023f + 0.006f * _bass);

                Core = new Vector4(
                    0.027f + 0.022f * _bass + 0.022f * _kick,  // bindu radius
                    0.115f + 0.012f * _low,                    // weave circle radius
                    0.0022f + 0.0026f * _low,                  // weave stroke
                    0.003f + 0.006f * _kick);                  // rim stroke

                // How much light each part carries. The petals swing from a glow to a flare with the mids and every kick.
                Lum = new Vector4(
                    0.07f + 0.22f * opening + 0.08f * _low + 0.58f * _bloom,  // fill of the great petals
                    0.08f + 0.18f * _high + 0.75f * _bloom,                    // the glow they spill over the gaps
                    0.3f + 0.26f * _high + 0.5f * _bloom,                     // fill of the gold petals
                    0.04f + 0.25f * _treble + 0.35f * _bloom);                // the glow round the crown

                float swell = 1f + 0.012f * _bass + 0.048f * _kick;
                Spin = new Vector4(_spinRings, _spinPetals, _spinScallop, _spinCrown);
                SpinCore = new Vector4(_spinLotus, _spinWeave, 1f / swell, 0f);

                // The rings swell a little and the whole pattern flares with every kick; a ripple pushes the rings up to 3 cm as it passes.
                Warp = new Vector4(1f / (1f + 0.008f * _bass + 0.035f * _bloom), 0.03f, 1f + 0.4f * _bloom, 0f);
            }

            // The spectrum in eight steps, lows on twelve axes of the crown and highs half way between them.
            void Crown(AudioFeatures f)
            {
                int n = f.BandCount;
                for (int i = 0; i < Bars; i++)
                {
                    int from = i * n / Bars;
                    int to = Mathf.Max(from + 1, (i + 1) * n / Bars);
                    float sum = 0f, top = 0f;
                    for (int b = from; b < to && b < n; b++)
                    {
                        sum += f.Bands[b];
                        top = Mathf.Max(top, f.Peaks[b]);
                    }

                    float rest = Breathe(1.5f, -0.75f * i, 0.26f, 0.2f);
                    float level = Mathf.Lerp(Mathf.Clamp01(sum / (to - from)), rest, _idle);
                    float peak = Mathf.Max(level, Mathf.Lerp(Mathf.Clamp01(top), rest + 0.12f, _idle));
                    float thrust = 0.04f * _bloom * (1f - 0.07f * i); // a kick pushes the whole crown out, the lows hardest
                    CrownEnd[i] = 1.18f + 0.2f * Mathf.Pow(level, 1.25f) + thrust;
                    CrownPeak[i] = 1.2f + 0.2f * Mathf.Pow(peak, 1.25f) + thrust;
                    CrownGain[i] = 0.6f + 0.65f * level + 0.25f * _bloom;
                }
            }

            public void Paint(Palette palette)
            {
                Heart = Lift(palette.Sample(1f), 0.85f);
                Lines = Lift(palette.Sample(2f / 3f), 0.8f);
                Weave = Lift(palette.Sample(0.5f), 0.72f);
                Petals = Lift(palette.Sample(1f / 3f), 0.88f);
                Undersides = Gold(palette);
                Tips = Color.Lerp(Heart, Color.white, 0.45f);
                for (int i = 0; i < Bars; i++) CrownColor[i] = Lift(palette.Sample(i / (float)(Bars - 1)), 0.75f);
            }

            float Breathe(float rate, float phase, float centre, float swing) => centre + swing * Mathf.Sin(_clock * rate + phase);

            // The stop of the palette nearest a gold hue, drawn toward gold and lifted until it shines like metal.
            // A palette with no warm stop (the cool ones, the greys) gives its palest stop, whitened.
            static Color Gold(Palette palette)
            {
                Color best = palette.Sample(1f);
                float bestScore = 0.05f;
                for (int k = 0; k < 7; k++)
                {
                    Color c = palette.Sample(k / 6f);
                    Color.RGBToHSV(c, out float h, out float s, out float v);
                    float off = Mathf.Abs(Mathf.DeltaAngle(h * 360f, 42f)) / 180f;
                    float score = (1f - off) * (1f - off) * Mathf.Min(1f, 1.6f * s) * (0.35f + 0.65f * v);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = c;
                    }
                }

                Color.RGBToHSV(best, out float hue, out float sat, out _);
                float degrees = hue * 360f;
                float away = Mathf.Abs(Mathf.DeltaAngle(degrees, 42f));
                if (bestScore > 0.3f && away < 45f)
                {
                    // A warm stop leans toward gold: orange loses its red and reads as metal instead of brick.
                    degrees = 42f + Mathf.DeltaAngle(42f, degrees) * 0.4f;
                    sat = Mathf.Min(sat, 0.92f);
                    return Lift(Color.HSVToRGB(Mathf.Repeat(degrees, 360f) / 360f, sat, 1f), 0.95f);
                }

                return Lift(Color.HSVToRGB(hue, sat * 0.6f, 1f), 0.95f);
            }

            // Raises a dark stop (deep red, navy, the greys of Mono) until it reads as light, keeping its hue.
            static Color Lift(Color c, float floor)
            {
                float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                if (max < floor && max > 0.001f)
                {
                    float k = floor / max;
                    c.r *= k;
                    c.g *= k;
                    c.b *= k;
                }
                c.a = 1f;
                return c;
            }

            // Mean level between two positions in the spectrum (0 = lowest band, 1 = highest).
            static float Average(AudioFeatures f, float from, float to)
            {
                int n = f.BandCount;
                if (n <= 0) return 0f;
                int first = Mathf.Clamp((int)(from * n), 0, n - 1);
                int end = Mathf.Clamp((int)(to * n), first + 1, n);
                float sum = 0f;
                for (int i = first; i < end; i++) sum += f.Bands[i];
                return Mathf.Clamp01(sum / (end - first));
            }

            static float Follow(float now, float target, float rise, float fall, float dt)
            {
                return now + (target - now) * (1f - Mathf.Exp(-(target > now ? rise : fall) * dt));
            }

            // A pointed petal from root to tip with a half width, as the two arcs PetalDistance wants.
            static Vector4 Arcs(float root, float tip, float halfWidth)
            {
                float halfLength = 0.5f * (tip - root);
                float arc = (halfLength * halfLength + halfWidth * halfWidth) / (2f * halfWidth);
                return new Vector4(root + halfLength, arc, arc - halfWidth, tip);
            }
        }
    }
}
