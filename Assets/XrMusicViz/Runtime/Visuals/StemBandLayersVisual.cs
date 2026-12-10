using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// The mix pulled apart into three tiers, bass at the bottom: a wall of light for the low sixteen bands, a braid
    /// of three strands in a faint mist for the middle sixteen and a crown of needles for the top sixteen. Each tier is mirrored left
    /// and right with the mirror always facing the viewer, and each swells on its own hits. Kicks also push rings
    /// across the floor, throw sparks and send a pulse climbing the four threads that tie the tiers together; the
    /// pulse lights the braid and the crown as it passes them. Three draw calls.
    /// </summary>
    public sealed class StemBandLayersVisual : VisualBase
    {
        const int WallColumns = 129; // the last column repeats the first: 128 steps, four to each of the 32 band nodes
        const int RingPoints = 81;
        const int BraidPoints = 121; // 120 steps: six turns of the braid, twenty steps each, so the curves stay round
        const int Needles = 48;
        const int Threads = 4;
        const int ThreadPoints = 33;
        const int Rings = 3;
        const int Pulses = 5;
        const int Beads = 8;
        const int BeadDots = 4;
        const int Caps = 30;         // a peak-hold bead over each of the wall's sixteen bands, mirrored (the two on the axis once)
        const int BeltColumns = 65;  // the mist round the braid
        const int FloorVertices = 4;
        const int Dots = Needles + Beads * BeadDots + Pulses * Threads + Caps;

        // Where each part of the light mesh starts: wall columns, mist columns, the floor quad, then the dots.
        const int BeltStart = WallColumns * 2;
        const int FloorStart = BeltStart + BeltColumns * 2;
        const int DotStart = FloorStart + FloorVertices;

        // Strand numbers.
        const int RimStrand = 0;
        const int BaseStrand = 1;
        const int RingStrand = 2;
        const int BraidStrand = RingStrand + Rings;
        const int CrownStrand = BraidStrand + 3;
        const int ThreadStrand = CrownStrand + 1;
        const int NeedleStrand = ThreadStrand + Threads;
        const int StrandCount = NeedleStrand + Needles;

        // Dot numbers.
        const int BeadDot = Needles;
        const int PulseDot = BeadDot + Beads * BeadDots;
        const int CapDot = PulseDot + Pulses * Threads;

        const float BassY = -0.5f;
        const float BassR = 0.94f;
        const float MidY = 0.12f;
        const float MidR = 0.64f;
        const float TrebleY = 0.58f;
        const float TrebleR = 0.5f;
        const float PulseTime = 0.8f;
        const float RingTime = 0.8f;
        const float FloorExtent = 1.45f;
        const float WallRest = 0.14f;
        const float WallSpan = 0.44f;
        const float Middle = (MidY - BassY) / (TrebleY - BassY);

        static readonly int SpinId = Shader.PropertyToID("_Spin");

        readonly float[] _band = new float[48];
        readonly float[] _cap = new float[16];
        readonly float[] _ringAge = new float[Rings];
        readonly float[] _ringStrength = new float[Rings];
        readonly float[] _pulseAge = new float[Pulses];
        readonly float[] _pulseStrength = new float[Pulses];
        readonly float[] _beadAngle = new float[Beads];
        readonly float[] _beadSpeed = new float[Beads];
        readonly float[] _beadAge = new float[Beads];
        readonly float[] _spring = new float[3];
        readonly float[] _springVelocity = new float[3];

        // Angles that never change, so each frame only rotates them by the tier's yaw.
        readonly Vector2[] _wallAngle = new Vector2[WallColumns];
        readonly Vector2[] _wallWave = new Vector2[WallColumns];
        readonly float[] _wallMirror = new float[WallColumns];
        readonly Vector2[] _beltAngle = new Vector2[BeltColumns];
        readonly float[] _beltMirror = new float[BeltColumns];
        readonly Vector2[] _ringAngle = new Vector2[RingPoints];
        readonly float[] _ringRadians = new float[RingPoints];
        readonly Vector2[] _braidAngle = new Vector2[BraidPoints];
        readonly float[] _braidRadians = new float[BraidPoints];
        readonly Vector2[] _braidPhase = new Vector2[BraidPoints * 3];
        readonly Vector2[] _needleAngle = new Vector2[Needles];
        readonly float[] _needleRadians = new float[Needles];
        readonly Vector2[] _capDir = new Vector2[Caps];
        readonly int[] _capBand = new int[Caps];
        readonly Color[] _climb = new Color[ThreadPoints];
        readonly float[] _glow = new float[ThreadPoints];
        readonly Color[] _braidTint = new Color[3];
        readonly bool[] _ringShown = new bool[Rings];

        Vector3[] _positions;
        Color[] _colors;
        Vector2[] _sizes;
        Bounds _bounds;
        Mesh _light;
        Material _lightMaterial;
        StemBandStrands _strands;
        CascadeStreaks _sparks;
        System.Random _random;
        float _clock;
        float _twist;
        float _spin;
        float _braidYaw;
        float _crownYaw;
        float _threadYaw;
        float _dustOwed;
        float _idleWait;
        float _relayBraid;
        float _relayCrown;
        int _nextRing;
        int _nextPulse;
        int _nextBead;
        int _trebleCount;
        Vector2 _toEye = new Vector2(0f, -1f); // the way the camera lies from the middle of the stage, on the floor plane

        public override string Name => "Stem Band Layers";

        // The tiers are wide (the wall is 1.9 m across) and the whole stack 1.45 m tall; the box lets the flat
        // camera come in until it fills a landscape window.
        public override VisualFraming Framing => new VisualFraming(1.05f, 0.16f, -14f, StagePlacement.Ground, 1.15f, 0.85f, 0.4f);

        protected override void OnBuild()
        {
            _random = new System.Random(316);
            _clock = 0f;
            _twist = 0f;
            _spin = 0f;
            _braidYaw = 0f;
            _crownYaw = 0f;
            _threadYaw = 0f;
            _dustOwed = 0f;
            _idleWait = 1.5f;
            _relayBraid = 0f;
            _relayCrown = 0f;
            _nextRing = _nextPulse = _nextBead = 0;
            _trebleCount = 0;
            _toEye = new Vector2(0f, -1f);
            for (int i = 0; i < 3; i++) _spring[i] = _springVelocity[i] = 0f;
            for (int i = 0; i < 16; i++) _cap[i] = 0f;
            for (int i = 0; i < Rings; i++)
            {
                _ringAge[i] = RingTime;
                _ringStrength[i] = 0f;
                _ringShown[i] = true;
            }

            for (int i = 0; i < Pulses; i++)
            {
                _pulseAge[i] = PulseTime * 2f;
                _pulseStrength[i] = 0f;
            }

            for (int i = 0; i < Beads; i++) _beadAge[i] = 10f;
            BuildTables();

            var counts = new int[StrandCount];
            var closed = new bool[StrandCount];
            counts[RimStrand] = WallColumns;
            closed[RimStrand] = true;
            counts[BaseStrand] = RingPoints;
            closed[BaseStrand] = true;
            for (int i = 0; i < Rings; i++)
            {
                counts[RingStrand + i] = RingPoints;
                closed[RingStrand + i] = true;
            }

            for (int i = 0; i < 3; i++)
            {
                counts[BraidStrand + i] = BraidPoints;
                closed[BraidStrand + i] = true;
            }

            counts[CrownStrand] = RingPoints;
            closed[CrownStrand] = true;
            for (int i = 0; i < Threads; i++) counts[ThreadStrand + i] = ThreadPoints;
            for (int i = 0; i < Needles; i++) counts[NeedleStrand + i] = 3;

            // From the floor to the tips of the tallest needles, and a little past the wall for the rings it sends out.
            _bounds = new Bounds(new Vector3(0f, 0.3f, 0f), new Vector3(2.4f, 1.64f, 2.4f));
            _strands = new StemBandStrands("Stem Strands", counts, closed, Root, Context.BarMaterial, _bounds, "XrMusicViz/StemBandRibbon");
            BuildLight(_bounds);
            _sparks = new CascadeStreaks("Stem Sparks", 1024, Root, Context.BarMaterial, _bounds);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _clock += dt;
            OrbitalRamp.FillBands(_band, features.Bands);

            float turn = 4f + 13f * features.Energy;
            _braidYaw = Mathf.Repeat(_braidYaw - dt * turn, 360f);
            _crownYaw = Mathf.Repeat(_crownYaw + dt * turn * 1.1f, 360f);
            _threadYaw = Mathf.Repeat(_threadYaw + dt * turn * 0.45f, 360f);
            _twist = Mathf.Repeat(_twist + dt * (0.5f + 2.6f * features.Mid), Mathf.PI * 200f);
            _spin = Mathf.Repeat(_spin + dt * (0.4f + 1.4f * features.Energy), 48f);

            if (features.Beat) Kick(palette, 0.55f + 0.45f * features.BeatStrength);
            if (features.MidBeat) MidHit();
            if (features.TrebleBeat) TrebleHit(palette);
            if (features.Silent) IdlePulse(dt);
            OrbitalRamp.Spring(ref _spring[0], ref _springVelocity[0], 13f, 0.75f, dt);
            OrbitalRamp.Spring(ref _spring[1], ref _springVelocity[1], 16f, 0.75f, dt);
            OrbitalRamp.Spring(ref _spring[2], ref _springVelocity[2], 20f, 0.7f, dt);

            if (!features.Silent) Dust(palette, features.Treble, dt);

            FindEye();
            Wall(features, palette, dt);
            ShockRings(palette, dt);
            Tie(palette, dt);
            Braid(features, palette);
            Belt(features, palette);
            Crown(features, palette);
            Runners(palette, dt);

            _strands.Upload();
            _light.SetVertices(_positions);
            _light.SetColors(_colors);
            _light.SetUVs(1, _sizes);
            _light.bounds = _bounds;
            _lightMaterial.SetFloat(SpinId, _spin);
            _sparks.Flush(_clock);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_light);
            CreatureDraw.DestroyOwned(_lightMaterial);
            _strands?.Destroy();
            _sparks?.Destroy();
            _strands = null;
            _sparks = null;
            _light = null;
            _lightMaterial = null;
        }

        void Kick(Palette palette, float strength)
        {
            _springVelocity[0] += 33f * strength;
            _ringAge[_nextRing] = 0f;
            _ringStrength[_nextRing] = strength;
            _nextRing = (_nextRing + 1) % Rings;
            LaunchPulse(strength);

            // Heavy sparks thrown off the crest of the wall.
            Color color = OrbitalRamp.Sample(palette, 0.08f);
            Vector4 hot = OrbitalRamp.Linear(Color.Lerp(color, Color.white, 0.55f));
            Vector4 cool = OrbitalRamp.Linear(color);
            int count = Mathf.RoundToInt(36f + 36f * strength);
            for (int i = 0; i < count; i++)
            {
                float angle = Next() * Mathf.PI * 2f;
                var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float height = WallHeight(Level(0, Mirror(angle)));
                Vector3 origin = outward * BassR + Vector3.up * (BassY + height);
                Vector3 velocity = outward * (0.15f + 0.35f * Next()) + Vector3.up * ((0.55f + 0.65f * Next()) * strength);
                _sparks.Spawn(origin, velocity, hot, cool, 0.008f, 0.07f, _clock, 0.7f + 0.35f * Next(), 0.7f, 2.1f);
            }
        }

        void LaunchPulse(float strength)
        {
            _pulseAge[_nextPulse] = 0f;
            _pulseStrength[_nextPulse] = strength;
            _nextPulse = (_nextPulse + 1) % Pulses;
        }

        // In silence a slow pulse still climbs the threads now and then, so the stack never stands dead.
        void IdlePulse(float dt)
        {
            _idleWait -= dt;
            if (_idleWait > 0f) return;
            _idleWait = 3.2f;
            LaunchPulse(0.55f);
        }

        void MidHit()
        {
            _springVelocity[1] += 36f;
            _beadAngle[_nextBead] = Next() * Mathf.PI * 2f;
            _beadSpeed[_nextBead] = (_nextBead % 2 == 0 ? 1f : -1f) * (4.2f + 1.6f * Next());
            _beadAge[_nextBead] = 0f;
            _nextBead = (_nextBead + 1) % Beads;
        }

        void TrebleHit(Palette palette)
        {
            _springVelocity[2] += 40f;
            _trebleCount = (_trebleCount + 1) % 1024;
            Color color = OrbitalRamp.Sample(palette, 0.94f);
            Vector4 hot = OrbitalRamp.Linear(Color.Lerp(color, Color.white, 0.6f));
            Vector4 cool = OrbitalRamp.Linear(color);
            for (int i = _trebleCount % 3; i < Needles; i += 3)
            {
                float angle = i / (float)Needles * Mathf.PI * 2f + _crownYaw * Mathf.Deg2Rad;
                var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 origin = outward * TrebleR + Vector3.up * (TrebleY + 0.08f);
                Vector3 velocity = outward * (0.06f + 0.14f * Next()) + Vector3.up * (0.45f + 0.45f * Next());
                _sparks.Spawn(origin, velocity, hot, cool, 0.005f, 0.09f, _clock, 0.6f + 0.4f * Next(), 1.5f, 0f);
            }
        }

        void Dust(Palette palette, float treble, float dt)
        {
            _dustOwed += dt * (6f + 70f * treble);
            int count = (int)_dustOwed;
            _dustOwed -= count;
            if (count == 0) return;
            Color color = OrbitalRamp.Sample(palette, 0.85f);
            Vector4 hot = OrbitalRamp.Linear(Color.Lerp(color, Color.white, 0.35f));
            Vector4 cool = OrbitalRamp.Linear(color);
            for (int i = 0; i < count; i++)
            {
                float angle = Next() * Mathf.PI * 2f;
                float radius = TrebleR * (0.3f + 0.9f * Next());
                var origin = new Vector3(Mathf.Cos(angle) * radius, TrebleY + 0.05f * Next(), Mathf.Sin(angle) * radius);
                _sparks.Spawn(origin, Vector3.up * (0.1f + 0.2f * Next()), hot, cool, 0.0052f, 0.12f, _clock,
                    0.9f + 0.7f * Next(), 0.3f, 0f);
            }
        }

        /// <summary>Notes which way the camera lies, so the far side of each tier can be dimmer than the near side.</summary>
        void FindEye()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = Root.InverseTransformPoint(cam.transform.position);
            var flat = new Vector2(eye.x, eye.z);
            // Straight above or below there is no near side: keep the last one.
            if (flat.sqrMagnitude > 0.09f) _toEye = flat.normalized;
        }

        /// <summary>1 for a direction on the camera's side of the stage, 0 for the far side.</summary>
        float Face(Vector2 direction) => 0.5f + 0.5f * (direction.x * _toEye.x + direction.y * _toEye.y);

        /// <summary>The same for a point that is not on the unit circle: only its direction counts.</summary>
        float FaceOf(Vector3 point)
        {
            float length = Mathf.Sqrt(point.x * point.x + point.z * point.z);
            if (length < 1e-4f) return 0.5f;
            return 0.5f + 0.5f * ((point.x * _toEye.x + point.z * _toEye.y) / length);
        }

        /// <summary>0 at the front of a tier, 1 at the back, the same on both sides.</summary>
        static float Mirror(float angle)
        {
            // The viewer is on -z, so the front of a tier is at -90 degrees.
            float from = Mathf.Repeat((angle + Mathf.PI * 0.5f) / (Mathf.PI * 2f), 1f);
            return from <= 0.5f ? from * 2f : (1f - from) * 2f;
        }

        /// <summary>The level of one tier's sixteen bands at a mirrored position, rounded between bands.</summary>
        float Level(int tier, float mirrored)
        {
            float x = Mathf.Clamp01(mirrored) * 15f;
            int i = Mathf.Min((int)x, 14);
            float t = x - i;
            t = t * t * (3f - 2f * t);
            return Mathf.Lerp(_band[tier * 16 + i], _band[tier * 16 + i + 1], t);
        }

        static float WallHeight(float level) => WallRest + WallSpan * level * Mathf.Sqrt(Mathf.Sqrt(level));

        void Wall(AudioFeatures features, Palette palette, float dt)
        {
            float hit = features.BassHit;
            float radius = BassR * (1f + 0.12f * _spring[0]);
            float swell = 1f + 0.1f * _spring[0];
            float lift = 0.1f * hit;
            Color deep = Tint(palette, 0.0f);
            Color warm = Tint(palette, 0.2f);
            Color white = Color.white;
            float idleCos = Mathf.Cos(_clock * 1.1f);
            float idleSin = Mathf.Sin(_clock * 1.1f);
            float rimWidth = 0.0075f + 0.005f * hit;
            float intensity = Mathf.Clamp01(0.62f + 0.38f * features.Bass + 0.35f * hit);
            for (int c = 0; c < WallColumns; c++)
            {
                float mirrored = _wallMirror[c];
                float level = Level(0, mirrored);
                Vector2 wave = _wallWave[c];
                float idle = 0.022f * (0.5f + 0.5f * (wave.y * idleCos + wave.x * idleSin));
                float height = (WallHeight(level) + idle + lift) * swell;
                Vector2 at = _wallAngle[c];
                float face = Face(at);
                float flare = radius + 0.03f * level;
                var foot = new Vector3(at.x * radius, BassY, at.y * radius);
                var crest = new Vector3(at.x * flare, BassY + height, at.y * flare);

                // The wall is warm at the foot and burns toward white at the crest; the shader supplies the rise.
                Color body = Color.Lerp(deep, warm, mirrored);
                Color top = Color.Lerp(body, white, Mathf.Clamp01(0.25f + 0.4f * level + 0.35f * hit));
                float depth = intensity * (0.6f + 0.4f * face);
                body.a = depth;
                top.a = depth;
                _positions[c * 2] = foot;
                _positions[c * 2 + 1] = crest;
                _colors[c * 2] = body;
                _colors[c * 2 + 1] = top;

                Color rim = Color.Lerp(top, white, 0.3f);
                rim.a = (0.8f + 0.2f * level) * (0.6f + 0.4f * face);
                _strands.SetVertexColor(RimStrand, c, crest, rim, (rimWidth + 0.007f * level) * (0.78f + 0.32f * face));
            }

            Color floor = deep;
            floor.a = 0.5f + 0.4f * features.Bass;
            float floorAlpha = floor.a;
            for (int p = 0; p < RingPoints; p++)
            {
                var position = new Vector3(_ringAngle[p].x * radius, BassY, _ringAngle[p].y * radius);
                floor.a = floorAlpha * (0.55f + 0.45f * Face(_ringAngle[p]));
                _strands.SetVertexColor(BaseStrand, p, position, floor, 0.0065f + 0.004f * hit);
            }

            // A bead rides over each band and falls back slowly: the spectrum, one band at a time.
            for (int i = 0; i < 16; i++) _cap[i] = Mathf.Max(_band[i], _cap[i] - dt * 0.55f);
            for (int k = 0; k < Caps; k++)
            {
                float peak = _cap[_capBand[k]];
                Vector2 dir = _capDir[k];
                float reach = radius + 0.03f * peak;
                Vector3 position = new Vector3(dir.x * reach, BassY + (WallHeight(peak) + lift) * swell + 0.04f, dir.y * reach);
                Color color = Color.Lerp(Tint(palette, 0.08f + 0.2f * _capBand[k] / 15f), white, 0.7f);
                float face = Face(dir);
                color.a = Mathf.Clamp01((0.35f + 0.8f * peak) * (0.55f + 0.45f * face));
                Dot(CapDot + k, position, color, (0.055f + 0.07f * peak + 0.05f * hit) * (0.8f + 0.3f * face));
            }

            // The light the wall throws on the floor.
            Color glow = Tint(palette, 0.06f);
            glow.a = Mathf.Clamp01(0.1f + 0.4f * features.Bass + 0.55f * hit);
            var size = new Vector2(radius / FloorExtent, 0f);
            for (int k = 0; k < FloorVertices; k++)
            {
                _colors[FloorStart + k] = glow;
                _sizes[FloorStart + k] = size;
            }
        }

        void ShockRings(Palette palette, float dt)
        {
            Color tint = Color.Lerp(Tint(palette, 0.14f), Color.white, 0.25f);
            for (int r = 0; r < Rings; r++)
            {
                _ringAge[r] = Mathf.Min(RingTime, _ringAge[r] + dt);
                float t = _ringAge[r] / RingTime;
                float strength = _ringStrength[r] * (1f - t) * Mathf.Sqrt(Mathf.Max(0f, 1f - t));
                bool shown = strength > 0f;
                if (!shown && !_ringShown[r]) continue;
                _ringShown[r] = shown;

                float radius = BassR + 0.4f * (1f - (1f - t) * (1f - t));
                Color color = tint;
                color.a = Mathf.Clamp01(strength * 1.15f);
                float width = shown ? 0.008f + 0.012f * t : 0f;
                for (int p = 0; p < RingPoints; p++)
                {
                    _strands.SetVertexColor(RingStrand + r, p,
                        new Vector3(_ringAngle[p].x * radius, BassY - 0.012f, _ringAngle[p].y * radius), color, width);
                }
            }
        }

        /// <summary>The four threads from the floor to the crown, and the comet of light that climbs them on each kick.</summary>
        void Tie(Palette palette, float dt)
        {
            float maxAge = PulseTime * 1.7f; // the tail has faded out by then
            _relayBraid = 0f;
            _relayCrown = 0f;
            for (int k = 0; k < Pulses; k++)
            {
                _pulseAge[k] = Mathf.Min(maxAge, _pulseAge[k] + dt);
                if (_pulseAge[k] >= maxAge) _pulseStrength[k] = 0f;
                float head = _pulseAge[k] / PulseTime;
                float s = _pulseStrength[k];
                // The glow the pulse hands to the braid and to the crown as its head passes them.
                float a = (head - Middle) / 0.13f;
                float b = (head - 1f) / 0.13f;
                if (a > -3f && a < 3f) _relayBraid += s * Mathf.Exp(-a * a);
                if (b > -3f && b < 3f) _relayCrown += s * Mathf.Exp(-b * b);
            }

            _relayBraid = Mathf.Min(_relayBraid, 1.2f);
            _relayCrown = Mathf.Min(_relayCrown, 1.2f);

            // Colour and glow depend only on the height, so all four threads share them. A pulse is a comet: a sharp
            // front and a long tail.
            for (int p = 0; p < ThreadPoints; p++)
            {
                float up = p / (float)(ThreadPoints - 1);
                float glow = 0f;
                for (int k = 0; k < Pulses; k++)
                {
                    float d = up - _pulseAge[k] / PulseTime;
                    float e = d / (d < 0f ? 0.3f : 0.06f);
                    if (e > -3f && e < 3f) glow += _pulseStrength[k] * Mathf.Exp(-e * e);
                }

                glow = Mathf.Min(glow, 1.5f);
                _glow[p] = glow;
                Color color = Color.Lerp(Tint(palette, 0.1f + 0.8f * up), Color.white, Mathf.Clamp01(0.2f + glow * 0.4f));
                color.a = Mathf.Clamp01(0.3f + 0.7f * glow);
                _climb[p] = color;
            }

            float yaw = _threadYaw * Mathf.Deg2Rad;
            for (int thread = 0; thread < Threads; thread++)
            {
                for (int p = 0; p < ThreadPoints; p++)
                {
                    Vector3 at = ThreadPoint(thread, p / (float)(ThreadPoints - 1), yaw);
                    float face = FaceOf(at);
                    Color color = _climb[p];
                    color.a *= 0.5f + 0.5f * face;
                    _strands.SetVertexColor(ThreadStrand + thread, p, at, color, (0.0055f + 0.011f * _glow[p]) * (0.8f + 0.3f * face));
                }
            }

            for (int k = 0; k < Pulses; k++)
            {
                float up = _pulseAge[k] / PulseTime;
                bool live = up < 1.05f && _pulseStrength[k] > 0f;
                Color color = Color.clear;
                float size = 0f;
                if (live)
                {
                    color = Color.Lerp(Tint(palette, 0.1f + 0.8f * Mathf.Min(up, 1f)), Color.white, 0.4f);
                    color.a = Mathf.Clamp01(_pulseStrength[k] * (1f - Mathf.Max(0f, up - 0.9f) / 0.15f));
                    size = 0.11f * _pulseStrength[k];
                }

                for (int thread = 0; thread < Threads; thread++)
                {
                    if (!live)
                    {
                        Dot(PulseDot + k * Threads + thread, Vector3.zero, color, 0f);
                        continue;
                    }

                    Vector3 at = ThreadPoint(thread, Mathf.Min(up, 1f), yaw);
                    Color seen = color;
                    seen.a *= 0.6f + 0.4f * FaceOf(at);
                    Dot(PulseDot + k * Threads + thread, at, seen, size);
                }
            }
        }

        static Vector3 ThreadPoint(int thread, float up, float yaw)
        {
            float radius = up < Middle
                ? Mathf.Lerp(BassR * 0.985f, MidR, up / Middle)
                : Mathf.Lerp(MidR, TrebleR, (up - Middle) / (1f - Middle));
            float angle = thread * Mathf.PI * 0.5f + yaw + up * 2.1f;
            return new Vector3(Mathf.Cos(angle) * radius, Mathf.Lerp(BassY, TrebleY, up), Mathf.Sin(angle) * radius);
        }

        void Braid(AudioFeatures features, Palette palette)
        {
            float yawRadians = _braidYaw * Mathf.Deg2Rad;
            Vector2 yaw = Turn(_braidYaw);
            var twist = new Vector2(Mathf.Cos(_twist), Mathf.Sin(_twist));
            float flash = Mathf.Clamp01(features.MidHit + 0.8f * _relayBraid);
            float radius = MidR * (1f + 0.16f * _spring[1] + 0.05f * _relayBraid);
            float breatheCos = Mathf.Cos(_clock * 1.3f);
            float breatheSin = Mathf.Sin(_clock * 1.3f);
            Color white = Color.white;
            _braidTint[0] = Color.Lerp(Tint(palette, 0.3f), white, 0.2f);
            _braidTint[1] = Color.Lerp(Tint(palette, 0.5f), white, 0.2f);
            _braidTint[2] = Color.Lerp(Tint(palette, 0.72f), white, 0.2f);
            for (int p = 0; p < BraidPoints; p++)
            {
                // The braid turns, but its spectrum stays put: the same bands face the viewer whatever the yaw.
                float mirrored = Mirror(_braidRadians[p] + yawRadians);
                float level = Level(1, mirrored);
                level = Mathf.Sqrt(level) * (0.35f + 0.65f * Mathf.Sqrt(level));
                // sin(angle * 3 - time), from the tables: three slow swells round the braid when it is quiet.
                Vector2 around = _braidAngle[p];
                float s3 = around.y * (3f - 4f * around.y * around.y);
                float c3 = around.x * (4f * around.x * around.x - 3f);
                float amplitude = 0.05f + 0.19f * level + 0.012f * (s3 * breatheCos - c3 * breatheSin) + 0.05f * flash;
                Vector2 at = Rotate(around, yaw);
                // The near side of the braid is brighter and heavier than the far side, so it reads as a rope.
                float face = Face(at);
                // Seen edge-on (the sides) the strands pile up into one bright post, so they ease off there.
                float edge = Mathf.SmoothStep(0.22f, 1f, Mathf.Abs(at.x * _toEye.x + at.y * _toEye.y) * 2f);
                float width = (0.0075f + 0.009f * level + 0.005f * flash) * (0.78f + 0.32f * face) * (0.7f + 0.3f * edge);
                float alpha = Mathf.Clamp01(0.62f + 0.38f * level + 0.25f * flash) * (0.5f + 0.5f * face) * edge;
                float lighten = (0.15f * level * level + 0.3f * flash) * edge;
                for (int s = 0; s < 3; s++)
                {
                    // Each strand only rises and falls (sin of its angle plus its phase), so seen end-on it folds
                    // into a zigzag instead of a knot of loops.
                    Vector2 phase = _braidPhase[s * BraidPoints + p];
                    float rise = phase.y * twist.x + phase.x * twist.y;
                    var position = new Vector3(at.x * radius, MidY + amplitude * rise, at.y * radius);
                    Color color = Color.Lerp(_braidTint[s], white, lighten);
                    color.a = alpha;
                    _strands.SetVertexColor(BraidStrand + s, p, position, color, width);
                }
            }
        }

        /// <summary>A mist round the braid, as tall as the braid is high at each angle: the mids' body.</summary>
        void Belt(AudioFeatures features, Palette palette)
        {
            float flash = Mathf.Clamp01(features.MidHit + 0.8f * _relayBraid);
            float radius = MidR * (1f + 0.16f * _spring[1] + 0.05f * _relayBraid);
            Color tint = Color.Lerp(Tint(palette, 0.5f), Color.white, 0.1f + 0.3f * flash);
            for (int c = 0; c < BeltColumns; c++)
            {
                float level = Level(1, _beltMirror[c]);
                level = Mathf.Sqrt(level) * (0.35f + 0.65f * Mathf.Sqrt(level));
                float half = 0.1f + 0.19f * level + 0.05f * flash;
                Vector2 at = _beltAngle[c];
                Color color = tint;
                color.a = Mathf.Clamp01(0.06f + 0.2f * level + 0.28f * flash) * (0.5f + 0.5f * Face(at));
                int v = BeltStart + c * 2;
                _positions[v] = new Vector3(at.x * radius, MidY - half, at.y * radius);
                _positions[v + 1] = new Vector3(at.x * radius, MidY + half, at.y * radius);
                _colors[v] = color;
                _colors[v + 1] = color;
            }
        }

        void Crown(AudioFeatures features, Palette palette)
        {
            float yawRadians = _crownYaw * Mathf.Deg2Rad;
            Vector2 yaw = Turn(_crownYaw);
            float radius = TrebleR * (1f + 0.17f * _spring[2] + 0.05f * _relayCrown);
            Color tint = Tint(palette, 0.9f);
            Color white = Color.white;
            Color ring = Color.Lerp(tint, white, 0.15f + 0.3f * _relayCrown);
            ring.a = Mathf.Clamp01(0.7f + 0.3f * features.Treble + 0.3f * _relayCrown);
            float ringWidth = 0.0085f + 0.004f * _relayCrown;
            float ringAlpha = ring.a;
            for (int p = 0; p < RingPoints; p++)
            {
                float face = Face(_ringAngle[p]);
                ring.a = ringAlpha * (0.55f + 0.45f * face);
                _strands.SetVertexColor(CrownStrand, p,
                    new Vector3(_ringAngle[p].x * radius, TrebleY, _ringAngle[p].y * radius), ring, ringWidth * (0.8f + 0.3f * face));
            }

            float hit = Mathf.Clamp01(features.TrebleHit + 0.8f * _relayCrown);
            for (int i = 0; i < Needles; i++)
            {
                // Highs carry far less energy than lows, so the needles lift quiet levels more than loud ones.
                float level = Level(2, Mirror(_needleRadians[i] + yawRadians));
                level = Mathf.Sqrt(level) * (0.45f + 0.55f * Mathf.Sqrt(level));
                float idle = 0.02f * (0.5f + 0.5f * Mathf.Sin(i / (float)Needles * Mathf.PI * 10f + _clock * 1.7f));
                bool chosen = (i + _trebleCount * 5) % 4 == 0;
                float flash = hit * (chosen ? 1f : 0.45f);
                float length = 0.06f + idle + 0.3f * level + 0.07f * flash;
                Vector2 at = Rotate(_needleAngle[i], yaw);
                float face = Face(at);
                float seen = 0.55f + 0.45f * face;
                var root = new Vector3(at.x * radius, TrebleY, at.y * radius);
                var direction = new Vector3(at.x * 0.387f, 0.922f, at.y * 0.387f);

                Color low = tint;
                low.a = 0.6f * seen;
                Color high = Color.Lerp(tint, white, 0.25f + 0.45f * flash);
                high.a = Mathf.Clamp01(0.7f + 0.3f * level + flash) * seen;
                Vector3 tip = root + direction * length;
                _strands.SetVertexColor(NeedleStrand + i, 0, root, low, 0.0075f);
                _strands.SetVertexColor(NeedleStrand + i, 1, root + direction * (length * 0.55f), high, 0.006f);
                _strands.SetVertexColor(NeedleStrand + i, 2, tip, high, 0.003f);
                Dot(i, tip, high, (0.05f + 0.06f * level + 0.07f * flash) * (0.8f + 0.3f * face));
            }
        }

        /// <summary>Beads that run round the braid after each mid hit.</summary>
        void Runners(Palette palette, float dt)
        {
            float yaw = _braidYaw * Mathf.Deg2Rad;
            float radius = MidR * (1f + 0.16f * _spring[1]);
            Color tint = Color.Lerp(Tint(palette, 0.55f), Color.white, 0.4f);
            for (int b = 0; b < Beads; b++)
            {
                _beadAge[b] = Mathf.Min(10f, _beadAge[b] + dt);
                _beadSpeed[b] *= Mathf.Exp(-dt * 1.1f);
                _beadAngle[b] = Mathf.Repeat(_beadAngle[b] + _beadSpeed[b] * dt, Mathf.PI * 2f);
                float life = 1f - _beadAge[b] / 1.3f;
                for (int k = 0; k < BeadDots; k++)
                {
                    int slot = BeadDot + b * BeadDots + k;
                    if (life <= 0f)
                    {
                        Dot(slot, Vector3.zero, Color.clear, 0f);
                        continue;
                    }

                    float angle = _beadAngle[b] - _beadSpeed[b] * k * 0.022f + yaw;
                    var around = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Color color = tint;
                    color.a = Mathf.Clamp01(life * (1f - 0.24f * k)) * (0.6f + 0.4f * Face(around));
                    Dot(slot, new Vector3(around.x * radius, MidY, around.y * radius), color, 0.11f * (1f - 0.18f * k));
                }
            }
        }

        /// <summary>Places a soft dot. The colour is a vertex colour (see <see cref="Tint"/>).</summary>
        void Dot(int slot, Vector3 centre, Color vertex, float size)
        {
            int v = DotStart + slot * 4;
            var sized = new Vector2(size, 0f);
            for (int k = 0; k < 4; k++)
            {
                _positions[v + k] = centre;
                _colors[v + k] = vertex;
                _sizes[v + k] = sized;
            }
        }

        float Next() => (float)_random.NextDouble();

        /// <summary>A palette colour converted for vertex colours; mixing these needs no further conversion.</summary>
        static Color Tint(Palette palette, float t) => CreatureDraw.ToVertex(OrbitalRamp.Sample(palette, t));

        static Vector2 Turn(float degrees) =>
            new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        /// <summary>The unit vector at the sum of two angles given as unit vectors.</summary>
        static Vector2 Rotate(Vector2 a, Vector2 b) => new Vector2(a.x * b.x - a.y * b.y, a.y * b.x + a.x * b.y);

        static Vector2 Unit(float radians) => new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));

        void BuildTables()
        {
            for (int c = 0; c < WallColumns; c++)
            {
                float around = c / (float)(WallColumns - 1);
                _wallAngle[c] = Unit(around * Mathf.PI * 2f);
                _wallWave[c] = Unit(around * Mathf.PI * 8f);
                _wallMirror[c] = Mirror(around * Mathf.PI * 2f);
            }

            for (int c = 0; c < BeltColumns; c++)
            {
                float around = c / (float)(BeltColumns - 1) * Mathf.PI * 2f;
                _beltAngle[c] = Unit(around);
                _beltMirror[c] = Mirror(around);
            }

            for (int p = 0; p < RingPoints; p++)
            {
                _ringRadians[p] = p / (float)(RingPoints - 1) * Mathf.PI * 2f;
                _ringAngle[p] = Unit(_ringRadians[p]);
            }

            for (int p = 0; p < BraidPoints; p++)
            {
                float around = p / (float)(BraidPoints - 1);
                _braidRadians[p] = around * Mathf.PI * 2f;
                _braidAngle[p] = Unit(_braidRadians[p]);
                for (int s = 0; s < 3; s++)
                {
                    _braidPhase[s * BraidPoints + p] = Unit(around * Mathf.PI * 12f + s * Mathf.PI * 2f / 3f);
                }
            }

            for (int i = 0; i < Needles; i++)
            {
                _needleRadians[i] = i / (float)Needles * Mathf.PI * 2f;
                _needleAngle[i] = Unit(_needleRadians[i]);
            }

            // The caps: band i sits at i/15 of the way from the front of the wall to the back, on both sides.
            int cap = 0;
            for (int i = 0; i < 16; i++)
            {
                float spread = i / 15f * Mathf.PI;
                _capDir[cap] = Unit(-Mathf.PI * 0.5f + spread);
                _capBand[cap++] = i;
                if (i == 0 || i == 15) continue;
                _capDir[cap] = Unit(-Mathf.PI * 0.5f - spread);
                _capBand[cap++] = i;
            }
        }

        void BuildLight(Bounds bounds)
        {
            int vertexCount = DotStart + Dots * 4;
            _positions = new Vector3[vertexCount];
            _colors = new Color[vertexCount];
            _sizes = new Vector2[vertexCount];
            var a = new Vector4[vertexCount];
            var triangles = new int[(WallColumns - 1) * 6 + (BeltColumns - 1) * 6 + 6 + Dots * 6];
            int t = 0;
            for (int c = 0; c < WallColumns; c++)
            {
                float around = c / (float)(WallColumns - 1);
                a[c * 2] = new Vector4(around, 0f, 0f, 0f);
                a[c * 2 + 1] = new Vector4(around, 1f, 0f, 0f);
                if (c < WallColumns - 1) t = Quad(triangles, t, c * 2);
            }

            // The mist round the braid: the same strip of columns, in the shader's fourth kind.
            for (int c = 0; c < BeltColumns; c++)
            {
                float around = c / (float)(BeltColumns - 1);
                a[BeltStart + c * 2] = new Vector4(around, 0f, 3f, 0f);
                a[BeltStart + c * 2 + 1] = new Vector4(around, 1f, 3f, 0f);
                if (c < BeltColumns - 1) t = Quad(triangles, t, BeltStart + c * 2);
            }

            // The glow on the floor: one quad lying just under the wall, shaped by the shader.
            int floorStart = FloorStart;
            for (int k = 0; k < FloorVertices; k++)
            {
                float x = (k & 1) == 0 ? -1f : 1f;
                float z = k < 2 ? -1f : 1f;
                a[floorStart + k] = new Vector4(x, z, 2f, 0f);
                _positions[floorStart + k] = new Vector3(x * FloorExtent, BassY - 0.01f, z * FloorExtent);
                _colors[floorStart + k] = Color.clear;
            }

            t = Quad(triangles, t, floorStart);

            for (int d = 0; d < Dots; d++)
            {
                int v = DotStart + d * 4;
                for (int k = 0; k < 4; k++) a[v + k] = new Vector4((k & 1) == 0 ? -1f : 1f, k < 2 ? -1f : 1f, 1f, 0f);
                t = Quad(triangles, t, v);
            }

            _light = new Mesh { name = "Stem Light" };
            _light.MarkDynamic();
            _light.vertices = _positions;
            _light.colors = _colors;
            _light.SetUVs(0, a);
            _light.SetUVs(1, _sizes);
            _light.triangles = triangles;
            _light.bounds = bounds;
            _lightMaterial = OrbitalRamp.Create("XrMusicViz/StemBandLayers", Context.BarMaterial);
            OrbitalRamp.Renderer("Stem Light", Root, _light, _lightMaterial);
        }

        // Two triangles for vertices v, v+1, v+2, v+3 laid out as a 2 x 2 grid.
        static int Quad(int[] triangles, int t, int v)
        {
            triangles[t] = v;
            triangles[t + 1] = v + 2;
            triangles[t + 2] = v + 1;
            triangles[t + 3] = v + 1;
            triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
            return t + 6;
        }
    }
}
