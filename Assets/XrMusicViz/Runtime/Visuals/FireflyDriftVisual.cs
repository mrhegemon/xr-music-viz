using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A meadow at night: tufts of grass under a swarm of fireflies that gather in a few drifting clouds, each one
    /// blinking in its own time, the nearest ones lighting the grass and the ground below them. Soft out-of-focus
    /// lights in the colours of the palette hang in front of and behind the meadow, so it has depth.
    /// A blink is small and soft. A kick makes one of the swarms flare and sends a wave of far bigger, whiter
    /// flashes outward from it while a ring of light runs over the floor; the grass under the ring glows and is
    /// blown over, and the ring and the glow of the flashes outlast the kick by about a second, so with the next
    /// kick another ring is already on its way and the meadow always shows the beat. Loud passages quicken the
    /// blinking and the flight, the highs set off scattered flickers, the mids make the reed heads breathe.
    /// </summary>
    public sealed class FireflyDriftVisual : FlockVisualBase
    {
        const int Tufts = 100;
        const int PerTuft = 3;
        const int Blades = Tufts * PerTuft;
        const int BladePoints = 3;
        const int Tints = 6;
        const int Pools = 40;          // spots of light on the ground under the fireflies that are flashing
        const int Mists = 5;           // overlapping pools of a faint teal glow that hold the meadow together
        const int Pulses = 3;          // rings of light a kick sends over the floor; one is still going when the next kick lands
        const int RingPoints = 72;
        const int Buds = 12;           // glowing heads on the tallest reeds
        const int Bokeh = 14;          // soft out-of-focus lights in front of and behind the meadow
        const int Swarms = CreatureFlockSim.Swarms;
        const float Floor = -0.68f;
        const float PulseLife = 1f;    // seconds a ring of light lasts

        // How brightly the fireflies light the ground, on a grid of nodes (the grass reads it back).
        const int GridX = 18;
        const int GridZ = 9;
        const float GridX0 = -1.7f;
        const float GridZ0 = -0.9f;
        const float GridStepX = 0.2f;
        const float GridStepZ = 0.225f;

        static readonly Color Lime = new Color(0.72f, 1f, 0.4f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.22f);
        static readonly Color Teal = new Color(0.1f, 0.9f, 0.55f);

        readonly Color[] _ink = new Color[Tints];
        readonly Color[] _budInk = new Color[Buds];
        readonly Vector3[] _root = new Vector3[Blades];
        readonly float[] _height = new float[Blades];
        readonly float[] _lean = new float[Blades];
        readonly float[] _width = new float[Blades];
        readonly int[] _budAt = new int[Blades];            // the bud a blade carries, or -1
        readonly float[] _light = new float[GridX * GridZ];
        readonly float[] _swarmGlow = new float[Swarms];    // the flashing of a swarm's fireflies this frame, summed
        readonly int[] _swarmSize = new int[Swarms];
        readonly Vector4[] _bokeh = new Vector4[Bokeh];     // where a soft light hangs, and its phase
        readonly float[] _ringCos = new float[RingPoints];
        readonly float[] _ringSin = new float[RingPoints];
        readonly float[] _pulseAge = new float[Pulses];
        readonly float[] _pulseX = new float[Pulses];
        readonly float[] _pulseZ = new float[Pulses];
        readonly float[] _pulsePower = new float[Pulses];
        readonly float[] _pulseReach = new float[Pulses];   // this frame: how far the ring has spread over the floor
        readonly float[] _pulseGlow = new float[Pulses];    // this frame: how bright it still is
        readonly bool[] _pulseShown = new bool[Pulses];
        float[] _size;
        float[] _after;        // per firefly: the slow glow a wave's flash leaves behind
        int _grass, _rings, _mist, _ringGlows, _swarmPools, _pools, _clouds, _bokehs, _halos, _bodies, _buds;
        int _poolsUsed;
        int _nextPulse;
        float _lastFront;
        float _breeze;
        float _grassTime;      // time since the grass was last drawn: it is drawn every other frame
        bool _grassTurn;

        public FireflyDriftVisual() : base(FlockStyle.Firefly, new Color(0.75f, 1f, 0.45f)) { }

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.FireflyDrift);

        // The flat camera fits the meadow itself (3.2 m wide and shallow), not the sphere round it.
        public override VisualFraming Framing =>
            new VisualFraming(1.45f, -0.1f, -18f, StagePlacement.Ground, 1.6f, 0.95f, 0.6f);

        // Stills frame the meadow on these bounds, so they hug the grass and the swarms.
        private protected override Bounds MeshBounds =>
            new Bounds(new Vector3(0f, 0.02f, 0f), new Vector3(2.9f, 1.35f, 1.7f));

        private protected override void Reserve(FlockGlow glow)
        {
            // Tufts of three blades over an oval patch of ground, thickest in the middle and thinning toward the
            // edge, a few of them tall reeds whose middle blade carries a glowing bud.
            int buds = 0;
            for (int b = 0; b < Blades; b++) _budAt[b] = -1;
            for (int t = 0; t < Tufts; t++)
            {
                float radius = Mathf.Pow((t + Dice.Next()) / Tufts, 0.62f);
                float angle = t * 2.399963f;
                float x = Mathf.Cos(angle) * radius * 1.55f;
                float z = Mathf.Sin(angle) * radius * 0.8f;
                bool reed = Dice.Next() < 0.11f;
                float height = Dice.Range(0.12f, 0.27f) * (1f - 0.3f * radius * radius) * (reed ? 1.6f : 1f);
                for (int k = 0; k < PerTuft; k++)
                {
                    int b = t * PerTuft + k;
                    float c = k - (PerTuft - 1) * 0.5f; // -1, 0, 1 across the tuft
                    _root[b] = new Vector3(x + c * 0.03f + Dice.Range(-0.01f, 0.01f), Floor, z + Dice.Range(-0.02f, 0.02f));
                    _height[b] = height * (Mathf.Abs(c) < 0.1f ? 1f : Dice.Range(0.66f, 0.86f));
                    _lean[b] = c * 0.9f + Dice.Range(-0.2f, 0.2f);
                    _width[b] = Dice.Range(0.01f, 0.0135f) * (reed ? 0.8f : 1f);
                }

                if (reed && buds < Buds) _budAt[t * PerTuft + 1] = buds++;
            }

            // A few big fireflies among many small ones, and none of them glowing on from a wave yet.
            _size = new float[Sim.Count];
            _after = new float[Sim.Count];
            for (int i = 0; i < _size.Length; i++)
            {
                _size[i] = i % 10 == 3 ? 1.6f : 0.8f + 0.35f * Mathf.Repeat(i * 0.7548f, 1f);
            }

            for (int k = 0; k < Swarms; k++) _swarmSize[k] = 0;
            for (int i = 0; i < Sim.Count; i++)
            {
                int swarm = Sim.SwarmOf(i);
                if (swarm >= 0) _swarmSize[swarm]++;
            }

            // Soft lights out of focus: most of them close to the viewer and big, a few far behind and small.
            for (int n = 0; n < Bokeh; n++)
            {
                bool close = n < 9;
                _bokeh[n] = new Vector4(Dice.Range(-1.45f, 1.45f), Dice.Range(-0.3f, 0.7f),
                    close ? Dice.Range(-1f, -0.55f) : Dice.Range(0.85f, 1.15f), Dice.Range(0f, 6.2831853f));
            }

            for (int k = 0; k < RingPoints; k++)
            {
                float angle = k * (Mathf.PI * 2f) / (RingPoints - 1);
                _ringCos[k] = Mathf.Cos(angle);
                _ringSin[k] = Mathf.Sin(angle);
            }

            for (int p = 0; p < Pulses; p++)
            {
                _pulseAge[p] = 100f;
                _pulseGlow[p] = 0f;
                _pulseShown[p] = true;
            }

            _nextPulse = 0;
            _lastFront = Sim.WaveRadius;
            _poolsUsed = Pools;
            _breeze = 0f;
            _grassTime = 0f;
            _grassTurn = false;
            _grass = glow.Ribbons(Blades, BladePoints);
            _rings = glow.Ribbons(Pulses, RingPoints);
            _mist = glow.Quads(Mists);
            _ringGlows = glow.Quads(Pulses);
            _swarmPools = glow.Quads(Swarms);
            _pools = glow.Quads(Pools);
            _clouds = glow.Sprites(Swarms);
            _bokehs = glow.Sprites(Bokeh);
            _halos = glow.Sprites(Sim.Count);
            _bodies = glow.Sprites(Sim.Count);
            _buds = glow.Sprites(Buds);
        }

        private protected override void Draw(FlockGlow glow, AudioFeatures features, Palette palette, float dt)
        {
            for (int t = 0; t < Tints; t++)
            {
                float u = t / (Tints - 1f);
                _ink[t] = FlockGlow.Ink(palette, 0.55f - 0.5f * u, Color.Lerp(Lime, Gold, u), 1f);
            }

            for (int n = 0; n < Buds; n++) _budInk[n] = FlockGlow.Ink(palette, 0.08f + 0.84f * Mathf.Repeat(n * 0.618034f, 1f));

            Color blade = FlockGlow.Ink(palette, 0.45f, new Color(0.1f, 0.9f, 0.25f), 0.95f);
            Color haze = FlockGlow.Ink(palette, 0.5f, Teal, 0.9f);
            Color warm = _ink[Tints - 1];
            float wave = Mathf.Min(1f, StepPulses(dt));

            // A wave's flash fades quickly, but the glow it leaves behind lingers for about a second.
            float linger = Mathf.Exp(-dt * 1.5f);
            System.Array.Clear(_light, 0, _light.Length);
            System.Array.Clear(_swarmGlow, 0, Swarms);
            int pools = 0;
            for (int i = 0; i < Sim.Count; i++)
            {
                Vector3 at = AgentPosition(i);
                float flash = Sim.Flash[i];
                float level = Sim.Level[i];
                // A blink of a firefly's own peaks at 0.55. Only the wave of a kick (and the odd flicker) goes
                // past that, so the wave alone grows big, hot and white.
                float hot = Mathf.Clamp01((flash - 0.55f) * (1f / 0.45f));
                float after = Mathf.Max(_after[i] * linger, hot);
                _after[i] = after;
                float size = _size[i];
                float near = 1.1f - 0.28f * Mathf.Clamp01((at.z + 0.95f) * (1f / 1.9f)); // the ones close to the viewer shine a little more
                Color ink = _ink[i % Tints];

                glow.Sprite(_bodies + i, at, (0.02f + 0.018f * flash + 0.012f * hot) * size,
                    FlockGlow.Light(FlockGlow.Whiten(ink, 0.3f * flash + 0.4f * hot + 0.1f * after), 1.3f + 0.7f * flash + 0.5f * hot,
                        Mathf.Min(1f, (0.22f + 0.85f * level + 0.4f * flash) * near)), FlockGlow.Star);
                glow.Sprite(_halos + i, at, (0.05f + 0.085f * flash + 0.04f * hot + 0.055f * after) * Mathf.Min(size, 1.25f),
                    FlockGlow.Light(ink, 1.25f, (0.07f + 0.4f * flash + 0.1f * hot + 0.14f * after) * near), FlockGlow.SoftDot);

                float shed = Mathf.Max(flash, 0.7f * after);
                int swarm = Sim.SwarmOf(i);
                if (swarm >= 0) _swarmGlow[swarm] += shed;
                float above = at.y - Floor;
                if (shed > 0.05f && above < 1.1f)
                {
                    float reach = 1f - above * (1f / 1.1f);
                    Splat(at.x, at.z, 0.8f * shed * reach * reach);
                }

                // A spot of warm light on the ground under a firefly that is flashing hard and low.
                float lit = Mathf.Clamp01((shed - 0.4f) * (1f / 0.6f));
                if (pools < Pools && lit > 0f && above < 0.45f)
                {
                    float close = 1f - above * (1f / 0.45f);
                    glow.Floor(_pools + pools, new Vector3(at.x, Floor, at.z), 0.09f + 0.14f * (1f - close),
                        FlockGlow.Light(FlockGlow.Whiten(warm, 0.25f), 1.5f, 0.6f * lit * close), FlockGlow.FlatPool);
                    pools++;
                }
            }

            int used = pools;
            for (; pools < _poolsUsed; pools++) glow.Floor(_pools + pools, Vector3.zero, 0f, default, FlockGlow.FlatPool);
            _poolsUsed = used;

            DrawSwarms(glow, haze, warm, wave);
            DrawBokeh(glow, palette, features, wave);
            DrawGround(glow, haze, warm, features, wave);

            // The grass is the biggest piece of the mesh and moves slowly, so it is redrawn every other frame
            // (the mesh keeps what it had in between).
            _grassTime += dt;
            _grassTurn = !_grassTurn;
            if (_grassTurn)
            {
                DrawGrass(glow, blade, warm, features, _grassTime);
                _grassTime = 0f;
            }
        }

        // Every kick sends a ring of light over the floor from the swarm the wave of flashes springs from. It runs as
        // fast as the wave at first, then slows to a stop at the edge of the meadow and fades over about a second, so
        // it is still there when the next kick lands. Returns the light of all the rings together.
        float StepPulses(float dt)
        {
            float front = Sim.WaveRadius;
            if (front < _lastFront - 0.01f)
            {
                int p = _nextPulse;
                _nextPulse = (p + 1) % Pulses;
                _pulseAge[p] = 0f;
                _pulseX[p] = Sim.WaveX;
                _pulseZ[p] = Sim.WaveZ;
                _pulsePower[p] = Sim.WavePower;
            }

            _lastFront = front;
            float total = 0f;
            for (int p = 0; p < Pulses; p++)
            {
                float age = Mathf.Min(_pulseAge[p] + dt, 10f);
                _pulseAge[p] = age;
                float left = 1f - age * (1f / PulseLife);
                if (left <= 0f)
                {
                    _pulseGlow[p] = 0f;
                    continue;
                }

                _pulseGlow[p] = _pulsePower[p] * left * Mathf.Sqrt(left);
                _pulseReach[p] = 0.65f + 0.95f * (1f - Mathf.Exp(-age * 3f));
                total += _pulseGlow[p];
            }

            return total;
        }

        // A faint haze round each swarm, which brightens as its fireflies flash, and a warm spot of light on the
        // ground below it. They give the cloud a body that reads even when only a few fireflies are lit.
        void DrawSwarms(FlockGlow glow, Color haze, Color warm, float wave)
        {
            for (int k = 0; k < Swarms; k++)
            {
                float members = Mathf.Max(1, _swarmSize[k]);
                float lively = Mathf.Min(1f, _swarmGlow[k] / members * 2.2f);
                float body = members * (1f / 60f);
                var centre = new Vector3(Sim.SwarmCentreX(k), Sim.SwarmCentreY(k), Sim.SwarmCentreZ(k));
                Color cloud = Color.Lerp(haze, _ink[(k * 2) % Tints], 0.2f + 0.08f * k);
                glow.Sprite(_clouds + k, centre, 0.38f + 0.5f * body + 0.03f * Mathf.Sin(Clock * 0.35f + k * 1.9f), FlockGlow.Light(cloud, 1f, 0.05f + 0.16f * lively + 0.04f * wave), FlockGlow.SoftDot);
                glow.Floor(_swarmPools + k, new Vector3(centre.x, Floor + 0.002f, centre.z), 0.55f + 0.5f * body,
                    FlockGlow.Light(Color.Lerp(haze, warm, 0.7f + 0.25f * lively), 1.2f, 0.04f + 0.2f * lively), FlockGlow.FlatPool);
            }
        }

        // Out-of-focus lights in the colours of the palette: they drift slowly, breathe, swell with the mids and
        // the highs and with every kick.
        void DrawBokeh(FlockGlow glow, Palette palette, AudioFeatures features, float wave)
        {
            float mid = features.Silent ? 0f : Mid;
            float treble = features.Silent ? 0f : features.Treble;
            for (int n = 0; n < Bokeh; n++)
            {
                Vector4 seed = _bokeh[n];
                float drift = Clock * 0.11f + seed.w;
                var at = new Vector3(seed.x + 0.12f * Mathf.Sin(drift), seed.y + 0.08f * Mathf.Sin(drift * 1.3f + 1f), seed.z);
                bool close = seed.z < 0f;
                float breathe = 0.55f + 0.45f * Mathf.Sin(Clock * 0.5f + seed.w * 3f);
                float radius = (close ? 0.13f + 0.04f * (n % 4) : 0.06f + 0.015f * (n % 3)) * (1f + 0.12f * wave);
                bool rim = close && n % 3 == 0;
                float strength = ((close ? 0.07f : 0.05f) * breathe + 0.07f * mid + 0.05f * treble + 0.1f * wave) * (rim ? 0.6f : 0.85f);
                Color colour = FlockGlow.Ink(palette, Mathf.Repeat(n * 0.37f, 1f));
                glow.Sprite(_bokehs + n, at, radius, FlockGlow.Light(colour, 1.1f, strength), rim ? FlockGlow.Spore : FlockGlow.SoftDot);
            }
        }

        // The faint teal glow that holds the meadow together, and the rings of light the kicks run over the floor.
        void DrawGround(FlockGlow glow, Color haze, Color warm, AudioFeatures features, float wave)
        {
            float breathe = features.Silent ? 0f : Bass;
            for (int k = 0; k < Mists; k++)
            {
                float offset = k - (Mists - 1) * 0.5f;
                float cx = offset * 0.62f;
                float strength = (0.026f + 0.02f * breathe + 0.04f * wave) * (1f - 0.28f * Mathf.Abs(offset));
                glow.Quad(_mist + k,
                    new Vector3(cx - 0.75f, Floor, -0.62f), new Vector3(cx + 0.75f, Floor, -0.62f),
                    new Vector3(cx - 0.75f, Floor, 0.62f), new Vector3(cx + 0.75f, Floor, 0.62f),
                    FlockGlow.Light(haze, 1f, strength), FlockGlow.FlatPool);
            }

            for (int p = 0; p < Pulses; p++)
            {
                float glowing = _pulseGlow[p];
                if (glowing <= 0.01f)
                {
                    if (_pulseShown[p])
                    {
                        glow.HideRibbon(_rings + p);
                        glow.Floor(_ringGlows + p, Vector3.zero, 0f, default, FlockGlow.FlatRing);
                        _pulseShown[p] = false;
                    }

                    continue;
                }

                _pulseShown[p] = true;
                float radius = _pulseReach[p];
                float x = _pulseX[p];
                float z = _pulseZ[p];
                // The glow round the ring: a flat quad whose own ring is at four fifths of its half width.
                glow.Floor(_ringGlows + p, new Vector3(x, Floor + 0.003f, z), radius * 1.25f,
                    FlockGlow.Light(FlockGlow.Whiten(warm, 0.4f), 1.4f, 0.11f * glowing), FlockGlow.FlatRing);
                // And its bright line.
                float width = 0.01f + 0.012f * glowing;
                Color line = FlockGlow.Light(FlockGlow.Whiten(warm, 0.15f), 1.7f, 0.7f * glowing);
                for (int k = 0; k < RingPoints; k++)
                {
                    glow.RibbonPoint(_rings + p, k, new Vector3(x + _ringCos[k] * radius, Floor + 0.004f, z + _ringSin[k] * radius),
                        new Vector3(-_ringSin[k], 0f, _ringCos[k]), width, line, FlockGlow.SoftRibbon);
                }
            }
        }

        // Tufts sway with a slow breeze and are pushed over by the bass and by the rings of the kicks. The
        // fireflies light the grass round them, and a ring lights the tufts it passes. The reeds carry a glowing bud.
        void DrawGrass(FlockGlow glow, Color blade, Color warm, AudioFeatures features, float dt)
        {
            _breeze = (_breeze + dt * (0.9f + 1.6f * Mid)) % 628.318f;
            float push = features.Silent ? 0f : features.BassHit;
            float shimmer = features.Silent ? 0f : features.MidHit; // the tips catch a flicker on every mid hit
            for (int b = 0; b < Blades; b++)
            {
                Vector3 root = _root[b];
                float height = _height[b];
                float lit = Mathf.Min(0.9f, LightAt(root.x, root.z));
                float band = 0f;
                float away = 0f;
                for (int p = 0; p < Pulses; p++)
                {
                    float strength = _pulseGlow[p];
                    if (strength <= 0.01f) continue;
                    float dx = root.x - _pulseX[p];
                    float dz = root.z - _pulseZ[p];
                    float off = (Mathf.Sqrt(dx * dx + dz * dz) - _pulseReach[p]) * (1f / 0.3f);
                    float here = Mathf.Max(0f, 1f - off * off) * strength;
                    if (here > band)
                    {
                        band = here;
                        away = dx / (Mathf.Abs(dx) + 0.3f);
                    }
                }

                Color tint = Color.Lerp(blade, warm, 0.5f * lit + 0.6f * band);
                float rows = 1f - 0.3f * Mathf.Clamp01((root.z + 0.8f) * 0.625f); // the far rows are dimmer
                float shine = 0.5f * lit + 0.7f * band + 0.35f * shimmer;
                float bend = _lean[b] * 0.25f + 0.2f * Mathf.Sin(_breeze + root.x * 2.3f + root.z * 1.7f) + 0.45f * push
                             + 0.5f * band * away;
                float glint = Mathf.Min(1f, lit) * 0.28f + 0.25f * band;
                Vector3 previous = root;
                for (int k = 0; k < BladePoints; k++)
                {
                    float u = k / (BladePoints - 1f);
                    var point = new Vector3(root.x + bend * height * u * u, root.y + height * u * (1f - 0.18f * u * Mathf.Abs(bend)), root.z);
                    Vector3 along = k == 0 ? Vector3.up : point - previous;
                    previous = point;
                    // Dark at the root, bright at the tip; fat at the root, a hairline at the tip.
                    glow.RibbonPoint(_grass + b, k, point, along, _width[b] * (1f - u) + 0.0014f + 0.002f * band,
                        FlockGlow.Light(tint, (0.35f + 0.65f * u) * rows + shine * (0.35f + 0.65f * u),
                            Mathf.Min(1f, 0.45f + 0.7f * u - 0.55f * u * u + glint)),
                        FlockGlow.CoreRibbon);
                }

                int bud = _budAt[b];
                if (bud >= 0)
                {
                    float breathe = 0.5f + 0.5f * Mathf.Sin(_breeze * 0.7f + bud * 2.1f);
                    glow.Sprite(_buds + bud, previous + new Vector3(0f, 0.012f, 0f), 0.03f + 0.012f * breathe + 0.012f * shimmer,
                        FlockGlow.Light(_budInk[bud], 1.4f, 0.5f + 0.25f * breathe + 0.2f * Mathf.Min(1f, lit) + 0.3f * band), FlockGlow.Star);
                }
            }
        }

        // Light the grid nodes round a spot of the floor.
        void Splat(float x, float z, float amount)
        {
            float u = (x - GridX0) * (1f / GridStepX);
            float v = (z - GridZ0) * (1f / GridStepZ);
            int iu = Mathf.Clamp((int)u, 0, GridX - 2);
            int iv = Mathf.Clamp((int)v, 0, GridZ - 2);
            float fu = Mathf.Clamp01(u - iu);
            float fv = Mathf.Clamp01(v - iv);
            int n = iv * GridX + iu;
            _light[n] += amount * (1f - fu) * (1f - fv);
            _light[n + 1] += amount * fu * (1f - fv);
            _light[n + GridX] += amount * (1f - fu) * fv;
            _light[n + GridX + 1] += amount * fu * fv;
        }

        // The light on the ground at a spot, read back off the grid.
        float LightAt(float x, float z)
        {
            float u = (x - GridX0) * (1f / GridStepX);
            float v = (z - GridZ0) * (1f / GridStepZ);
            int iu = Mathf.Clamp((int)u, 0, GridX - 2);
            int iv = Mathf.Clamp((int)v, 0, GridZ - 2);
            float fu = Mathf.Clamp01(u - iu);
            float fv = Mathf.Clamp01(v - iv);
            int n = iv * GridX + iu;
            float near = _light[n] + (_light[n + 1] - _light[n]) * fu;
            float far = _light[n + GridX] + (_light[n + GridX + 1] - _light[n + GridX]) * fu;
            return near + (far - near) * fv;
        }
    }
}
