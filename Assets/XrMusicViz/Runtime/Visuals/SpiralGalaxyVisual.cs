using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A tilted two-armed spiral galaxy, 2.8 m across. Some 7,000 stars are one mesh of billboards that carry
    /// polar coordinates; the vertex shader turns them, the inner ones faster. Old disc stars orbit freely and
    /// light up as they cross an arm. Young stars ride the slowly turning pattern, stream off it, fade and are
    /// born there again, so the spiral never winds itself up. Under them lies one disc of gas and dust.
    /// The spectrum runs from the core (lows) to the rim (highs) and lifts the stars; a kick swells the core and
    /// sends a ring out through the disc; the mids swell the gas knots in the arms; the treble makes the outer
    /// stars glint. Two draw calls.
    /// </summary>
    public sealed class SpiralGalaxyVisual : VisualBase
    {
        const float HazeRadius = 1.5f;
        const float ArmStart = 0.17f;
        const float Winding = 2.75f;        // radians of arm per e-fold of radius: a pitch of 20 degrees
        const float SinPitch = 0.342f;
        const float LiftHeight = 0.24f;
        const float TiltDegrees = 50f;      // the disc leans its face toward the viewer
        const float RollDegrees = 12f;
        const int HazeMapSize = 256;
        const int BandCount = 48;           // GALAXY_BANDS in XrSpiralGalaxy.cginc
        const int WaveCount = 4;            // GALAXY_WAVES
        const float TwoPi = Mathf.PI * 2f;

        // The clock wraps after an hour. Every rate is a whole number of turns or cycles an hour, so nothing jumps.
        const double ClockWrap = 3600.0;
        const int PatternTurnsPerHour = 36; // the spiral turns once every 100 s

        static readonly int BandsId = Shader.PropertyToID("_Bands");
        static readonly int WavesId = Shader.PropertyToID("_Waves");
        static readonly int DriveId = Shader.PropertyToID("_Drive");
        static readonly int PatternId = Shader.PropertyToID("_Pattern");
        static readonly int ClockId = Shader.PropertyToID("_GalaxyClock");
        static readonly int WindingId = Shader.PropertyToID("_Winding");
        static readonly int ArmStartId = Shader.PropertyToID("_ArmStart");
        static readonly int LiftHeightId = Shader.PropertyToID("_LiftHeight");
        static readonly int HazeTexId = Shader.PropertyToID("_HazeTex");
        static readonly int HazeRadiusId = Shader.PropertyToID("_HazeRadius");
        static readonly int CoreId = Shader.PropertyToID("_ColorCore");
        static readonly int InnerId = Shader.PropertyToID("_ColorInner");
        static readonly int MidId = Shader.PropertyToID("_ColorMid");
        static readonly int RimId = Shader.PropertyToID("_ColorRim");
        static readonly int AccentId = Shader.PropertyToID("_ColorAccent");

        Drive _drive;
        Mesh _starMesh;
        Mesh _hazeMesh;
        Texture2D _hazeMap;
        Material _starMaterial;
        Material _hazeMaterial;

        public override string Name => "Spiral Galaxy";

        public override VisualFraming Framing => new VisualFraming(1.4f, 0f, 10f); // the disc; stray stars reach further

        protected override void OnBuild()
        {
            _drive = new Drive();

            Transform disc = new GameObject("Galaxy Disc").transform;
            disc.SetParent(Root, false);
            disc.localRotation = Quaternion.Euler(0f, 0f, RollDegrees) * Quaternion.Euler(-TiltDegrees, 0f, 0f);

            _hazeMaterial = MakeMaterial("XrMusicViz/SpiralGalaxyHaze", "Spiral Galaxy Haze");
            if (_hazeMaterial != null)
            {
                _hazeMap = MakeHazeMap();
                _hazeMesh = MakeHazeMesh();
                _hazeMaterial.SetTexture(HazeTexId, _hazeMap);
                _hazeMaterial.SetFloat(HazeRadiusId, HazeRadius);
                _hazeMaterial.SetFloat(LiftHeightId, LiftHeight);
                Attach(disc, "Gas and Dust", _hazeMesh, _hazeMaterial);
            }

            _starMaterial = MakeMaterial("XrMusicViz/SpiralGalaxy", "Spiral Galaxy Stars");
            if (_starMaterial != null)
            {
                _starMesh = MakeStarMesh();
                _starMaterial.SetFloat(WindingId, Winding);
                _starMaterial.SetFloat(ArmStartId, ArmStart);
                _starMaterial.SetFloat(LiftHeightId, LiftHeight);
                Attach(disc, "Stars", _starMesh, _starMaterial);
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_drive == null) return;
            _drive.Update(features, dt);

            // The ramp runs from its last stop in the core to its first at the rim.
            Color core = Brighten(Color.Lerp(palette.Sample(1f), Color.white, 0.3f), 1f);
            Color inner = Brighten(palette.Sample(2f / 3f), 0.85f);
            Color mid = Brighten(palette.Sample(1f / 3f), 0.8f);
            Color rim = Brighten(palette.Sample(0f), 0.8f);
            Color accent = Brighten(Color.Lerp(palette.Sample(0f), Color.white, 0.1f), 1f);

            Push(_hazeMaterial, core, inner, mid, rim, accent);
            Push(_starMaterial, core, inner, mid, rim, accent);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_starMesh);
            CreatureDraw.DestroyOwned(_hazeMesh);
            CreatureDraw.DestroyOwned(_hazeMap);
            CreatureDraw.DestroyOwned(_starMaterial);
            CreatureDraw.DestroyOwned(_hazeMaterial);
            _starMesh = null;
            _hazeMesh = null;
            _hazeMap = null;
            _starMaterial = null;
            _hazeMaterial = null;
            _drive = null;
        }

        void Push(Material material, Color core, Color inner, Color mid, Color rim, Color accent)
        {
            if (material == null) return;
            material.SetFloatArray(BandsId, _drive.Bands);
            material.SetVectorArray(WavesId, _drive.Waves);
            material.SetVector(DriveId, _drive.Levels);
            material.SetFloat(PatternId, _drive.Pattern);
            material.SetFloat(ClockId, _drive.Clock);
            material.SetColor(CoreId, core);
            material.SetColor(InnerId, inner);
            material.SetColor(MidId, mid);
            material.SetColor(RimId, rim);
            material.SetColor(AccentId, accent);
        }

        /// <summary>Lifts dim palette stops (deep blue, dark red, grey) until they read as light.</summary>
        static Color Brighten(Color c, float peak)
        {
            float top = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (top > 0.001f && top < peak) c *= peak / top;
            c.a = 1f;
            return c;
        }

        static Material MakeMaterial(string shaderName, string materialName)
        {
            Shader shader = Shader.Find(shaderName); // the shader is in Resources, so builds keep it
            if (shader != null) return new Material(shader) { name = materialName };
            Debug.LogError("XrMusicViz: shader " + shaderName + " is missing.");
            return null;
        }

        static void Attach(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        static Mesh MakeStarMesh()
        {
            StarField stars = StarField.Create();
            var mesh = new Mesh { name = "Spiral Galaxy Stars" };
            mesh.vertices = stars.Polar;
            mesh.SetUVs(0, stars.Quad);
            mesh.SetUVs(1, stars.Motion);
            mesh.SetUVs(2, stars.Look);
            mesh.colors = stars.Tint;
            mesh.triangles = stars.Triangles;
            // The shader places the stars, so the box is given, not measured. It must come after the triangles.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(3.2f, 1.2f, 3.2f));
            return mesh;
        }

        static Mesh MakeHazeMesh()
        {
            const int rings = 32;
            const int spokes = 72;
            var vertices = new Vector3[(rings + 1) * spokes];
            var triangles = new int[rings * spokes * 6];
            int w = 0;
            for (int ring = 0; ring <= rings; ring++)
            {
                float radius = HazeRadius * ring / rings;
                for (int s = 0; s < spokes; s++)
                {
                    float a = s * TwoPi / spokes;
                    int i = ring * spokes + s;
                    vertices[i] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                    if (ring == rings) continue;
                    int j = ring * spokes + (s + 1) % spokes;
                    triangles[w++] = i;
                    triangles[w++] = j;
                    triangles[w++] = i + spokes;
                    triangles[w++] = j;
                    triangles[w++] = j + spokes;
                    triangles[w++] = i + spokes;
                }
            }

            var mesh = new Mesh { name = "Spiral Galaxy Haze" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2f * HazeRadius, 0.4f, 2f * HazeRadius));
            return mesh;
        }

        static Texture2D MakeHazeMap()
        {
            var map = new Texture2D(HazeMapSize, HazeMapSize, TextureFormat.RGBA32, true, true) // mipmapped data, not colour
            {
                name = "Spiral Galaxy Haze Map",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            map.SetPixels32(HazePainter.Paint(HazeMapSize));
            map.Apply(true, true);
            return map;
        }

        /// <summary>The shape of the spiral, shared by the stars and the map. The shaders repeat the phase.</summary>
        static class Arms
        {
            /// <summary>Angle off the main arms in the pattern's frame: 0 and pi are on an arm.</summary>
            public static float Phase(float radius, float angle) => angle + Winding * Mathf.Log(Mathf.Max(radius, 0.03f) / ArmStart);

            /// <summary>The angle of an arm at a radius. Offset 0 and pi are the main arms.</summary>
            public static float Angle(float offset, float radius) => offset - Winding * Mathf.Log(radius / ArmStart);

            public static float Smooth(float from, float to, float x)
            {
                float t = Mathf.Clamp01((x - from) / (to - from));
                return t * t * (3f - 2f * t);
            }

            /// <summary>Dust lanes hug the inner edge of each main arm.</summary>
            public static float DustLane(float radius, float phase)
            {
                float lane = 0.5f + 0.5f * Mathf.Cos(2f * (phase + 0.55f));
                float narrow = lane * lane * lane;
                narrow = narrow * narrow * narrow; // ninth power
                return narrow * Smooth(0.2f, 0.34f, radius) * (1f - Smooth(0.9f, 1.3f, radius));
            }
        }

        /// <summary>Turns the analyzer's features into the shaders' uniforms. Allocation-free.</summary>
        sealed class Drive
        {
            const float WaveReach = 1.45f;

            public readonly float[] Bands = new float[BandCount];
            public readonly Vector4[] Waves = new Vector4[WaveCount];
            public Vector4 Levels; // _Drive: bass hit, mids, mid hit, treble
            public float Pattern;
            public float Clock;

            readonly float[] _age = new float[WaveCount];
            readonly float[] _strength = new float[WaveCount];
            readonly float[] _speed = new float[WaveCount];
            double _clock;
            int _next;
            float _bass;
            float _mid;
            float _midHit;
            float _treble;
            float _idle;
            float _seconds;
            float _sinceWave = 100f;

            public Drive()
            {
                for (int k = 0; k < WaveCount; k++)
                {
                    _age[k] = 100f;
                    _speed[k] = 1f;
                }
            }

            public void Update(AudioFeatures f, float dt)
            {
                dt = Mathf.Clamp(dt, 0f, 0.05f);
                _seconds += dt;
                _sinceWave += dt;
                _idle = Mathf.MoveTowards(_idle, f.Silent ? 1f : 0f, dt * 0.8f);

                // A build in the music turns the galaxy a little faster; it never jumps.
                _clock = (_clock + dt * (1.0 + 0.35 * Mathf.Clamp01(f.Energy))) % ClockWrap;
                Clock = (float)_clock;
                Pattern = (float)(_clock * PatternTurnsPerHour / ClockWrap % 1.0 * (System.Math.PI * 2.0));

                _bass = Follow(_bass, Mathf.Clamp01(Mathf.Max(f.BassHit, f.Bass * 0.35f)), dt, 30f, 9f);
                _mid = Follow(_mid, Mathf.Clamp01(f.Mid), dt, 14f, 5f);
                _midHit = Follow(_midHit, Mathf.Clamp01(f.MidHit), dt, 25f, 8f);
                _treble = Follow(_treble, Mathf.Clamp01(f.Treble * 0.6f + f.TrebleHit * 0.8f), dt, 25f, 6f);

                float breath = 0.5f + 0.5f * Mathf.Sin(_seconds * 1.3f);
                Levels = new Vector4(
                    Mathf.Lerp(_bass, 0.35f * breath, _idle),
                    Mathf.Lerp(_mid, 0.35f + 0.15f * Mathf.Sin(_seconds * 0.7f), _idle),
                    _midHit * (1f - _idle),
                    Mathf.Lerp(_treble, 0.3f, _idle));

                // The analyzer's top eighth is nearly silent in most music, so the rim reads just below it.
                int n = f.BandCount;
                for (int i = 0; i < BandCount; i++)
                {
                    float raw = n > 0 ? f.Bands[i * n * 7 / (BandCount * 8)] : 0f;
                    float level = Mathf.Clamp01((raw - 0.1f) / 0.85f);
                    // In silence a slow swell travels from the core out to the rim.
                    float swell = 0.36f + 0.16f * Mathf.Sin(_seconds * 1.1f - i * 0.2f);
                    Bands[i] = Follow(Bands[i], Mathf.Lerp(level, swell, _idle), dt, 28f, 7f);
                }

                // One-frame flags only start things; the rings then carry the light smoothly.
                if (f.Beat && !f.Silent) Launch(0.55f + 0.45f * Mathf.Clamp01(f.BeatStrength), 1.3f);
                else if (_idle > 0.9f && _sinceWave > 5f) Launch(0.32f, 0.5f);

                for (int k = 0; k < WaveCount; k++)
                {
                    _age[k] += dt;
                    float travel = _speed[k] * _age[k];
                    float t = travel / WaveReach;
                    float amplitude = t < 1f ? _strength[k] * Mathf.Clamp01(_age[k] / 0.07f) * (1f - t * t * t) : 0f;
                    Waves[k] = new Vector4(0.05f + travel, amplitude, 1f / (0.065f + 0.055f * Mathf.Clamp01(t)), 0f);
                }
            }

            void Launch(float strength, float speed)
            {
                _age[_next] = 0f;
                _strength[_next] = strength;
                _speed[_next] = speed;
                _next = (_next + 1) % WaveCount;
                _sinceWave = 0f;
            }

            static float Follow(float value, float target, float dt, float rise, float fall)
            {
                return value + (target - value) * (1f - Mathf.Exp(-(target > value ? rise : fall) * dt));
            }
        }

        /// <summary>Lays out every star once. XrSpiralGalaxy.shader says what each vertex channel means.</summary>
        sealed class StarField
        {
            const int MainArmStars = 1550;  // each of two
            const int MinorArmStars = 240;  // each of two fainter arms between them
            const int DiscStars = 2100;
            const int BulgeStars = 620;
            const int BarStars = 260;
            const int HaloStars = 230;
            const int ClusterCount = 6;
            const int ClusterStars = 14;
            const int KnotCount = 130;      // each a soft cloud and the hot little cluster inside it
            const int FlareCount = 64;
            const int GlowCount = 3;
            const int Total = 2 * (MainArmStars + MinorArmStars) + DiscStars + BulgeStars + BarStars + HaloStars
                + ClusterCount * ClusterStars + 2 * KnotCount + FlareCount + GlowCount;

            const float Free = 0f;          // orbits
            const float Lit = 0.5f;         // orbits, and brightens while crossing an arm
            const float Rider = 1f;         // keeps its place in the turning pattern

            public readonly Vector3[] Polar = new Vector3[Total * 4];
            public readonly Vector4[] Quad = new Vector4[Total * 4];
            public readonly Vector4[] Motion = new Vector4[Total * 4];
            public readonly Vector4[] Look = new Vector4[Total * 4];
            public readonly Color[] Tint = new Color[Total * 4];
            public readonly int[] Triangles = new int[Total * 6];

            readonly System.Random _random = new System.Random(5194);
            int _count;

            struct Star
            {
                public float Radius, Angle, Height, Size;
                public float Spin, Mode, LifeRate, Glints;
                public float Soft, Rays, Lift, Core;
                public float White, Gain, Accent, Mid;
            }

            public static StarField Create()
            {
                var field = new StarField();
                field.CoreGlow();
                field.Bulge();
                field.Bar();
                field.Arm(0f, MainArmStars, ArmStart, 1.37f, 0.02f, 1f);
                field.Arm(Mathf.PI, MainArmStars, ArmStart, 1.37f, 0.02f, 1f);
                field.Arm(Mathf.PI * 0.5f, MinorArmStars, 0.45f, 1.32f, 0.045f, 0.6f);
                field.Arm(Mathf.PI * 1.5f, MinorArmStars, 0.45f, 1.32f, 0.045f, 0.6f);
                field.Disc();
                field.Halo();
                field.GlobularClusters();
                field.GasKnots();
                field.Flares();
                return field;
            }

            // Hot centre, warm bulge, wide faint bloom.
            void CoreGlow()
            {
                Add(new Star { Size = 0.15f, Soft = 1f, Core = 1f, White = 0.65f, Gain = 0.9f });
                Add(new Star { Size = 0.4f, Soft = 1f, Core = 1f, White = 0.15f, Gain = 0.36f });
                Add(new Star { Size = 0.95f, Soft = 1f, Core = 1f, Gain = 0.09f });
            }

            void Bulge()
            {
                for (int i = 0; i < BulgeStars; i++)
                {
                    float x = Gauss() * 0.095f;
                    float z = Gauss() * 0.095f;
                    float radius = Mathf.Sqrt(x * x + z * z);
                    Add(new Star
                    {
                        Radius = radius,
                        Angle = Mathf.Atan2(z, x),
                        Height = Gauss() * 0.06f,
                        Size = Next(0.009f, 0.012f) + 0.016f * Mathf.Pow(Next(), 3f),
                        Spin = Orbit(radius),
                        Mode = Free,
                        Glints = Next(0.8f, 2f),
                        Lift = 0.3f,
                        Core = 1f,
                        White = 0.35f * Mathf.Exp(-radius / 0.1f) + Next(0f, 0.1f),
                        Gain = Next(0.22f, 0.58f)
                    });
                }
            }

            // A short bar from whose ends the two arms start.
            void Bar()
            {
                for (int i = 0; i < BarStars; i++)
                {
                    float x = Gauss() * 0.11f;
                    float z = Gauss() * 0.036f;
                    Add(new Star
                    {
                        Radius = Mathf.Sqrt(x * x + z * z),
                        Angle = Mathf.Atan2(z, x),
                        Height = Gauss() * 0.025f,
                        Size = Next(0.009f, 0.012f) + 0.012f * Mathf.Pow(Next(), 3f),
                        Mode = Rider,
                        Glints = Next(0.8f, 2f),
                        Lift = 0.4f,
                        Core = 0.6f,
                        White = Next(0f, 0.2f),
                        Gain = Next(0.25f, 0.55f),
                        Mid = 0.2f
                    });
                }
            }

            // Young stars on a log spiral. They drift off it at their own orbital speed while they live.
            void Arm(float offset, int count, float from, float to, float width, float brightness)
            {
                float pattern = Snap(PatternTurnsPerHour * 0.1f);
                for (int i = 0; i < count; i++)
                {
                    float radius = from + (to - from) * Mathf.Pow(Next(), 1.08f);
                    float across = Gauss();
                    float off = across * (width + 0.045f * radius) / (radius * SinPitch); // metres across, as radians
                    radius += Gauss() * 0.012f;
                    float spine = Mathf.Max(0.25f, 1f - 0.13f * across * across); // brightest along the middle
                    float lane = Arms.DustLane(radius, offset + off);
                    bool giant = Next() < 0.14f;
                    Add(new Star
                    {
                        Radius = radius,
                        Angle = Arms.Angle(offset, radius) + off,
                        Height = Gauss() * (0.01f + 0.022f * Mathf.Exp(-radius / 0.35f)),
                        Size = Next(0.012f, 0.017f) + 0.018f * Mathf.Pow(Next(), 4f),
                        Spin = (Orbit(radius) - pattern) * 0.55f,
                        Mode = Rider,
                        LifeRate = _random.Next(230, 331) / (float)ClockWrap,
                        Glints = Next(0.8f, 2.2f),
                        Lift = 1f,
                        White = giant ? Next(0.55f, 0.85f) : Next(0f, 0.1f),
                        Gain = brightness * Next(0.5f, 1f) * spine * (1f - 0.65f * lane) * (giant ? 1.3f : 1f),
                        Accent = !giant && Next() < 0.07f ? 0.9f : 0f,
                        Mid = 0.4f
                    });
                }
            }

            // The old exponential disc between and under the arms.
            void Disc()
            {
                for (int i = 0; i < DiscStars; i++)
                {
                    float radius;
                    do radius = -0.34f * Mathf.Log((1f - Next()) * (1f - Next()));
                    while (!(radius >= 0.05f && radius <= 1.42f));
                    Add(new Star
                    {
                        Radius = radius,
                        Angle = Next(0f, TwoPi),
                        Height = Gauss() * (0.016f + 0.03f * Mathf.Exp(-radius / 0.25f)),
                        Size = Next(0.01f, 0.013f) + 0.012f * Mathf.Pow(Next(), 3f),
                        Spin = Orbit(radius),
                        Mode = Lit,
                        Glints = Next(0.8f, 2.2f),
                        Lift = 0.75f,
                        White = Next(0f, 0.12f),
                        Gain = Next(0.22f, 0.55f),
                        Mid = 0.15f
                    });
                }
            }

            // A sparse flattened sphere of far stars, for depth as the head moves.
            void Halo()
            {
                for (int i = 0; i < HaloStars; i++)
                {
                    float up = Next(-1f, 1f);
                    float distance = 0.35f + 1.2f * Mathf.Pow(Next(), 0.8f);
                    Add(new Star
                    {
                        Radius = distance * Mathf.Sqrt(Mathf.Max(0f, 1f - up * up)),
                        Angle = Next(0f, TwoPi),
                        Height = distance * up * 0.36f,
                        Size = Next(0.008f, 0.011f) + 0.013f * Mathf.Pow(Next(), 4f),
                        Spin = Snap(Next(0.8f, 1.8f)),
                        Mode = Free,
                        Glints = Next(0.6f, 1.8f),
                        White = Next(0f, 0.4f),
                        Gain = Next(0.15f, 0.48f)
                    });
                }
            }

            void GlobularClusters()
            {
                for (int k = 0; k < ClusterCount; k++)
                {
                    float centre = Next(0.4f, 1.2f);
                    float around = (k + Next(-0.25f, 0.25f)) * TwoPi / ClusterCount;
                    float above = (k % 2 == 0 ? 1f : -1f) * Next(0.17f, 0.34f);
                    float spin = Orbit(centre * 1.6f); // one speed for the whole cluster, so it holds together
                    for (int i = 0; i < ClusterStars; i++)
                    {
                        float x = centre * Mathf.Cos(around) + Gauss() * 0.022f;
                        float z = centre * Mathf.Sin(around) + Gauss() * 0.022f;
                        Add(new Star
                        {
                            Radius = Mathf.Sqrt(x * x + z * z),
                            Angle = Mathf.Atan2(z, x),
                            Height = above + Gauss() * 0.022f,
                            Size = Next(0.009f, 0.018f),
                            Spin = spin,
                            Mode = Free,
                            Glints = Next(0.6f, 1.8f),
                            White = Next(0.1f, 0.4f),
                            Gain = Next(0.25f, 0.6f)
                        });
                    }
                }
            }

            // Star-forming clouds strung along the arms: the mids' own layer.
            void GasKnots()
            {
                for (int i = 0; i < KnotCount; i++)
                {
                    float offset = i % 2 * Mathf.PI + (i % 9 == 4 ? Mathf.PI * 0.5f : 0f);
                    float radius = Next(0.27f, 1.2f);
                    float angle = Arms.Angle(offset, radius) + (Gauss() * 0.02f + 0.008f) / (radius * SinPitch);
                    float height = Gauss() * 0.012f;
                    Add(new Star
                    {
                        Radius = radius,
                        Angle = angle,
                        Height = height,
                        Size = 0.055f + 0.09f * Next() * Next(),
                        Mode = Rider,
                        Soft = 1f,
                        Lift = 0.6f,
                        White = 0.04f,
                        Gain = Next(0.09f, 0.2f),
                        Accent = i % 5 == 0 ? 0.35f : 1f,
                        Mid = 1f
                    });
                    Add(new Star
                    {
                        Radius = radius,
                        Angle = angle + Gauss() * 0.012f / radius,
                        Height = height,
                        Size = Next(0.017f, 0.03f),
                        Mode = Rider,
                        Glints = Next(0.8f, 2.2f),
                        Lift = 0.6f,
                        White = 0.4f,
                        Gain = Next(0.45f, 0.85f),
                        Accent = 0.45f,
                        Mid = 0.8f
                    });
                }
            }

            // A few bright outer stars with rays: the treble's own layer.
            void Flares()
            {
                for (int i = 0; i < FlareCount; i++)
                {
                    bool onArm = i % 3 != 0;
                    float radius = Next(0.55f, 1.35f);
                    float angle = onArm
                        ? Arms.Angle(i % 2 * Mathf.PI, radius) + Gauss() * 0.05f / (radius * SinPitch)
                        : Next(0f, TwoPi);
                    Add(new Star
                    {
                        Radius = radius,
                        Angle = angle,
                        Height = Gauss() * 0.045f,
                        Size = Next(0.075f, 0.13f),
                        Spin = onArm ? 0f : Orbit(radius),
                        Mode = onArm ? Rider : Free,
                        Glints = Next(0.5f, 1.5f),
                        Rays = 1f,
                        Lift = 0.9f,
                        White = Next(0.35f, 0.65f),
                        Gain = Next(0.3f, 0.7f)
                    });
                }
            }

            void Add(in Star star)
            {
                float seed = Next();
                int v = _count * 4;
                for (int c = 0; c < 4; c++)
                {
                    float x = c == 1 || c == 2 ? 1f : -1f;
                    float y = c >= 2 ? 1f : -1f;
                    Polar[v + c] = new Vector3(star.Radius, star.Angle, star.Height);
                    Quad[v + c] = new Vector4(x, y, star.Size, seed);
                    Motion[v + c] = new Vector4(star.Spin, star.Mode, star.LifeRate, star.Glints);
                    Look[v + c] = new Vector4(star.Soft, star.Rays, star.Lift, star.Core);
                    Tint[v + c] = new Color(star.White, star.Gain * 0.5f, star.Accent, star.Mid);
                }

                int t = _count * 6;
                Triangles[t] = v;
                Triangles[t + 1] = v + 2;
                Triangles[t + 2] = v + 1;
                Triangles[t + 3] = v;
                Triangles[t + 4] = v + 3;
                Triangles[t + 5] = v + 2;
                _count++;
            }

            /// <summary>Orbital speed in radians a second: 12 degrees a second at the arms' root, 4 at the rim.</summary>
            static float Orbit(float radius) => Snap(17f / (1f + radius / 0.4f));

            /// <summary>Degrees a second as radians a second, rounded to whole turns an hour.</summary>
            static float Snap(float degreesPerSecond) => Mathf.Round(degreesPerSecond * 10f) * (TwoPi / (float)ClockWrap);

            float Next() => (float)_random.NextDouble();

            float Next(float from, float to) => from + (to - from) * Next();

            /// <summary>Normal deviate, cut off so no star strays far.</summary>
            float Gauss()
            {
                double u = 1.0 - _random.NextDouble();
                double v = _random.NextDouble();
                double g = System.Math.Sqrt(-2.0 * System.Math.Log(u)) * System.Math.Cos(2.0 * System.Math.PI * v);
                return Mathf.Clamp((float)g, -2.5f, 2.5f);
            }
        }

        /// <summary>Paints the gas and dust map, in the pattern's own frame. Kept, so only the first build waits.</summary>
        static class HazePainter
        {
            static Color32[] _painted;

            public static Color32[] Paint(int size)
            {
                if (_painted != null && _painted.Length == size * size) return _painted;
                var pixels = new Color32[size * size];
                for (int j = 0; j < size; j++)
                {
                    float z = ((j + 0.5f) / size * 2f - 1f) * HazeRadius;
                    for (int i = 0; i < size; i++)
                    {
                        float x = ((i + 0.5f) / size * 2f - 1f) * HazeRadius;
                        float radius = Mathf.Sqrt(x * x + z * z);
                        if (radius < 1.42f) pixels[j * size + i] = Texel(radius, Mathf.Atan2(z, x)); // beyond stays clear
                    }
                }

                _painted = pixels;
                return pixels;
            }

            static Color32 Texel(float radius, float angle)
            {
                float phase = Arms.Phase(radius, angle);
                // Noise sampled in the unwound frame stretches into filaments that follow the arms.
                float u = radius * Mathf.Cos(phase);
                float w = radius * Mathf.Sin(phase);
                float clumps = Fbm(u * 6f + 11f, w * 6f + 3f);
                float grain = Fbm(u * 15f - 7f, w * 15f + 19f);

                float twoArms = 0.5f + 0.5f * Mathf.Cos(2f * phase + (clumps - 0.5f) * 1.6f);
                float major = twoArms * twoArms * twoArms;
                float between = (1f - twoArms) * (1f - twoArms);
                between *= between;
                float minor = between * between * Arms.Smooth(0.35f, 0.65f, radius);
                float envelope = Arms.Smooth(0.07f, 0.24f, radius) * (1f - Arms.Smooth(0.85f, 1.42f, radius));
                float billow = Arms.Smooth(0.28f, 0.72f, clumps);

                float gas = envelope * (major * (0.2f + 1.1f * billow) + minor * 0.45f * (0.2f + billow) + 0.06f)
                    * (0.4f + 1.2f * grain);
                float knots = envelope * major * Arms.Smooth(0.52f, 0.76f, grain) * Arms.Smooth(0.4f, 0.7f, clumps) * 1.8f;
                float lane = Arms.DustLane(radius, phase + (grain - 0.5f) * 0.9f) * (0.2f + 1.3f * billow);
                float glow = Mathf.Exp(-radius / 0.27f) + 0.12f * (1f - Arms.Smooth(0.5f, 1.35f, radius));
                glow *= 1f - Arms.Smooth(1.05f, 1.4f, radius); // gone before the cut-off, so the disc has no rim
                return new Color32(Quantize(gas), Quantize(knots), Quantize(lane), Quantize(glow));
            }

            static byte Quantize(float v) => (byte)(Mathf.Clamp01(v) * 255f + 0.5f);

            // Three octaves: a fourth would be finer than the map's texels.
            static float Fbm(float x, float y)
            {
                float sum = 0.5f * Noise(x, y)
                    + 0.25f * Noise(x * 2.03f + 17.3f, y * 2.03f + 9.1f)
                    + 0.125f * Noise(x * 4.12f + 52.4f, y * 4.12f + 27.6f);
                return sum / 0.875f;
            }

            static float Noise(float x, float y)
            {
                int xi = (int)x;
                int yi = (int)y;
                if (x < xi) xi--;
                if (y < yi) yi--;
                float fx = x - xi;
                float fy = y - yi;
                fx = fx * fx * (3f - 2f * fx);
                fy = fy * fy * (3f - 2f * fy);
                float a = Lattice(xi, yi);
                float b = Lattice(xi, yi + 1);
                float near = a + (Lattice(xi + 1, yi) - a) * fx;
                float far = b + (Lattice(xi + 1, yi + 1) - b) * fx;
                return near + (far - near) * fy;
            }

            static float Lattice(int x, int y)
            {
                unchecked
                {
                    uint h = ((uint)x * 0x27d4eb2du) ^ ((uint)y * 0x165667b1u);
                    h = (h ^ (h >> 15)) * 0x2c1b3c6du;
                    h ^= h >> 13;
                    return (h & 0xffffffu) * (1f / 16777215f);
                }
            }
        }
    }
}
