using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A floating pool of light seen from a little below: a shallow bowl of glowing, lit water. A kick pushes the
    /// middle of the bowl out, floods the water with light, sends a ring of light to the rim and drops a big wave
    /// in the middle; mid and treble onsets drop smaller ones further out, and the spectrum holds standing rings
    /// by radius (lows in the middle, highs at the rim). The waves are summed on the GPU (XrRipplePoolWaves.cginc),
    /// so the CPU only ages the drops and the kicks. Two draw calls: the water and the spray.
    /// </summary>
    public sealed class RipplePoolVisual : VisualBase
    {
        // These five match XrRipplePoolWaves.cginc.
        const float Radius = 1.5f;
        const int Ripples = 12;
        const int ProfileSamples = 32;
        const int RampStops = 8;
        const int Droplets = 28;

        const int RadialSegments = 112;
        const int Sectors = 256;
        const float Apron = 0.06f; // mesh past the rim, for the rim's glow
        const int Glints = 180;
        const int Motes = 110;

        const int Spare = 3;              // slots a busy passage leaves free (see MakeRoom)
        const float LeaveSeconds = 0.3f;  // how long a wave takes to fade out early
        const float SplashSeconds = 0.35f;

        const float ViewAngle = 38f;      // degrees above the water's plane the flat screen sees it from
        const float MaxTilt = 26f;
        const float DefaultTilt = 10f;

        const int Bass = 0;
        const int Mid = 1;
        const int Treble = 2;

        // By voice: bass, mid, treble.
        // Gentler than they were, and longer: a steep, short wave tears the mesh into stairs, and the lit surface
        // carries the shape of the water better than height does.
        static readonly float[] Height = { 0.088f, 0.04f, 0.024f };
        static readonly float[] Wavelength = { 0.62f, 0.33f, 0.21f };
        static readonly float[] Speed = { 1f, 0.7f, 0.52f };
        static readonly float[] Life = { 2.8f, 2.2f, 1.5f };
        static readonly float[] Light = { 1f, 0.9f, 0.8f };
        static readonly float[] Splash = { 1f, 0.55f, 0.32f };
        static readonly float[] Weight = { 1f, 0.7f, 0.5f }; // how much a voice is missed if cut short

        static readonly int RippleAId = Shader.PropertyToID("_PoolRippleA");
        static readonly int RippleBId = Shader.PropertyToID("_PoolRippleB");
        static readonly int RippleCId = Shader.PropertyToID("_PoolRippleC");
        static readonly int RampId = Shader.PropertyToID("_PoolRamp");
        static readonly int ProfileId = Shader.PropertyToID("_PoolProfile");
        static readonly int BreathId = Shader.PropertyToID("_PoolBreath");
        static readonly int TurnId = Shader.PropertyToID("_PoolTurn");
        static readonly int GainId = Shader.PropertyToID("_PoolGain");
        static readonly int SpokeLightId = Shader.PropertyToID("_PoolSpokeLight");
        static readonly int CentreGlowId = Shader.PropertyToID("_PoolCentreGlow");
        static readonly int RimId = Shader.PropertyToID("_PoolRim");
        static readonly int GlintId = Shader.PropertyToID("_PoolGlint");
        static readonly int ClockId = Shader.PropertyToID("_PoolClock");
        static readonly int SparkleId = Shader.PropertyToID("_PoolSparkle");
        static readonly int EnergyId = Shader.PropertyToID("_PoolEnergy");
        static readonly int KickId = Shader.PropertyToID("_PoolKick");
        static readonly int PushId = Shader.PropertyToID("_PoolPush");
        static readonly int FloodId = Shader.PropertyToID("_PoolFlood");

        struct Drop
        {
            public bool Live;
            public int Voice;
            public float X;
            public float Z;
            public float Age;
            public float Strength;
            public float Hue; // -0.5..0.5, so neighbouring mid drops differ a little
            public bool Leaving;
            public float Keep; // 1, falling to 0 once the wave is leaving early
        }

        readonly Drop[] _drops = new Drop[Ripples];
        readonly Vector4[] _rippleA = new Vector4[Ripples];
        readonly Vector4[] _rippleB = new Vector4[Ripples];
        readonly Vector4[] _rippleC = new Vector4[Ripples];
        readonly Vector4[] _ramp = new Vector4[RampStops];
        readonly float[] _profile = new float[ProfileSamples];

        Transform _pool;
        Mesh _waterMesh;
        Mesh _sprayMesh;
        Material _water;
        Material _spray;
        float _clock;
        float _breath;
        float _turn;
        float _idle;
        float _idleWait;
        float _settled;
        int _midCount;
        int _trebleCount;
        int _idleCount;
        float _kickAge;       // seconds since the last kick, and the one before it
        float _kickStrength;
        float _lastAge;
        float _lastStrength;
        float _push;

        public override string Name => "Ripple Pool";

        // The flat camera looks up 28 degrees, and Settle() tips the bowl toward it (about 18 degrees at the usual
        // distance) until it is seen from ViewAngle. The box is what the pool takes up seen from the front, wider
        // than it is tall. CenterY lowers the pool under the point the camera aims at, which lets the camera come in
        // until the pool fills the screen instead of the sphere around it. A viewer looking up from under it (a
        // headset) would find it that much too low, so the water shader raises it again for them (XrPoolLift).
        public override VisualFraming Framing => new VisualFraming(1.62f, 0.55f, 28f, StagePlacement.Floating, 1.95f, 1.5f, 0.1f);

        protected override void OnBuild()
        {
            System.Array.Clear(_drops, 0, _drops.Length);
            System.Array.Clear(_profile, 0, _profile.Length);
            _clock = 0f;
            _breath = 0f;
            _turn = 0f;
            _idle = 0f;
            _idleWait = 0.6f;
            _settled = 0f;
            _midCount = 0;
            _trebleCount = 0;
            _idleCount = 0;
            _kickAge = _lastAge = 10f;
            _kickStrength = _lastStrength = 0f;
            _push = 0f;

            _pool = new GameObject("Pool").transform;
            _pool.SetParent(Root, false);
            _pool.localRotation = Quaternion.Euler(DefaultTilt, 0f, 0f);

            _water = Create("XrMusicViz/RipplePool", "Ripple Pool Water");
            _spray = Create("XrMusicViz/RipplePoolSpray", "Ripple Pool Spray");
            _waterMesh = BuildWater();
            _sprayMesh = BuildSpray();
            Place("Water", _waterMesh, _water);
            Place("Spray", _sprayMesh, _spray);

            // Rings already on the water, so the first frame is alive.
            _drops[Spawn(Bass, 0f, 0f, 0.7f)].Age = 0.8f;
            _drops[Spawn(Mid, -0.62f, -0.35f, 0.8f)].Age = 0.45f;
            _drops[Spawn(Treble, 0.9f, 0.55f, 0.8f)].Age = 0.3f;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_water == null || _spray == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _clock = Mathf.Repeat(_clock + dt, 3600f);
            Settle(dt);

            bool silent = features.Silent;
            _idle = Mathf.MoveTowards(_idle, silent ? 1f : 0f, dt * (silent ? 0.7f : 4f));

            for (int i = 0; i < Ripples; i++)
            {
                if (!_drops[i].Live) continue;
                _drops[i].Age += dt;
                if (_drops[i].Leaving) _drops[i].Keep -= dt / LeaveSeconds;
                if (_drops[i].Age >= Life[_drops[i].Voice] || _drops[i].Keep <= 0f) _drops[i].Live = false;
            }

            _kickAge = Mathf.Min(_kickAge + dt, 10f);
            _lastAge = Mathf.Min(_lastAge + dt, 10f);
            if (features.Beat)
            {
                float strength = 0.7f + 0.3f * Mathf.Clamp01(features.BeatStrength);
                Spawn(Bass, 0f, 0f, strength);
                Kick(strength);
            }
            // Mids land in the middle ground and highs out by the rim, like the standing rings.
            if (features.MidBeat) DropAt(Mid, _midCount++, 0.45f, 0.98f, 0.65f + 0.35f * Mathf.Clamp01(features.MidHit));
            if (features.TrebleBeat) DropAt(Treble, _trebleCount++, 0.9f, 1.3f, 0.65f + 0.35f * Mathf.Clamp01(features.TrebleHit));
            if (silent) Idle(dt);
            MakeRoom();

            ShapeStandingRings(features, dt);
            Upload(features, palette, dt);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_waterMesh);
            CreatureDraw.DestroyOwned(_sprayMesh);
            CreatureDraw.DestroyOwned(_water);
            CreatureDraw.DestroyOwned(_spray);
            _waterMesh = null;
            _sprayMesh = null;
            _water = null;
            _spray = null;
            _pool = null;
        }

        // The stage may hang level or tipped, with the viewer far below it or nearly beside it. As the pool
        // appears (the first half second), tip it so its underside shows at ViewAngle degrees; then leave it.
        void Settle(float dt)
        {
            if (_settled > 0.5f) return;
            _settled += dt;
            Camera view = Camera.main;
            if (view == null) return;
            Vector3 eye = Root.InverseTransformPoint(view.transform.position);
            float level = Mathf.Sqrt(eye.x * eye.x + eye.z * eye.z);
            if (level * level + eye.y * eye.y < 0.25f) return;
            float below = Mathf.Atan2(-eye.y, level) * Mathf.Rad2Deg;
            _pool.localRotation = Quaternion.Euler(Mathf.Clamp(ViewAngle - below, 0f, MaxTilt), 0f, 0f);
        }

        void DropAt(int voice, int count, float inner, float outer, float strength)
        {
            int n = count % 4096;
            // Golden angle around, golden ratio outward: never the same spot twice in a row.
            float angle = n * 2.399963f + voice * 2.1f;
            float r = Mathf.Lerp(inner, outer, Mathf.Repeat(n * 0.618034f + voice * 0.37f, 1f));
            int slot = Spawn(voice, Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, strength);
            _drops[slot].Hue = Mathf.Repeat(n * 0.754877f, 1f) - 0.5f;
        }

        /// <summary>Takes a free slot, or the one whose wave has the least left to show.</summary>
        int Spawn(int voice, float x, float z, float strength)
        {
            int slot = 0;
            float least = float.MaxValue;
            for (int i = 0; i < Ripples; i++)
            {
                if (!_drops[i].Live)
                {
                    slot = i;
                    break;
                }

                float left = Worth(_drops[i]);
                if (left >= least) continue;
                least = left;
                slot = i;
            }

            _drops[slot] = new Drop { Live = true, Voice = voice, X = x, Z = z, Strength = strength, Keep = 1f };
            return slot;
        }

        // A busy passage wants more waves than there are slots. A few are kept free by letting the
        // faintest waves fade out early, so a new one does not have to cut an old one off in view.
        void MakeRoom()
        {
            int staying = 0;
            for (int i = 0; i < Ripples; i++)
            {
                if (_drops[i].Live && !_drops[i].Leaving) staying++;
            }

            for (; staying > Ripples - Spare; staying--)
            {
                int faintest = 0;
                float least = float.MaxValue;
                for (int i = 0; i < Ripples; i++)
                {
                    if (!_drops[i].Live || _drops[i].Leaving) continue;
                    // Not one that is still splashing, if any other will do.
                    float left = Worth(_drops[i]) + (_drops[i].Age < SplashSeconds ? 10f : 0f);
                    if (left >= least) continue;
                    least = left;
                    faintest = i;
                }

                _drops[faintest].Leaving = true;
            }
        }

        static float Worth(Drop drop) => Weight[drop.Voice] * drop.Strength * Fade(drop);

        static float Fade(Drop drop)
        {
            float left = Mathf.Clamp01(1f - drop.Age / Life[drop.Voice]);
            return left * left * (3f - 2f * left) * Mathf.Clamp01(drop.Keep);
        }

        // A kick: the middle of the bowl is pushed out, the water floods with light and a ring runs out to the rim.
        // Only the last two are kept; by the time a third arrives the first has long since left the pool.
        void Kick(float strength)
        {
            _lastAge = _kickAge;
            _lastStrength = _kickStrength;
            _kickAge = 0f;
            _kickStrength = strength;
        }

        // In silence a soft drop falls now and then, so the water is never still.
        void Idle(float dt)
        {
            _idleWait -= dt;
            if (_idleWait > 0f) return;
            _idleWait = 1.7f;
            _idleCount = (_idleCount + 1) % 3000;
            if (_idleCount % 3 == 0)
            {
                Spawn(Bass, 0f, 0f, 0.32f);
                Kick(0.3f);
            }
            else DropAt(Mid, _idleCount, 0.35f, 1.05f, 0.5f);
        }

        void ShapeStandingRings(AudioFeatures features, float dt)
        {
            int bands = features.BandCount;
            if (bands <= 0) return;
            float blend = CoreMath.SmoothingFactor(dt, 0.05f);
            for (int i = 0; i < ProfileSamples; i++)
            {
                int b = Mathf.RoundToInt(i / (float)(ProfileSamples - 1) * (bands - 1));
                float level = Mathf.Clamp01(0.25f * features.Bands[Mathf.Max(b - 1, 0)] + 0.5f * features.Bands[b]
                                            + 0.25f * features.Bands[Mathf.Min(b + 1, bands - 1)]);
                level *= Mathf.Sqrt(level); // more contrast between loud and quiet rings
                float rest = 0.2f + 0.13f * Mathf.Sin(i * 0.55f - _clock * 1.1f);
                _profile[i] += (Mathf.Lerp(level, rest, _idle) - _profile[i]) * blend;
            }
        }

        void Upload(AudioFeatures features, Palette palette, float dt)
        {
            Color bass = Bright(palette.Sample(0f));
            Color treble = Bright(palette.Sample(1f));
            for (int i = 0; i < Ripples; i++)
            {
                Drop drop = _drops[i];
                if (!drop.Live)
                {
                    _rippleA[i] = Vector4.zero;
                    _rippleB[i] = new Vector4(1f, 0f, 0f, 0f);
                    _rippleC[i] = Vector4.zero;
                    continue;
                }

                int voice = drop.Voice;
                float presence = drop.Strength * Fade(drop) * Mathf.Clamp01(drop.Age / 0.07f);
                _rippleA[i] = new Vector4(drop.X, drop.Z, drop.Age, Height[voice] * presence);
                _rippleB[i] = new Vector4(Mathf.PI * 2f / Wavelength[voice], Speed[voice], Light[voice] * presence,
                    Splash[voice] * drop.Strength);
                Color color = voice == Bass ? bass : voice == Treble ? treble : Bright(palette.Sample(0.5f + 0.16f * drop.Hue));
                Vector4 tint = Linear(color);
                tint.w = drop.Keep; // the splash fades with an early wave too
                _rippleC[i] = tint;
            }

            for (int i = 0; i < RampStops; i++)
            {
                _ramp[i] = Linear(Bright(palette.Sample(Mathf.Lerp(0.12f, 0.8f, i / (float)(RampStops - 1)))));
            }

            float energy = Mathf.Lerp(features.Energy, 0.35f, _idle);
            _breath = Mathf.Repeat(_breath + dt * Mathf.PI * 2f * Mathf.Lerp(0.4f + 0.5f * features.Energy, 0.22f, _idle), Mathf.PI * 2f);
            _turn = Mathf.Repeat(_turn + dt * 0.045f, Mathf.PI * 2f); // under 3 degrees a second

            // The push eases in over a few frames, then falls back with the kick.
            float push = _kickStrength * Mathf.Exp(-_kickAge * 6.5f);
            _push += (push - _push) * (1f - Mathf.Exp(-dt * 45f));
            float flood = Mathf.Clamp01(_kickStrength * Mathf.Exp(-_kickAge * 4.5f) + _lastStrength * Mathf.Exp(-_lastAge * 4.5f));

            Share(_water);
            _water.SetFloat(FloodId, flood);
            _water.SetFloat(TurnId, _turn);
            _water.SetFloat(GainId, 0.85f + 0.3f * Mathf.Lerp(features.Loudness, 0.4f, _idle));
            // The mids light the spokes; the kick glows in the middle.
            _water.SetFloat(SpokeLightId, Mathf.Lerp(0.07f + 0.13f * features.Mid + 0.17f * features.MidHit, 0.1f, _idle));
            _water.SetFloat(CentreGlowId, Mathf.Lerp(Mathf.Max(features.BassHit, 0.3f * features.Bass),
                0.2f + 0.07f * Mathf.Sin(_clock * 1.3f), _idle));
            _water.SetColor(RimId, Bright(palette.Sample(0.88f)));

            Share(_spray);
            _spray.SetFloat(ClockId, _clock);
            _spray.SetFloat(SparkleId, Mathf.Lerp(Mathf.Clamp01(Mathf.Max(0.9f * features.Treble, features.TrebleHit)), 0.3f, _idle));
            _spray.SetFloat(EnergyId, energy);
            _spray.SetColor(GlintId, treble);
        }

        void Share(Material material)
        {
            material.SetVectorArray(RippleAId, _rippleA);
            material.SetVectorArray(RippleBId, _rippleB);
            material.SetVectorArray(RippleCId, _rippleC);
            material.SetVectorArray(RampId, _ramp);
            material.SetFloatArray(ProfileId, _profile);
            material.SetFloat(BreathId, _breath);
            material.SetVector(KickId, new Vector4(_kickAge, _kickStrength, _lastAge, _lastStrength));
            material.SetFloat(PushId, _push);
        }

        // Dark stops (deep blue, ember red, the greys) are raised until they read as light.
        static Color Bright(Color c)
        {
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (peak > 0.001f && peak < 0.9f)
            {
                float gain = 0.9f / peak;
                c.r *= gain;
                c.g *= gain;
                c.b *= gain;
            }

            float luma = 0.3f * c.r + 0.6f * c.g + 0.1f * c.b;
            c = Color.Lerp(c, Color.white, Mathf.Max(0f, 0.45f - luma) * 0.6f);
            c.a = 1f;
            return c;
        }

        // Vector arrays reach the shader as they are, so convert for the linear colour space here.
        static Vector4 Linear(Color c)
        {
            Color l = CreatureDraw.ToVertex(c);
            return new Vector4(l.r, l.g, l.b, 1f);
        }

        static Material Create(string shaderName, string name)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader != null) return new Material(shader) { name = name };
            Debug.LogError("XrMusicViz: shader " + shaderName + " is missing.");
            return null;
        }

        void Place(string name, Mesh mesh, Material material)
        {
            if (material == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(_pool, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // The shaders move every vertex, so the bounds are stated rather than measured: the bowl and its waves, with
        // the spray's lowest reach. They are a little inside the rim (radius 1.56) and kept thin, since the whole
        // thing is tipped toward the viewer: a camera framing the bounds would otherwise stand well back from it.
        static Bounds Box() => new Bounds(new Vector3(0f, 0.2f, 0f), new Vector3(2.8f, 0.9f, 2.8f));

        static Mesh BuildWater()
        {
            const int columns = Sectors + 1; // the seam is doubled so the angle runs on without a jump
            var vertices = new Vector3[(RadialSegments + 1) * columns];
            var polar = new Vector2[vertices.Length];
            for (int ring = 0; ring <= RadialSegments; ring++)
            {
                float r = (Radius + Apron) * ring / RadialSegments;
                for (int s = 0; s <= Sectors; s++)
                {
                    float angle = s * (Mathf.PI * 2f / Sectors);
                    int v = ring * columns + s;
                    vertices[v] = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                    polar[v] = new Vector2(angle, r);
                }
            }

            var triangles = new int[RadialSegments * Sectors * 6];
            int w = 0;
            for (int ring = 0; ring < RadialSegments; ring++)
            {
                for (int s = 0; s < Sectors; s++)
                {
                    int inner = ring * columns + s;
                    int outer = inner + columns;
                    triangles[w++] = inner;
                    triangles[w++] = outer;
                    triangles[w++] = inner + 1;
                    triangles[w++] = inner + 1;
                    triangles[w++] = outer;
                    triangles[w++] = outer + 1;
                }
            }

            var mesh = new Mesh { name = "Ripple Pool Water" };
            mesh.vertices = vertices;
            mesh.uv = polar;
            mesh.triangles = triangles;
            mesh.bounds = Box();
            return mesh;
        }

        // One quad per sprite. The kinds and the layout are described at the top of XrRipplePoolSpray.shader.
        static Mesh BuildSpray()
        {
            const int quads = Ripples * (Droplets + 1) + Glints + Motes;
            var anchors = new Vector3[quads * 4];
            var corners = new Vector2[quads * 4];
            var seeds = new Vector4[quads * 4];
            var triangles = new int[quads * 6];
            var random = new System.Random(5);
            int quad = 0;

            void Add(float kind, Vector3 anchor)
            {
                var seed = new Vector4(kind, (float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
                int v = quad * 4;
                for (int c = 0; c < 4; c++)
                {
                    anchors[v + c] = anchor;
                    corners[v + c] = new Vector2((c & 1) == 0 ? -1f : 1f, c < 2 ? -1f : 1f);
                    seeds[v + c] = seed;
                }

                int t = quad * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 2;
                triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
                quad++;
            }

            for (int slot = 0; slot < Ripples; slot++)
            {
                for (int d = 0; d < Droplets; d++) Add(0f, new Vector3(slot, d, 0f));
                Add(1f, new Vector3(slot, 0f, 0f));
            }

            // Glitter and motes are scattered over the water.
            for (int i = 0; i < Glints + Motes; i++)
            {
                float r = (Radius - 0.04f) * Mathf.Sqrt((float)random.NextDouble());
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                Add(i < Glints ? 2f : 3f, new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r));
            }

            var mesh = new Mesh { name = "Ripple Pool Spray" };
            mesh.vertices = anchors;
            mesh.uv = corners;
            mesh.SetUVs(1, seeds);
            mesh.triangles = triangles;
            mesh.bounds = Box();
            return mesh;
        }
    }
}
