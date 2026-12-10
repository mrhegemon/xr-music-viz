using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Marbled ink on dark water, painted in one pass by the XrMusicViz/InkMarble shader: one flat panel, one draw
    /// call and no simulation on the CPU. Six palette inks lie in long flowing bands that two slow whirlpools twist
    /// into swirls, with a bright rim wherever one ink meets the next and dark water showing through where the ink is
    /// thin. Every bass hit drops a blot of ink that blooms for about two seconds, shoving the pattern aside before it
    /// dissolves into the flow. The mids deepen the warp and add a few bands, treble adds a fine comb of shimmering
    /// filaments along the bands, the slow energy trend sets how fast it flows, loudness lifts the brightness a little
    /// and the spectrum lights the bands from left to right. In silence it keeps drifting, calmer and dimmer.
    /// </summary>
    public sealed class InkMarbleVisual : VisualBase
    {
        const float HalfWidth = 1.6f;     // the panel is 3.2 m by 2.0 m and melts away at its rim
        const float HalfHeight = 1.0f;
        const int Sides = 48;             // triangles in the panel's outline
        const int Slots = 4;              // ink drops alive at once
        const int Inks = 6;
        const int Noises = 6;             // lattice offsets: one per noise lookup that moves in the shader
        const int Steps = 8;              // spectrum steps along the panel
        const float Lattice = 32f;        // the shader's noise repeats every 32 cells, so offsets wrap here without a seam
        const float Bloom = 1.8f;         // seconds a drop takes to reach its full size
        const float DropLife = 1.8f;      // seconds until the last trace of a drop is gone
        const float DropGap = 0.33f;      // at most three drops a second
        const float DropReuse = 1.5f;     // a slot is taken over only after its drop has faded: four drops per 1.5 s at most
        const float InkFloor = 0.30f;     // dark palette stops are raised to this brightness, keeping their hue

        static readonly int CfgId = Shader.PropertyToID("_Cfg");
        static readonly int LvlId = Shader.PropertyToID("_Lvl");
        static readonly int OffAId = Shader.PropertyToID("_OffA");
        static readonly int OffBId = Shader.PropertyToID("_OffB");
        static readonly int OffCId = Shader.PropertyToID("_OffC");
        static readonly int SheenId = Shader.PropertyToID("_Sheen");
        static readonly int Spec0Id = Shader.PropertyToID("_Spec0");
        static readonly int Spec1Id = Shader.PropertyToID("_Spec1");
        static readonly int VortId = Shader.PropertyToID("_Vort");
        static readonly int InkId = Shader.PropertyToID("_Ink");
        static readonly int WaterId = Shader.PropertyToID("_Water");
        static readonly int CumId = Shader.PropertyToID("_Cum");
        static readonly int AvgId = Shader.PropertyToID("_Avg");
        static readonly int DropAId = Shader.PropertyToID("_DropA");
        static readonly int DropBId = Shader.PropertyToID("_DropB");
        static readonly int DropCId = Shader.PropertyToID("_DropC");

        // Where each ink sits on the palette's ramp (and, for long palettes, which stop it takes). Neighbouring bands
        // then differ a lot, so every edge reads.
        static readonly int[] InkOrder = { 0, 3, 1, 4, 2, 5 };

        // How much of each period the six bands take (the shader's table), for the average colour.
        static readonly float[] BandShare = { 0.26f, 0.09f, 0.22f, 0.10f, 0.23f, 0.10f };

        // Lattice cells per second at flow 1 for each moving noise, as (x, y). All different, so the picture
        // slowly turns over instead of sliding.
        static readonly float[] SpeedX = { 0.030f, -0.040f, -0.060f, 0.045f, 0.020f, 0.030f };
        static readonly float[] SpeedY = { 0.012f, 0.018f, -0.030f, -0.020f, 0.004f, 0.020f };

        // Where the noises start (cells): a composition that was checked to be a good one.
        static readonly float[] StartOffset = { 17.63f, 22.66f, 9.31f, 16.35f, 28.57f, 28.68f, 4.02f, 6.63f, 1.65f, 14.11f, 0.96f, 14.62f };

        // Rates (radians per second at flow 1) of the slow breathing of the two whirlpools, and where they start.
        static readonly float[] WhirlRate = { 0.11f, 0.083f, 0.09f, 0.12f, 0.07f, 0.05f };
        static readonly float[] WhirlStart = { 0.4f, 1.1f, 2.0f, 0.0f, 0.3f, 1.9f };

        struct Blot
        {
            public float Age;       // seconds; negative while the slot is free
            public float X, Y;      // centre on the panel, metres
            public float Radius;    // full size, metres
            public float Strength;  // 0..1
            public int Ink;
        }

        readonly Blot[] _blots = new Blot[Slots];
        readonly Vector4[] _ink = new Vector4[Inks];      // inks now (linear colour), easing toward the palette
        readonly Vector4[] _cum = new Vector4[Inks];      // colour laid down by the bands before each one
        readonly Vector4[] _vortex = new Vector4[2];
        readonly Vector4[] _dropA = new Vector4[Slots];
        readonly Vector4[] _dropB = new Vector4[Slots];
        readonly Vector4[] _dropC = new Vector4[Slots];
        readonly float[] _offset = new float[Noises * 2];
        readonly float[] _whirl = new float[6];
        readonly float[] _step = new float[Steps];        // spectrum, eased
        Vector4 _water;
        Vector4 _average;

        GameObject _holder;
        Mesh _mesh;
        Material _material;
        Renderer _renderer;

        bool _started;
        float _idle, _mid, _treble, _loud, _energy, _kick, _flow;
        float _warp, _bands, _drift, _comb, _sheenAt, _rest;
        float _prevHit, _sinceDrop, _idleDropIn;
        int _nextSlot, _dropCount, _lastInk;
        float _lastX, _lastY;

        public override string Name => "Ink Marble";

        public override VisualFraming Framing => new VisualFraming(1.5f, 0f, 0f, StagePlacement.Panel, 1.6f, 1.0f, 0.05f);

        protected override void OnBuild()
        {
            Reset();

            Shader shader = Shader.Find("XrMusicViz/InkMarble");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/InkMarble is missing.");
                return;
            }

            _material = new Material(shader) { name = "Ink Marble" };
            _mesh = BuildMesh();
            _holder = new GameObject("InkMarble");
            _holder.transform.SetParent(Root, false);
            _holder.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _holder.AddComponent<MeshRenderer>();
            _renderer = VisualUtil.PrepRenderer(_holder, _material);
            _renderer.enabled = false; // the first Tick gives the shader its picture
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);

            Listen(features, dt);
            Flow(dt);
            Paint(palette, dt);
            Drops(features, dt);
            Send();

            _started = true;
            _renderer.enabled = true;
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_holder);
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _holder = null;
            _mesh = null;
            _material = null;
            _renderer = null;
        }

        // Everything a run of the scene remembers goes back to the start, so a rebuild begins like the first build.
        void Reset()
        {
            _started = false;
            _idle = 1f;
            _mid = _treble = _loud = _energy = _kick = 0f;
            _flow = 0.5f;
            _warp = 0.9f;
            _bands = 1.7f;
            _drift = 0f;
            _comb = 0f;
            _sheenAt = -1.2f;
            _rest = 0f;
            _prevHit = 0f;
            _sinceDrop = 1f;
            _idleDropIn = 3f;
            _nextSlot = 0;
            _dropCount = 0;
            _lastInk = 0;
            _lastX = 0f;
            _lastY = 0f;
            for (int i = 0; i < Slots; i++)
            {
                _blots[i] = new Blot { Age = -1f };
                _dropA[i] = Vector4.zero;
                _dropB[i] = Vector4.zero;
                _dropC[i] = Vector4.zero;
            }
            for (int i = 0; i < Inks; i++)
            {
                _ink[i] = Vector4.zero;
                _cum[i] = Vector4.zero;
            }
            for (int i = 0; i < Noises * 2; i++) _offset[i] = StartOffset[i];
            for (int i = 0; i < _whirl.Length; i++) _whirl[i] = WhirlStart[i];
            for (int i = 0; i < Steps; i++) _step[i] = 0f;
            _water = Vector4.zero;
            _average = Vector4.zero;
            Whirlpools();
        }

        // Features, eased so that nothing in the picture can flash.
        void Listen(AudioFeatures f, float dt)
        {
            // Settle into the quiet look slowly, wake from it at once.
            _idle = Mathf.MoveTowards(_idle, f.Silent ? 1f : 0f, dt * (f.Silent ? 0.7f : 3f));
            float live = 1f - _idle;

            _mid = Ease(_mid, Mathf.Clamp01(f.Mid) * live, 0.7f, 1.5f, dt);
            _treble = Ease(_treble, Mathf.Clamp01(f.Treble * 1.25f) * live, 0.12f, 0.5f, dt);   // slow fall: no flicker
            _loud = Ease(_loud, Mathf.Clamp01(f.Loudness) * live, 0.5f, 0.8f, dt);
            _energy = Ease(_energy, Mathf.Clamp01(f.Energy) * live, 1f, 1.5f, dt);
            _kick = Ease(_kick, Mathf.Clamp01(f.BassHit) * live, 0.03f, 0.14f, dt);

            // The spectrum in eight steps; in silence a faint wave of light travels along the bands instead.
            _rest = Mathf.Repeat(_rest + 0.9f * dt, 2f * Mathf.PI);
            int n = f.BandCount;
            for (int s = 0; s < Steps; s++)
            {
                float level = 0f;
                if (n > 0)
                {
                    int from = Mathf.Min(s * n / Steps, n - 1);
                    int to = Mathf.Clamp((s + 1) * n / Steps, from + 1, n);
                    float sum = 0f;
                    for (int b = from; b < to; b++) sum += f.Bands[b];
                    level = Mathf.Sqrt(Mathf.Clamp01(1.2f * sum / (to - from)));
                }
                float rest = 0.22f + 0.14f * Mathf.Sin(_rest - 0.8f * s);
                _step[s] = Ease(_step[s], Mathf.Lerp(level, rest, _idle), 0.06f, 0.25f, dt);
            }
        }

        // Everything that drifts: the noises, the bands, the whirlpools, the shimmer and the highlight.
        void Flow(float dt)
        {
            // The slow energy trend sets the pace, gently: about twice as fast at the most, and always moving.
            _flow = Ease(_flow, Mathf.Lerp(0.75f + 1f * _energy, 0.5f, _idle), 1.2f, 1.2f, dt);
            float move = _flow * dt;
            for (int k = 0; k < Noises; k++)
            {
                _offset[2 * k] = Mathf.Repeat(_offset[2 * k] + SpeedX[k] * move, Lattice);
                _offset[2 * k + 1] = Mathf.Repeat(_offset[2 * k + 1] + SpeedY[k] * move, Lattice);
            }
            _drift = Mathf.Repeat(_drift + (0.012f + 0.02f * _flow) * dt, Lattice);   // a whole number of periods: no seam

            for (int k = 0; k < _whirl.Length; k++) _whirl[k] = Mathf.Repeat(_whirl[k] + WhirlRate[k] * move, 2f * Mathf.PI);
            Whirlpools();

            _comb = Mathf.Repeat(_comb + 1.6f * dt, 2f * Mathf.PI);
            _sheenAt += 0.22f * dt;
            if (_sheenAt > 3.4f) _sheenAt -= 6.8f;

            // The mids deepen the warp and add a few bands.
            float open = Smooth(0.1f, 0.7f, _mid);
            _warp = 0.9f + 0.6f * open;
            _bands = 1.7f * (0.94f + 0.14f * _mid);
        }

        void Whirlpools()
        {
            // The big swirl is on the left and a gentler, opposite one on the right: the eye lands on the first.
            _vortex[0] = new Vector4(
                -0.55f + 0.12f * Mathf.Sin(_whirl[0]),
                0.15f + 0.10f * Mathf.Cos(_whirl[1]),
                4f * (1f + 0.12f * Mathf.Sin(_whirl[4])) * (0.95f + 0.1f * _energy),
                1f / (0.75f * 0.75f));
            _vortex[1] = new Vector4(
                0.85f + 0.10f * Mathf.Sin(_whirl[2]),
                -0.25f + 0.08f * Mathf.Cos(_whirl[3]),
                -2.9f * (1f + 0.12f * Mathf.Sin(_whirl[5])),
                1f / (0.55f * 0.55f));
        }

        // Each rising edge of the bass hit drops a blot of ink somewhere new.
        void Drops(AudioFeatures f, float dt)
        {
            _sinceDrop += dt;
            for (int s = 0; s < Slots; s++)
            {
                if (_blots[s].Age < 0f) continue;
                _blots[s].Age += dt;
                if (_blots[s].Age >= DropLife) _blots[s].Age = -1f;
            }

            float hit = Mathf.Clamp01(f.BassHit);
            bool rising = !f.Silent && hit > 0.2f && hit > _prevHit + 0.1f;
            _prevHit = hit;

            // The oldest slot is taken only once its drop has faded, so nothing pops away.
            float oldest = _blots[_nextSlot].Age;
            bool room = oldest < 0f || oldest >= DropReuse;

            if (_idle < 0.99f)
            {
                _idleDropIn = 3f;   // the quiet timer starts when the music stops
            }
            else
            {
                // Long silence: a small, faint blot now and then, so the water is never quite still.
                _idleDropIn -= dt;
                if (_idleDropIn <= 0f && room)
                {
                    Drop(0f, 0.7f);
                    _idleDropIn = 5.5f + Unit(Mix((uint)(_dropCount + 77))) * 1.5f;
                }
            }

            if (rising && room && _sinceDrop >= DropGap) Drop(Mathf.InverseLerp(0.45f, 1f, hit), 1f);

            for (int s = 0; s < Slots; s++)
            {
                float age = _blots[s].Age;
                if (age < 0f)
                {
                    _dropA[s] = Vector4.zero;
                    _dropB[s] = Vector4.zero;
                    _dropC[s] = Vector4.zero;
                    continue;
                }

                float strength = _blots[s].Strength;
                float radius = _blots[s].Radius * Mathf.Sqrt(Mathf.Min(age / Bloom, 1f));       // fast at first, then slower
                float disc = Mathf.Min(age / 0.08f, 1f) * (1f - Smooth(0.65f, 1.55f, age)) * strength;   // dissolves into the flow
                float push = (1f - Smooth(0.5f, 1.75f, age)) * strength;                         // the pattern relaxes a little later
                Vector4 ink = _ink[_blots[s].Ink];
                _dropA[s] = new Vector4(_blots[s].X, _blots[s].Y, radius, radius * radius * push);
                _dropB[s] = new Vector4(ink.x, ink.y, ink.z, disc);
                _dropC[s] = new Vector4(age * 0.35f, radius + 0.1f + 0.16f * age, 0.55f * Mathf.Max(0f, 1f - age / 1.1f) * strength, 0f);
            }
        }

        // size 0..1 grows the blot (0.30 to 0.52 m); the place is the best of three hashed ones: the one whose disc
        // clears the discs that are still alive (and the last one) by the most.
        void Drop(float size, float strength)
        {
            int slot = _nextSlot;
            _nextSlot = (_nextSlot + 1) % Slots;

            float radius = Mathf.Lerp(0.30f, 0.52f, size);
            float reachX = 1.35f - 0.5f * radius;   // keeps the whole disc well inside the panel
            float reachY = 0.80f - 0.6f * radius;
            float bestX = 0f, bestY = 0f, bestFar = -100f;
            for (int c = 0; c < 3; c++)
            {
                uint seed = (uint)(_dropCount * 8 + c * 2);
                float x = (Unit(Mix(seed + 1u)) * 2f - 1f) * reachX;
                float y = (Unit(Mix(seed + 2u ^ 0x9E3779B9u)) * 2f - 1f) * reachY;
                float far = Distance(x, y, _lastX, _lastY) - radius - 0.4f;
                for (int s = 0; s < Slots; s++)
                {
                    if (_blots[s].Age < 0f) continue;
                    far = Mathf.Min(far, Distance(x, y, _blots[s].X, _blots[s].Y) - radius - _blots[s].Radius);
                }
                if (far > bestFar)
                {
                    bestFar = far;
                    bestX = x;
                    bestY = y;
                }
            }

            // Never the colour of the last one.
            int ink = (_lastInk + 1 + Mathf.Min((int)(Unit(Mix((uint)(_dropCount * 8 + 7))) * 5f), 4)) % Inks;

            _blots[slot] = new Blot { Age = 0f, X = bestX, Y = bestY, Radius = radius, Strength = strength, Ink = ink };
            _lastInk = ink;
            _lastX = bestX;
            _lastY = bestY;
            _dropCount++;
            _sinceDrop = 0f;
        }

        // The palette becomes six inks (easing when it changes), the water and the average colour.
        void Paint(Palette palette, float dt)
        {
            float k = _started ? CoreMath.SmoothingFactor(dt, 0.35f) : 1f;
            Vector4 sum = Vector4.zero;
            for (int i = 0; i < Inks; i++)
            {
                Color c = CreatureDraw.ToVertex(InkColor(palette, i));   // uniform arrays reach the shader unconverted
                _ink[i] = Vector4.Lerp(_ink[i], new Vector4(c.r, c.g, c.b, 1f), k);
                _cum[i] = sum;                                           // what the bands before this one have laid down
                sum += _ink[i] * BandShare[i];
            }
            _average = sum;
            _average.w = 1f;

            // Dark water with a tint of the background.
            Color bg = palette.Background;
            Color water = CreatureDraw.ToVertex(new Color(bg.r * 0.8f + 0.03f, bg.g * 0.8f + 0.03f, bg.b * 0.8f + 0.03f, 1f));
            _water = Vector4.Lerp(_water, new Vector4(water.r, water.g, water.b, 0.45f), k);
        }

        static Color InkColor(Palette palette, int ink)
        {
            Color[] stops = palette.Stops;
            int count = stops != null ? stops.Length : 0;
            float t = InkOrder[ink] / 5f;
            Color c = count >= Inks ? stops[Mathf.RoundToInt(t * (count - 1))] : palette.Sample(t);

            // Raise a dark stop (deep red, navy, the greys of Mono) until it reads as ink, keeping its hue.
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (max > 0.001f && max < InkFloor)
            {
                float lift = InkFloor / max;
                c = new Color(c.r * lift, c.g * lift, c.b * lift, 1f);
            }
            c.a = 1f;
            return c;
        }

        void Send()
        {
            _material.SetVector(CfgId, new Vector4(_warp, _bands, _drift, _comb));
            _material.SetVector(LvlId, new Vector4(_treble, _loud, 1f - _idle, _kick));
            _material.SetVector(OffAId, new Vector4(_offset[0], _offset[1], _offset[2], _offset[3]));
            _material.SetVector(OffBId, new Vector4(_offset[4], _offset[5], _offset[6], _offset[7]));
            _material.SetVector(OffCId, new Vector4(_offset[8], _offset[9], _offset[10], _offset[11]));
            _material.SetVector(SheenId, new Vector4(_sheenAt, 0.12f, 0f, 0f));
            _material.SetVector(Spec0Id, new Vector4(_step[0], _step[1], _step[2], _step[3]));
            _material.SetVector(Spec1Id, new Vector4(_step[4], _step[5], _step[6], _step[7]));
            _material.SetVector(WaterId, _water);
            _material.SetVector(AvgId, _average);
            _material.SetVectorArray(VortId, _vortex);
            _material.SetVectorArray(InkId, _ink);
            _material.SetVectorArray(CumId, _cum);
            _material.SetVectorArray(DropAId, _dropA);
            _material.SetVectorArray(DropBId, _dropB);
            _material.SetVectorArray(DropCId, _dropC);
        }

        /// <summary>
        /// A fan of triangles out to the squircle |x/a|^4 + |y/b|^4 = 1, where the shader has faded to nothing. uv is
        /// the place on the panel in metres. The outline sits a hair outside the curve, so no chord cuts into it.
        /// </summary>
        static Mesh BuildMesh()
        {
            const float rim = 1.03f;
            var vertices = new Vector3[Sides + 1];
            var uvs = new Vector2[Sides + 1];
            var triangles = new int[Sides * 3];
            for (int i = 0; i < Sides; i++)
            {
                float angle = i * 2f * Mathf.PI / Sides;
                float c = Mathf.Cos(angle);
                float s = Mathf.Sin(angle);
                // On |x/a|^4 + |y/b|^4 = 1: cos^2 + sin^2 = 1.
                float x = HalfWidth * rim * Mathf.Sign(c) * Mathf.Sqrt(Mathf.Abs(c));
                float y = HalfHeight * rim * Mathf.Sign(s) * Mathf.Sqrt(Mathf.Abs(s));
                vertices[i + 1] = new Vector3(x, y, 0f);
                uvs[i + 1] = new Vector2(x, y);

                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = 1 + (i + 1) % Sides;
                triangles[i * 3 + 2] = 1 + i;
            }

            var mesh = new Mesh { name = "Ink Marble", vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        static float Distance(float ax, float ay, float bx, float by)
        {
            float dx = ax - bx;
            float dy = ay - by;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        static float Ease(float now, float target, float rise, float fall, float dt)
        {
            return now + (target - now) * CoreMath.SmoothingFactor(dt, target > now ? rise : fall);
        }

        static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        // A well mixed 32 bit hash, and the number in 0..1 it makes: places and colours that look random but replay.
        static uint Mix(uint x)
        {
            unchecked
            {
                x ^= x >> 16;
                x *= 0x7feb352du;
                x ^= x >> 15;
                x *= 0x846ca68bu;
                x ^= x >> 16;
                return x;
            }
        }

        static float Unit(uint hash) => (hash >> 8) * (1f / 16777216f);
    }
}
