using System;

namespace XrMusicViz.Core
{
    public enum FlockStyle
    {
        Spore = 0,
        School = 1,
        Kite = 2,
        Firefly = 3
    }

    /// <summary>
    /// Motion for the four flock visuals. Spores drift as a loose cloud that swirls slowly and keeps its
    /// distance, lanterns stream after one another round a figure of eight, kites fly figures on soft tethers
    /// and fireflies wander on their own and blink. The music sets the pace, a bass hit travels through each of
    /// them, a nearby hand scatters them and a pinch draws them in.
    /// </summary>
    public sealed class CreatureFlockSim
    {
        const float Turn = 6.2831853f;
        const float Reach = 1.25f;       // how far a hand is felt, in metres
        const float WaveSpeed = 2.7f;    // bass pressure through the spores, metres a second
        const float SporeGap = 1.3f;     // a new spore wave may start once the last is this wide: 0.37 s apart, under three a second
        const float FlashSpeed = 3.5f;   // bass wave of flashes across the fireflies
        const float FrontStart = 0.3f;   // a spore wave is already this wide when it starts, so a kick shows at once
        const float FlashStart = 0.8f;   // a wave of firefly flashes starts this wide, so a kick lights dozens at once
        const float FlashGap = 0.35f;    // seconds between waves of flashes, at the very least
        const float Refractory = 0.34f;  // a firefly cannot flash again sooner than this, so none flashes three times a second
        const float Attack = 0.08f;      // a firefly takes this long to light
        const int PathSteps = 128;

        // Fireflies gather in a few swarms that wander about the meadow (a quarter of them roam on their own), so the
        // cloud has a shape and a heart instead of an even sprinkle. Where each swarm hangs, how far its fireflies
        // keep from the middle of it.
        public const int Swarms = 5;
        const float Strays = 0.25f;
        static readonly float[] SwarmX = { 0.30f, -0.85f, 0.85f, -0.30f, 0.45f };
        static readonly float[] SwarmY = { 0.12f, 0.26f, 0.34f, -0.15f, -0.22f };
        static readonly float[] SwarmZ = { 0.05f, 0.25f, 0.30f, -0.40f, 0.40f };
        static readonly float[] SwarmReach = { 0.55f, 0.42f, 0.36f, 0.34f, 0.30f };

        // The lanterns' figure of eight: half its width, height and depth in metres, and how many metres of the
        // loop the school stretches over (most of it, so the eight is drawn whole in every frame).
        const float LoopX = 1f;
        const float LoopY = 0.45f;
        const float LoopZ = 0.35f;
        const float SchoolTrain = 5f;

        // Kites fly a fan on strings of different length from one anchor low in the middle, the bass kites at the
        // top of the fan and nearest the viewer, the treble kites on the low wings and further away (z grows away
        // from the viewer).
        static readonly float[] KiteX = { -1.49f, -1.41f, -0.79f, -0.3f, 0.29f, 0.8f, 1.41f, 1.46f };
        static readonly float[] KiteY = { -0.2f, 0.49f, 0.5f, 1.03f, 0.88f, 0.54f, 0.49f, -0.23f };
        static readonly float[] KiteZ = { 0.5f, 0.1f, -0.1f, -0.45f, -0.3f, -0.2f, 0.2f, 0.4f };

        public readonly FlockStyle Style;
        public readonly int Count;
        public readonly int Tail;
        public readonly float Bound;
        /// <summary>Tail points per agent: the head first, then a straight wake behind it.</summary>
        public readonly float[] Points;
        /// <summary>Brightness drive per agent, from the part of the spectrum it listens to.</summary>
        public readonly float[] Level;
        /// <summary>Event light per agent, 0..1: a bass wave passing by, or a firefly's own blink.</summary>
        public readonly float[] Flash;
        /// <summary>x, y and z velocity per agent, in metres a second.</summary>
        public readonly float[] Velocity;
        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public float Spread { get; private set; }
        public float Alignment { get; private set; }

        /// <summary>Radius in metres of the bass wave that travels through the spores or across the fireflies.</summary>
        public float WaveRadius => _front;
        /// <summary>Where on the floor the latest wave of firefly flashes began.</summary>
        public float WaveX => _originX;
        public float WaveZ => _originZ;
        /// <summary>
        /// How much of the latest wave is left, 0..1: full as it starts and nothing once a new one may begin
        /// (fireflies), or once it has left the cloud (spores).
        /// </summary>
        public float WaveStrength => Style == FlockStyle.Firefly
            ? _power * Math.Max(0f, 1f - (_front - FlashStart) / (FlashGap * FlashSpeed))
            : _power * Math.Max(0f, 1f - (_front - FrontStart) / 1.6f);
        /// <summary>How hard the kick that began the latest wave was, 0..1 (it does not fade).</summary>
        public float WavePower => _power;
        /// <summary>Fireflies: where swarm <paramref name="k"/> hangs now, and which swarm firefly <paramref name="i"/> keeps to (-1: a stray).</summary>
        public float SwarmCentreX(int k) => _sx[k];
        public float SwarmCentreY(int k) => _sy[k];
        public float SwarmCentreZ(int k) => _sz[k];
        public int SwarmOf(int i) => _swarm[i];

        readonly float[] _px;
        readonly float[] _py;
        readonly float[] _pz;
        readonly float[] _vx;
        readonly float[] _vy;
        readonly float[] _vz;
        readonly float[] _a;     // home or formation values; their meaning depends on the style
        readonly float[] _b;
        readonly float[] _c;
        readonly float[] _ox;    // kites: how far a hand has shoved them; fireflies: home
        readonly float[] _oy;
        readonly float[] _oz;
        readonly float[] _wx;    // kites: and how fast that shove is moving
        readonly float[] _wy;
        readonly float[] _wz;
        readonly float[] _clock; // fireflies: blink phase
        readonly float[] _since; // fireflies: seconds since the last flash began
        readonly float[] _peak;  // fireflies: how bright the current flash gets, a wave's more than a blink's
        readonly float[] _path;  // lanterns: length along the figure of eight
        readonly int[] _swarm;   // fireflies: the swarm each keeps to, -1 for a stray
        readonly float[] _sx;    // fireflies: where each swarm hangs now
        readonly float[] _sy;
        readonly float[] _sz;

        float _time;
        float _bass;
        float _mid;
        float _energy;
        float _quiet;
        float _swirl;
        float _lead;
        float _phase;
        float _gust;
        float _gustSpeed;
        float _sinceKick = 10f;  // kites: seconds since the last gust, so none comes three times a second
        float _front = 100f;     // radius of the travelling bass wave

        /// <summary>Kites: how far the last gust has lifted the line, in metres. The far rank of kites hops with it.</summary>
        public float Gust => _gust;
        float _power;
        float _originX;
        float _originY;
        float _originZ;
        float _push;
        float _lift;             // fireflies: a kick lifts and swells the swarms, 1 as it lands and fading away
        uint _seed = 2463534242u;

        public CreatureFlockSim(FlockStyle style)
        {
            Style = style;
            switch (style)
            {
                case FlockStyle.School:
                    Count = 36;
                    Tail = 6;
                    Bound = 1.5f;
                    break;
                case FlockStyle.Kite:
                    Count = 8;
                    Tail = 5;
                    Bound = 1.7f;
                    break;
                case FlockStyle.Firefly:
                    Count = 180;
                    Tail = 3;
                    Bound = 1.7f;
                    break;
                default:
                    Count = 48;
                    Tail = 4;
                    Bound = 1.55f;
                    break;
            }

            Points = new float[Count * Tail * 3];
            Level = new float[Count];
            Flash = new float[Count];
            Velocity = new float[Count * 3];
            _px = new float[Count];
            _py = new float[Count];
            _pz = new float[Count];
            _vx = new float[Count];
            _vy = new float[Count];
            _vz = new float[Count];
            _a = new float[Count];
            _b = new float[Count];
            _c = new float[Count];
            _ox = new float[Count];
            _oy = new float[Count];
            _oz = new float[Count];
            _wx = new float[Count];
            _wy = new float[Count];
            _wz = new float[Count];
            _clock = new float[Count];
            _since = new float[Count];
            _peak = new float[Count];
            _swarm = new int[Count];
            _sx = new float[Swarms];
            _sy = new float[Swarms];
            _sz = new float[Swarms];
            _path = style == FlockStyle.School ? MeasurePath() : null;
            for (int i = 0; i < Count; i++) Place(i);
            WritePoints();
        }

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            if (dt < 0.001f) dt = 0.001f;
            if (dt > 0.05f) dt = 0.05f;
            _time += dt;

            bool silent = features != null && features.Silent;
            bool live = features != null && !silent;
            _bass = Ease(_bass, live ? features.Bass : 0f, dt, 0.08f, 0.3f);
            _mid = Ease(_mid, live ? features.Mid : 0f, dt, 0.1f, 0.35f);
            _energy = Ease(_energy, live ? features.Energy : 0f, dt, 0.6f, 0.9f);
            _quiet = Ease(_quiet, silent ? 1f : 0f, dt, 1.2f, 0.25f);
            float kick = live && features.Beat ? 0.65f + 0.35f * CoreMath.Clamp01(features.BeatStrength) : 0f;
            bool sparkle = live && features.TrebleBeat;

            _push = 0f;
            switch (Style)
            {
                case FlockStyle.School:
                    MoveSchool(primary, secondary, dt);
                    break;
                case FlockStyle.Kite:
                    MoveKites(primary, secondary, kick, dt);
                    break;
                case FlockStyle.Firefly:
                    MoveFireflies(primary, secondary, kick, sparkle, dt);
                    break;
                default:
                    MoveSpores(primary, secondary, kick, dt);
                    break;
            }

            Listen(features, silent, dt);
            HandResponse = _push;
            Measure();
            WritePoints();
        }

        // ---- starting places ----

        void Place(int i)
        {
            switch (Style)
            {
                case FlockStyle.School:
                {
                    float along = i / (float)(Count - 1);
                    _a[i] = along;
                    _b[i] = i * 2.399963f;
                    _c[i] = 0.05f + 0.27f * (float)Math.Sin(Math.PI * (0.1 + 0.8 * along)) * (0.4f + 0.6f * Frac(i * 0.754877f));
                    SchoolTarget(i, out _px[i], out _py[i], out _pz[i], out float tx, out float ty, out float tz);
                    _vx[i] = tx * 0.2f;
                    _vy[i] = ty * 0.2f;
                    _vz[i] = tz * 0.2f;
                    break;
                }
                case FlockStyle.Kite:
                    _a[i] = KiteX[i];
                    _b[i] = KiteY[i];
                    _c[i] = KiteZ[i];
                    KiteTarget(i, out _px[i], out _py[i], out _pz[i]);
                    break;
                case FlockStyle.Firefly:
                {
                    // Most keep to a swarm and the drifting patch of air round its middle (_ox, _oy and _oz are then
                    // measured from that middle and bunch up there); the rest are strays with a fixed patch of their own.
                    float pick = Frac(i * 0.754877f);
                    int swarm = -1;
                    if (pick >= Strays)
                    {
                        float share = (pick - Strays) / (1f - Strays);
                        swarm = share < 0.34f ? 0 : share < 0.56f ? 1 : share < 0.73f ? 2 : share < 0.87f ? 3 : 4;
                    }

                    _swarm[i] = swarm;
                    if (swarm >= 0)
                    {
                        float reach = SwarmReach[swarm];
                        _ox[i] = (Next() + Next() - 1f) * reach;
                        _oy[i] = (Next() + Next() - 1f) * reach * 0.6f;
                        _oz[i] = (Next() + Next() - 1f) * reach * 0.75f;
                        SwarmAt(swarm, 0f, out float cx, out float cy, out float cz);
                        _px[i] = cx + _ox[i];
                        _py[i] = cy + _oy[i];
                        _pz[i] = cz + _oz[i];
                    }
                    else
                    {
                        float low = Next();
                        _px[i] = Range(-1.4f, 1.4f);
                        _py[i] = -0.6f + 1.15f * low * (0.35f + 0.65f * low);
                        _pz[i] = Range(-0.7f, 0.7f); // a meadow is wide and shallow, so the flat camera can come close
                        _ox[i] = _px[i]; // the patch of air it keeps to
                        _oy[i] = _py[i];
                        _oz[i] = _pz[i];
                    }

                    _a[i] = Range(0.75f, 1.25f);  // its own tempo
                    _b[i] = Range(0.5f, 1.5f);    // how restless it is
                    _c[i] = Range(0f, Turn);
                    _clock[i] = Next();
                    _since[i] = 10f;
                    _peak[i] = 0.55f;
                    break;
                }
                default:
                {
                    // Families: a mother cell (every sixth spore, the bass group) and five daughters that circle
                    // her, so the cloud has clumps and gaps instead of an even sprinkle. The mothers have homes
                    // on a golden spiral, half to nine tenths of the way out through the egg (a ball about 0.3 m
                    // wide at the centre stays empty, which is where a kick's wave starts). A daughter keeps a
                    // ring of her own round her mother: _a is its reach (0.34 to 0.5 m), _b where she is on it
                    // and _c how fast she turns, and which way.
                    int member = i % 6;
                    if (member == 0)
                    {
                        int family = i / 6;
                        int families = Math.Max(1, Count / 6);
                        float yn = 1f - 2f * (family + 0.5f) / families;
                        float rn = (float)Math.Sqrt(1f - yn * yn);
                        float angle = family * 2.399963f;
                        float shell = 0.5f + 0.4f * Frac(family * 0.618034f);
                        _a[i] = (float)Math.Cos(angle) * rn * shell * 1.18f;
                        _b[i] = yn * shell * 0.74f;
                        _c[i] = (float)Math.Sin(angle) * rn * shell * 0.82f;
                        _px[i] = _a[i];
                        _py[i] = _b[i];
                        _pz[i] = _c[i];
                        _vx[i] = _c[i] * 0.12f;
                        _vz[i] = -_a[i] * 0.12f;
                    }
                    else
                    {
                        int mother = i - member;
                        _a[i] = 0.34f + 0.16f * Frac(i * 0.754877f);
                        _b[i] = (i * 2.399963f) % Turn;
                        _c[i] = (0.75f + 0.5f * Frac(i * 0.618034f)) * ((member & 1) == 0 ? 1f : -1f);
                        SporeRing(i, out float rx, out float ry, out float rz, out _, out _, out _);
                        _px[i] = _px[mother] + rx;
                        _py[i] = _py[mother] + ry;
                        _pz[i] = _pz[mother] + rz;
                        _vx[i] = _vx[mother];
                        _vz[i] = _vz[mother];
                    }

                    break;
                }
            }
        }

        // Where daughter i sits on her ring round her mother, and how fast that point moves round it
        // (metres a second for each radian a second the daughter turns).
        void SporeRing(int i, out float x, out float y, out float z, out float vx, out float vy, out float vz)
        {
            float reach = _a[i];
            float tilt = 0.4f + 2.2f * Frac(i * 0.754877f);
            float ct = (float)Math.Cos(_b[i]);
            float st = (float)Math.Sin(_b[i]);
            float up = reach * 0.85f * (float)Math.Sin(tilt);
            float deep = reach * 0.9f * (float)Math.Cos(tilt);
            x = reach * ct;
            y = up * st;
            z = deep * st;
            vx = -reach * st;
            vy = up * ct;
            vz = deep * ct;
        }

        // ---- spores ----

        void MoveSpores(CreatureHand primary, CreatureHand secondary, float kick, float dt)
        {
            float cruise = CoreMath.Lerp(0.1f + 0.5f * Math.Max(_energy, 0.8f * _bass), 0.07f, _quiet);
            float spin = 0.06f + 0.16f * _energy + 0.08f * _bass; // under 18 degrees a second
            _swirl = (_swirl + spin * dt) % Turn;
            float cos = (float)Math.Cos(_swirl);
            float sin = (float)Math.Sin(_swirl);

            // A bass hit is a shell of pressure that leaves the middle of the cloud.
            float inner = _front;
            if (kick > 0f && _front > SporeGap)
            {
                inner = -1f;
                _front = FrontStart;
                _power = kick;
            }

            _front += WaveSpeed * dt;
            float relax = Math.Min(1f, dt * 1.4f);
            float pace = Math.Min(1f, dt * 2.2f);
            float fade = (float)Math.Exp(-dt / 0.35f);
            float orbit = CoreMath.Lerp(0.2f + 0.18f * _energy, 0.12f, _quiet); // radians a second, under 30 degrees

            for (int i = 0; i < Count; i++)
            {
                float x = _px[i];
                float y = _py[i];
                float z = _pz[i];
                bool daughter = i % 6 != 0;
                float dx, dy, dz;
                float follow = relax;
                if (daughter)
                {
                    // A daughter keeps to her mother: she follows her, and the point that circles her on the ring.
                    int mother = i - i % 6;
                    float turn = _c[i] * orbit;
                    _b[i] = (_b[i] + turn * dt) % Turn;
                    SporeRing(i, out float rx, out float ry, out float rz, out float rvx, out float rvy, out float rvz);
                    dx = _vx[mother] + (_px[mother] + rx - x) * 3f + rvx * turn;
                    dy = _vy[mother] + (_py[mother] + ry - y) * 3f + rvy * turn;
                    dz = _vz[mother] + (_pz[mother] + rz - z) * 3f + rvz * turn;
                    follow = Math.Min(1f, dt * 5f);
                }
                else
                {
                    float homeX = _a[i] * cos + _c[i] * sin;
                    float homeZ = -_a[i] * sin + _c[i] * cos;
                    Flow(x, y, z, _time, out float fx, out float fy, out float fz);

                    // Heading: the swirling field, the slow turn of the whole cloud and a pull toward home.
                    dx = fx * 0.8f + homeZ * 0.9f + (homeX - x) * 1.8f;
                    dy = fy * 0.6f + (_b[i] - y) * 1.8f;
                    dz = fz * 0.8f - homeX * 0.9f + (homeZ - z) * 1.8f;
                    Normalize(ref dx, ref dy, ref dz);
                    dx *= cruise;
                    dy *= cruise;
                    dz *= cruise;
                }

                for (int j = 0; j < Count; j++)
                {
                    if (j == i) continue;
                    float ox = x - _px[j];
                    float oy = y - _py[j];
                    float oz = z - _pz[j];
                    float d2 = ox * ox + oy * oy + oz * oz;
                    if (d2 > 0.09f || d2 < 1e-8f) continue;
                    float d = (float)Math.Sqrt(d2);
                    float push = (0.3f - d) / 0.3f * 0.6f / d;
                    dx += ox * push;
                    dy += oy * push;
                    dz += oz * push;
                }

                if (!daughter)
                {
                    // The big cells give each other a wide berth, so every family has room round it.
                    for (int j = 0; j < Count; j += 6)
                    {
                        if (j == i) continue;
                        float ox = x - _px[j];
                        float oy = y - _py[j];
                        float oz = z - _pz[j];
                        float d2 = ox * ox + oy * oy + oz * oz;
                        if (d2 > 0.5625f || d2 < 1e-8f) continue;
                        float d = (float)Math.Sqrt(d2);
                        float push = (0.75f - d) / 0.75f * 0.9f / d;
                        dx += ox * push;
                        dy += oy * push;
                        dz += oz * push;
                    }
                }

                _vx[i] += (dx - _vx[i]) * follow;
                _vy[i] += (dy - _vy[i]) * follow;
                _vz[i] += (dz - _vz[i]) * follow;

                // Settle back to the drifting speed after a shove. A daughter takes her mother's pace instead.
                float speed = Length(_vx[i], _vy[i], _vz[i]);
                if (!daughter && speed > 1e-4f)
                {
                    float k = 1f + (cruise - speed) / speed * pace;
                    _vx[i] *= k;
                    _vy[i] *= k;
                    _vz[i] *= k;
                }

                float ax = 0f;
                float ay = 0f;
                float az = 0f;
                Hand(i, primary, secondary, ref ax, ref ay, ref az);
                _vx[i] += ax * dt;
                _vy[i] += ay * dt;
                _vz[i] += az * dt;

                Flash[i] *= fade;
                float r = Length(x, y, z);
                if (r > inner && r <= _front && r > 1e-4f)
                {
                    float shove = 0.9f * _power / r;
                    _vx[i] += x * shove;
                    _vy[i] += y * shove;
                    _vz[i] += z * shove;
                    Flash[i] = _power;
                }

                _px[i] += _vx[i] * dt;
                _py[i] += _vy[i] * dt;
                _pz[i] += _vz[i] * dt;

                // Stay inside a soft egg shaped room.
                float ex = _px[i] / 1.45f;
                float ey = _py[i] / 0.95f;
                float ez = _pz[i] / 1.05f;
                float e = ex * ex + ey * ey + ez * ez;
                if (e > 1f)
                {
                    float pull = Math.Min(0.5f, (e - 1f) * 3f * dt);
                    _vx[i] -= _px[i] * pull;
                    _vy[i] -= _py[i] * pull;
                    _vz[i] -= _pz[i] * pull;
                    if (e > 1.4f)
                    {
                        float k = (float)Math.Sqrt(1.4f / e);
                        _px[i] *= k;
                        _py[i] *= k;
                        _pz[i] *= k;
                    }
                }
            }
        }

        // ---- lanterns ----

        void MoveSchool(CreatureHand primary, CreatureHand secondary, float dt)
        {
            float cruise = CoreMath.Lerp(0.17f + 0.3f * _energy + 0.38f * _bass, 0.16f, _quiet);
            _lead = (_lead + cruise * dt) % _path[PathSteps];
            float follow = Math.Min(1f, dt * 4f);

            for (int i = 0; i < Count; i++)
            {
                SchoolTarget(i, out float tx, out float ty, out float tz, out float hx, out float hy, out float hz);
                float dx = hx * cruise + (tx - _px[i]) * 2.4f;
                float dy = hy * cruise + (ty - _py[i]) * 2.4f;
                float dz = hz * cruise + (tz - _pz[i]) * 2.4f;
                for (int j = 0; j < Count; j++)
                {
                    if (j == i) continue;
                    float ox = _px[i] - _px[j];
                    float oy = _py[i] - _py[j];
                    float oz = _pz[i] - _pz[j];
                    float d2 = ox * ox + oy * oy + oz * oz;
                    if (d2 > 0.0324f || d2 < 1e-8f) continue;
                    float d = (float)Math.Sqrt(d2);
                    float push = (0.18f - d) / 0.18f * 0.5f / d;
                    dx += ox * push;
                    dy += oy * push;
                    dz += oz * push;
                }

                _vx[i] += (dx - _vx[i]) * follow;
                _vy[i] += (dy - _vy[i]) * follow;
                _vz[i] += (dz - _vz[i]) * follow;

                float ax = 0f;
                float ay = 0f;
                float az = 0f;
                Hand(i, primary, secondary, ref ax, ref ay, ref az);
                _vx[i] += ax * dt;
                _vy[i] += ay * dt;
                _vz[i] += az * dt;

                _px[i] += _vx[i] * dt;
                _py[i] += _vy[i] * dt;
                _pz[i] += _vz[i] * dt;
            }
        }

        // Where lantern i belongs, and which way the stream runs there.
        void SchoolTarget(int i, out float x, out float y, out float z, out float tx, out float ty, out float tz)
        {
            float u = PathAngle(_lead - _a[i] * SchoolTrain - Frac(i * 0.37f) * 0.08f);
            float su = (float)Math.Sin(u);
            float cu = (float)Math.Cos(u);
            x = LoopX * su;
            y = LoopY * (float)Math.Sin(2f * u);
            z = LoopZ * cu;
            tx = LoopX * cu;
            ty = 2f * LoopY * (float)Math.Cos(2f * u);
            tz = -LoopZ * su;
            Normalize(ref tx, ref ty, ref tz);

            // Two directions across the stream, so the school has a round body and not a single file.
            float nx = -tz;
            float ny = 0f;
            float nz = tx;
            Normalize(ref nx, ref ny, ref nz);
            float bx = ty * nz - tz * ny;
            float by = tz * nx - tx * nz;
            float bz = tx * ny - ty * nx;
            float radius = _c[i] + 0.025f * (float)Math.Sin(_time * 1.6f + i * 1.3f);
            float side = (float)Math.Cos(_b[i]) * radius;
            float lift = (float)Math.Sin(_b[i]) * radius;
            x += nx * side + bx * lift;
            y += ny * side + by * lift;
            z += nz * side + bz * lift;
        }

        static float[] MeasurePath()
        {
            var length = new float[PathSteps + 1];
            float px = 0f;
            float py = 0f;
            float pz = LoopZ;
            for (int k = 1; k <= PathSteps; k++)
            {
                float u = k * Turn / PathSteps;
                float x = LoopX * (float)Math.Sin(u);
                float y = LoopY * (float)Math.Sin(2f * u);
                float z = LoopZ * (float)Math.Cos(u);
                length[k] = length[k - 1] + Length(x - px, y - py, z - pz);
                px = x;
                py = y;
                pz = z;
            }

            return length;
        }

        float PathAngle(float distance)
        {
            float total = _path[PathSteps];
            distance %= total;
            if (distance < 0f) distance += total;
            int low = 0;
            int high = PathSteps;
            while (high - low > 1)
            {
                int middle = (low + high) / 2;
                if (_path[middle] <= distance) low = middle;
                else high = middle;
            }

            float span = _path[high] - _path[low];
            float f = span > 1e-6f ? (distance - _path[low]) / span : 0f;
            return (low + f) * (Turn / PathSteps);
        }

        // ---- kites ----

        void MoveKites(CreatureHand primary, CreatureHand secondary, float kick, float dt)
        {
            float wind = CoreMath.Lerp(0.35f + 0.9f * _energy + 0.75f * _bass, 0.22f, _quiet);
            _phase = (_phase + dt * (0.6f + 1.7f * wind)) % (Turn * 100f);

            // A bass hit is a gust that lifts the whole line about a hand's width. The spring is stiff, so the hop
            // peaks about a tenth of a second after the kick and the line is level again before the next one. No
            // gust comes sooner than 0.34 s after the last, so the line never hops three times a second.
            _sinceKick += dt;
            if (kick > 0f)
            {
                if (_sinceKick < 0.34f) kick = 0f;
                else _sinceKick = 0f;
            }

            if (kick > 0f) _gustSpeed = Math.Min(4f, _gustSpeed + 3f * kick);
            _gustSpeed += (-110f * _gust - 12f * _gustSpeed) * dt;
            _gust += _gustSpeed * dt;
            float fade = (float)Math.Exp(-dt / 0.3f);

            for (int i = 0; i < Count; i++)
            {
                float ax = 0f;
                float ay = 0f;
                float az = 0f;
                Hand(i, primary, secondary, ref ax, ref ay, ref az);
                _wx[i] += (ax - 9f * _ox[i] - 3.5f * _wx[i]) * dt;
                _wy[i] += (ay - 9f * _oy[i] - 3.5f * _wy[i]) * dt;
                _wz[i] += (az - 9f * _oz[i] - 3.5f * _wz[i]) * dt;
                _ox[i] += _wx[i] * dt;
                _oy[i] += _wy[i] * dt;
                _oz[i] += _wz[i] * dt;

                KiteTarget(i, out float x, out float y, out float z);
                x += _ox[i];
                y += _oy[i];
                z += _oz[i];
                _vx[i] = (x - _px[i]) / dt;
                _vy[i] = (y - _py[i]) / dt;
                _vz[i] = (z - _pz[i]) / dt;
                _px[i] = x;
                _py[i] = y;
                _pz[i] = z;
                Flash[i] = Math.Max(Flash[i] * fade, kick);
            }
        }

        // A figure of eight round the kite's own spot; neighbours fly it a beat apart.
        void KiteTarget(int i, out float x, out float y, out float z)
        {
            float phase = _phase - i * 0.33f;
            float reach = 0.8f + 0.35f * _mid;
            x = _a[i] + 0.24f * reach * (float)Math.Sin(phase);
            y = _b[i] + 0.13f * reach * (float)Math.Sin(2f * phase) + _gust * (0.8f + 0.4f * Frac(i * 0.618034f));
            z = _c[i] + 0.14f * reach * (float)Math.Sin(phase + 1.3f);
        }

        // ---- fireflies ----

        void MoveFireflies(CreatureHand primary, CreatureHand secondary, float kick, bool sparkle, float dt)
        {
            float cruise = CoreMath.Lerp(0.07f + 0.1f * _energy + 0.38f * _bass, 0.05f, _quiet);
            float tempo = CoreMath.Lerp(0.14f + 0.55f * _energy, 0.12f, _quiet); // own blinks a second

            // A bass hit is a wave of flashes that spreads across the meadow. It is the brightest thing the
            // fireflies do, and waves are at least FlashGap apart, so the meadow never strobes.
            // The swarms wander about the meadow, and a kick lifts and swells them a little.
            _lift -= _lift * Math.Min(1f, dt * 3.5f);
            for (int s = 0; s < Swarms; s++) SwarmAt(s, _time, out _sx[s], out _sy[s], out _sz[s]);

            float inner = _front;
            if (kick > 0f && _front > FlashStart + FlashGap * FlashSpeed)
            {
                // The wave springs from one of the swarms, which flares first as the wave spreads over the meadow.
                int source = Math.Min(Swarms - 1, (int)(Next() * Swarms));
                inner = -1f;
                _front = FlashStart;
                _power = kick;
                _originX = _sx[source] + Range(-0.1f, 0.1f);
                _originY = -0.4f;
                _originZ = _sz[source] + Range(-0.1f, 0.1f);
                _lift = 1f;
            }

            _front += FlashSpeed * dt;
            float inner2 = inner < 0f ? -1f : inner * inner;
            float front2 = _front * _front;
            if (sparkle)
            {
                for (int n = 0; n < 10; n++) Ignite((int)(Next() * Count) % Count, 0.7f);
            }

            float relax = Math.Min(1f, dt * 2.5f);
            float pace = Math.Min(1f, dt * 3f);
            for (int i = 0; i < Count; i++)
            {
                float x = _px[i];
                float y = _py[i];
                float z = _pz[i];
                // Its patch of air: round the middle of its swarm (which a kick lifts and swells), or fixed for a stray.
                float homeX = _ox[i];
                float homeY = _oy[i];
                float homeZ = _oz[i];
                int swarm = _swarm[i];
                float hold = 1.4f;
                if (swarm >= 0)
                {
                    float swell = 1f + 0.2f * _lift;
                    homeX = _sx[swarm] + homeX * swell;
                    homeY = _sy[swarm] + homeY * swell + 0.07f * _lift;
                    homeZ = _sz[swarm] + homeZ * swell;
                    hold = 2.4f; // a swarm holds together; a stray wanders further from its patch
                }

                FireflyFlow(x * 1.6f, y * 1.9f, z * 1.6f, _time * 0.7f, out float fx, out float fy, out float fz);
                float restless = _time * _b[i] + _c[i];
                float dx = fx * 0.8f + FastSin(restless * 1.3f) * 0.6f + (homeX - x) * hold;
                float dy = fy * 0.4f + FastSin(restless * 1.7f + 2f) * 0.4f + (homeY - y) * hold;
                float dz = fz * 0.8f + FastSin(restless + 1.5707964f) * 0.6f + (homeZ - z) * hold;
                Normalize(ref dx, ref dy, ref dz);
                float own = cruise * _a[i];
                dx *= own;
                dy *= own;
                dz *= own;

                if (x > 1.4f) dx -= (x - 1.4f) * 1.5f;
                else if (x < -1.4f) dx -= (x + 1.4f) * 1.5f;
                if (y > 0.55f) dy -= (y - 0.55f) * 1.5f;
                else if (y < -0.58f) dy -= (y + 0.58f) * 2.5f;
                if (z > 0.72f) dz -= (z - 0.72f) * 1.5f;
                else if (z < -0.72f) dz -= (z + 0.72f) * 1.5f;

                _vx[i] += (dx - _vx[i]) * relax;
                _vy[i] += (dy - _vy[i]) * relax;
                _vz[i] += (dz - _vz[i]) * relax;
                float speed = Length(_vx[i], _vy[i], _vz[i]);
                if (speed > 1e-4f)
                {
                    float k = 1f + (own - speed) / speed * pace;
                    _vx[i] *= k;
                    _vy[i] *= k;
                    _vz[i] *= k;
                }

                float ax = 0f;
                float ay = 0f;
                float az = 0f;
                Hand(i, primary, secondary, ref ax, ref ay, ref az);
                _vx[i] += ax * dt;
                _vy[i] += ay * dt;
                _vz[i] += az * dt;

                _px[i] = CoreMath.Clamp(x + _vx[i] * dt, -1.6f, 1.6f);
                _py[i] = CoreMath.Clamp(y + _vy[i] * dt, -0.64f, 0.72f);
                _pz[i] = CoreMath.Clamp(z + _vz[i] * dt, -0.95f, 0.95f);

                // The blink: each keeps its own clock, so a change of tempo never scrambles it. A blink of its
                // own only gets half bright; the wave of a kick lights it fully.
                _clock[i] += dt * tempo * _a[i];
                if (_clock[i] >= 1f)
                {
                    _clock[i] -= 1f;
                    Ignite(i, 0.55f);
                }

                float wx = x - _originX;
                float wy = y - _originY;
                float wz = z - _originZ;
                float far2 = wx * wx + wy * wy + wz * wz;
                if (far2 > inner2 && far2 <= front2) Ignite(i, _power);
                _since[i] += dt;
                Flash[i] = Blink(_since[i], tempo * _a[i], _peak[i]) * _peak[i];
            }
        }

        // Start a flash from whatever light the firefly is already showing, so it never dips first. A firefly
        // that has only just flashed ignores the call, which keeps each one under three flashes a second.
        void Ignite(int i, float peak)
        {
            if (_since[i] <= Refractory || peak < 0.05f) return;
            _peak[i] = peak;
            _since[i] = Flash[i] / peak * Attack;
        }

        // Quick to light, slower to fade, and dark for more than half of every cycle. The flash of a wave
        // (peak above a blink's 0.55) fades a quarter quicker, so a kick pumps instead of smearing.
        static float Blink(float since, float tempo, float peak)
        {
            if (since < Attack) return since / Attack;
            float decay = Math.Min(0.26f, 0.155f / Math.Max(0.2f, tempo));
            decay *= 1f - 0.25f * CoreMath.Clamp01((peak - 0.55f) / 0.4f);
            return (float)Math.Exp(-(since - Attack) / decay);
        }

        // ---- shared ----

        // Push away from an open hand, gather toward a pinch.
        void Hand(int i, CreatureHand primary, CreatureHand secondary, ref float ax, ref float ay, ref float az)
        {
            CreatureHand hand = CreatureHands.Nearest(primary, secondary, _px[i], _py[i], _pz[i]);
            if (!hand.Active) return;
            float hx = _px[i] - hand.X;
            float hy = _py[i] - hand.Y;
            float hz = _pz[i] - hand.Z;
            float d = Length(hx, hy, hz);
            if (d >= Reach || d <= 1e-4f) return;
            float fall = 1f - d / Reach;
            fall *= fall * CreatureHands.Weight(hand);
            float push = (hand.Pinching ? -1.6f : 2.4f) * fall * 3f / d;
            ax += hx * push;
            ay += hy * push;
            az += hz * push;
            if (fall > _push) _push = fall;
        }

        void Listen(AudioFeatures features, bool silent, float dt)
        {
            for (int i = 0; i < Count; i++)
            {
                if (Style == FlockStyle.Firefly)
                {
                    // A faint ember between blinks, brighter with the mids.
                    Level[i] = 0.08f + 0.14f * _mid + Flash[i];
                    continue;
                }

                float target;
                if (silent || features == null)
                {
                    target = 0.14f;
                }
                else if (Style == FlockStyle.School)
                {
                    target = CreatureHands.SampleBand(features, Frac(i * 0.381966f));
                }
                else if (Style == FlockStyle.Kite)
                {
                    // Bass in the middle of the line, highs on the wings, the same on both sides.
                    int half = Count / 2;
                    int rank = i < half ? half - 1 - i : i - half;
                    target = CreatureHands.BandGroup(features, rank, half);
                }
                else
                {
                    target = CreatureHands.BandGroup(features, i % 6, 6);
                }

                Level[i] = Ease(Level[i], target, dt, 0.05f, 0.28f);
            }
        }

        void Measure()
        {
            float meanX = 0f;
            float meanY = 0f;
            float meanZ = 0f;
            float speed = 0f;
            for (int i = 0; i < Count; i++)
            {
                meanX += _px[i];
                meanY += _py[i];
                meanZ += _pz[i];
                speed += Length(_vx[i], _vy[i], _vz[i]);
            }

            meanX /= Count;
            meanY /= Count;
            meanZ /= Count;
            float spread = 0f;
            for (int i = 0; i < Count; i++) spread += Length(_px[i] - meanX, _py[i] - meanY, _pz[i] - meanZ);

            float near = Style == FlockStyle.Kite ? 1.6f : Style == FlockStyle.School ? 0.7f : 0.6f;
            float near2 = near * near;
            int stride = Style == FlockStyle.Firefly ? 15 : 1; // a sample is enough for the large swarm
            float alignSum = 0f;
            int alignCount = 0;
            for (int i = 0; i < Count; i += stride)
            {
                float nx = 0f;
                float ny = 0f;
                float nz = 0f;
                int found = 0;
                for (int j = 0; j < Count; j++)
                {
                    if (j == i) continue;
                    float ox = _px[j] - _px[i];
                    float oy = _py[j] - _py[i];
                    float oz = _pz[j] - _pz[i];
                    if (ox * ox + oy * oy + oz * oz > near2) continue;
                    nx += _vx[j];
                    ny += _vy[j];
                    nz += _vz[j];
                    found++;
                }

                if (found == 0) continue;
                Normalize(ref nx, ref ny, ref nz);
                float ix = _vx[i];
                float iy = _vy[i];
                float iz = _vz[i];
                Normalize(ref ix, ref iy, ref iz);
                alignSum += ix * nx + iy * ny + iz * nz;
                alignCount++;
            }

            SpectrumResponse = speed / Count;
            Spread = spread / Count;
            Alignment = alignCount > 0 ? alignSum / alignCount : 0f;
        }

        void WritePoints()
        {
            float wake = Style == FlockStyle.School ? 0.42f
                : Style == FlockStyle.Kite ? 0.55f
                : Style == FlockStyle.Firefly ? 0.08f
                : 0.18f;
            for (int i = 0; i < Count; i++)
            {
                float tx = -_vx[i];
                float ty = -_vy[i];
                float tz = -_vz[i];
                Normalize(ref tx, ref ty, ref tz);
                for (int s = 0; s < Tail; s++)
                {
                    float u = Tail <= 1 ? 0f : s / (float)(Tail - 1);
                    int o = (i * Tail + s) * 3;
                    Points[o] = _px[i] + tx * wake * u;
                    Points[o + 1] = _py[i] + ty * wake * u;
                    Points[o + 2] = _pz[i] + tz * wake * u;
                }

                Velocity[i * 3] = _vx[i];
                Velocity[i * 3 + 1] = _vy[i];
                Velocity[i * 3 + 2] = _vz[i];
            }
        }

        // Where a swarm hangs at a time: a slow wander round its own spot of the meadow.
        static void SwarmAt(int k, float t, out float x, out float y, out float z)
        {
            x = SwarmX[k] + 0.28f * FastSin(t * (0.09f + 0.017f * k) + 1.7f * k);
            y = SwarmY[k] + 0.14f * FastSin(t * (0.11f + 0.013f * k) + 0.9f * k + 1f);
            z = SwarmZ[k] + 0.14f * FastSin(t * (0.07f + 0.011f * k) + 2.3f * k);
        }

        // The swirling field of Flow in single precision: the fireflies read it on every tick.
        static void FireflyFlow(float x, float y, float z, float t, out float fx, out float fy, out float fz)
        {
            fx = (FastSin(1.7f * y + 0.31f * t) + FastSin(1.3f * z - 0.23f * t + 1.1f)) * 0.6f;
            fy = (FastSin(1.5f * z + 0.27f * t + 2f) + FastSin(1.9f * x + 0.19f * t)) * 0.6f;
            fz = (FastSin(1.6f * x - 0.29f * t + 4f) + FastSin(1.4f * y + 0.21f * t + 0.5f)) * 0.6f;
        }

        // A sine good to about 0.001 for a fraction of the cost of Math.Sin.
        static float FastSin(float x)
        {
            x -= Turn * (int)(x * 0.15915494f);
            if (x > 3.1415927f) x -= Turn;
            else if (x < -3.1415927f) x += Turn;
            float y = x * (1.2732395f - 0.4052847f * Math.Abs(x));
            return y * (0.225f * (Math.Abs(y) - 1f) + 1f);
        }

        // A gentle swirling field. No component depends on its own axis, so it never piles things up.
        static void Flow(float x, float y, float z, float t, out float fx, out float fy, out float fz)
        {
            fx = (float)(Math.Sin(1.7 * y + 0.31 * t) + Math.Sin(1.3 * z - 0.23 * t + 1.1)) * 0.6f;
            fy = (float)(Math.Sin(1.5 * z + 0.27 * t + 2.0) + Math.Sin(1.9 * x + 0.19 * t)) * 0.6f;
            fz = (float)(Math.Sin(1.6 * x - 0.29 * t + 4.0) + Math.Sin(1.4 * y + 0.21 * t + 0.5)) * 0.6f;
        }

        static float Ease(float current, float target, float dt, float rise, float fall)
        {
            return current + (target - current) * CoreMath.SmoothingFactor(dt, target > current ? rise : fall);
        }

        static float Length(float x, float y, float z)
        {
            return (float)Math.Sqrt(x * x + y * y + z * z);
        }

        static void Normalize(ref float x, ref float y, ref float z)
        {
            float m = (float)Math.Sqrt(x * x + y * y + z * z);
            if (m < 1e-5f)
            {
                x = 0f;
                y = 0f;
                z = 1f;
                return;
            }

            x /= m;
            y /= m;
            z /= m;
        }

        static float Frac(float value)
        {
            return value - (float)Math.Floor(value);
        }

        float Next()
        {
            _seed ^= _seed << 13;
            _seed ^= _seed >> 17;
            _seed ^= _seed << 5;
            return (_seed & 0xFFFFFF) / 16777216f;
        }

        float Range(float from, float to)
        {
            return from + (to - from) * Next();
        }
    }

    public static class FlockChecks
    {
        public static void Run()
        {
            CheckStyle(FlockStyle.Spore);
            CheckStyle(FlockStyle.School);
            CheckStyle(FlockStyle.Kite);
            CheckStyle(FlockStyle.Firefly);
            CheckWaves();
            var spore = new CreatureFlockSim(FlockStyle.Spore);
            var kite = new CreatureFlockSim(FlockStyle.Kite);
            var school = new CreatureFlockSim(FlockStyle.School);
            var fly = new CreatureFlockSim(FlockStyle.Firefly);
            Expect(spore.Count != kite.Count, "counts differ");
            Expect(school.Tail != fly.Tail, "tails differ");
            Expect(spore.Tail != school.Tail, "spore is not a school");
        }

        static void CheckStyle(FlockStyle style)
        {
            var quietSim = new CreatureFlockSim(style);
            var loudSim = new CreatureFlockSim(style);
            AudioFeatures quiet = Tone(0.05f, 0.05f, 0.05f, false);
            AudioFeatures loud = Tone(0.92f, 0.84f, 0.7f, false);
            for (int i = 0; i < 30; i++)
            {
                quietSim.Tick(quiet, default(CreatureHand), default(CreatureHand), 0.05f);
                loudSim.Tick(loud, default(CreatureHand), default(CreatureHand), 0.05f);
            }

            Expect(loudSim.SpectrumResponse > quietSim.SpectrumResponse + 0.25f, style + " speed " + loudSim.SpectrumResponse);
            Expect(loudSim.Spread > 0.12f, style + " did not collapse");
            Expect(loudSim.Alignment > 0.15f, style + " alignment " + loudSim.Alignment);

            var hand = CreatureHand.At(loudSim.Points[0] + 0.2f, loudSim.Points[1], loudSim.Points[2], pinch: false, strength: 1f);
            loudSim.Tick(loud, hand, default(CreatureHand), 0.05f);
            Expect(loudSim.HandResponse > 0.35f, style + " hand " + loudSim.HandResponse);
            Expect(loudSim.Spread > 0.12f, style + " hand did not erase the flock");
        }

        // The kick's wave of flashes must stand clear of the fireflies' own blinking, and a wave, spore or
        // firefly, may not start again within a third of a second of the last.
        static void CheckWaves()
        {
            AudioFeatures steady = Tone(0.5f, 0.5f, 0.3f, false);
            steady.Energy = 0.65f;
            AudioFeatures kick = Tone(0.9f, 0.5f, 0.3f, true);
            kick.Energy = 0.65f;
            kick.BeatStrength = 1f;

            var fly = new CreatureFlockSim(FlockStyle.Firefly);
            float busiest = 0f;
            for (int i = 0; i < 150; i++)
            {
                fly.Tick(steady, default(CreatureHand), default(CreatureHand), 0.02f);
                for (int j = 0; j < fly.Count; j++) busiest = Math.Max(busiest, fly.Flash[j]);
            }

            Expect(busiest <= 0.56f, "firefly blink " + busiest);
            fly.Tick(kick, default(CreatureHand), default(CreatureHand), 0.02f);
            for (int i = 0; i < 4; i++) fly.Tick(steady, default(CreatureHand), default(CreatureHand), 0.02f);
            int lit = 0;
            for (int j = 0; j < fly.Count; j++)
            {
                if (fly.Flash[j] >= 0.45f) lit++;
            }

            Expect(lit >= 25, "firefly wave lit " + lit);
            float radius = fly.WaveRadius;
            fly.Tick(kick, default(CreatureHand), default(CreatureHand), 0.02f);
            Expect(fly.WaveRadius > radius, "firefly wave restarted too soon");

            var spore = new CreatureFlockSim(FlockStyle.Spore);
            for (int i = 0; i < 20; i++) spore.Tick(steady, default(CreatureHand), default(CreatureHand), 0.02f);
            spore.Tick(kick, default(CreatureHand), default(CreatureHand), 0.02f);
            for (int i = 0; i < 9; i++) spore.Tick(steady, default(CreatureHand), default(CreatureHand), 0.02f);
            radius = spore.WaveRadius;
            spore.Tick(kick, default(CreatureHand), default(CreatureHand), 0.02f);
            Expect(spore.WaveRadius > radius, "spore wave restarted too soon");
        }

        static AudioFeatures Tone(float bass, float mid, float treble, bool beat)
        {
            var features = new AudioFeatures(48, 32);
            for (int i = 0; i < features.BandCount; i++)
            {
                float t = i / (float)(features.BandCount - 1);
                features.Bands[i] = t < 0.34f ? bass : t < 0.67f ? mid : treble;
            }

            features.Bass = bass;
            features.Mid = mid;
            features.Treble = treble;
            features.Loudness = (bass + mid + treble) / 3f;
            features.Rms = features.Loudness;
            features.Pulse = beat ? 1f : bass * 0.2f;
            features.Beat = beat;
            return features;
        }

        static void Expect(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("flock check failed: " + message);
        }
    }
}
