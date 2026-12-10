using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Fireworks in time with the music, in a volume about 3.2 m wide, 2.2 m tall and 0.8 m deep. A bass hit opens
    /// the climbing shell into 150 to 240 sparks (peony, chrysanthemum, willow or ringed shell) inside a soft
    /// coloured bloom, a mid hit pops a ring or a small shell, a treble hit crackles, and a row of twelve fountains
    /// follows the spectrum, each one normalised to its own band so the whole palette shows. Shells go where the
    /// sky is emptiest, so the show spreads over the full width and the upper third. The whole show is one static
    /// mesh and one draw call: the CPU writes a few vectors when something fires, and XrFireworks flies every spark
    /// along the closed-form path of a body under drag and gravity.
    /// </summary>
    public sealed class BeatFireworksVisual : VisualBase
    {
        // Array sizes. XrFireworks.shader declares the same ones.
        const int BigSlots = 8;
        const int RingSlots = 4;
        const int CrackleSlots = 4;
        const int Slots = BigSlots + RingSlots + CrackleSlots;
        const int Rockets = 4;
        const int Fountains = 12;
        const int JetSamples = 12; // each fountain's recent levels, packed four to a vector
        const float JetStep = 0.07f;

        // Elements in the mesh, and the number of segments along each streak.
        const int BigSparks = 240;
        const int BigSegments = 5;
        const int RingSparks = 128;
        const int RingSegments = 3;
        const int CrackleSparks = 72;
        const int RocketSegments = 9;
        const int RocketEmbers = 36;
        const int FountainSparks = 64;
        const int FountainSegments = 2;
        const int Glints = 220;

        // Element kinds, as the shader reads them.
        const int KindSpark = 0;
        const int KindCrackle = 1;
        const int KindFlash = 2;
        const int KindRocket = 3;
        const int KindEmber = 4;
        const int KindFountain = 5;
        const int KindGlint = 6;
        const int KindNozzle = 7;

        // Burst shapes, as the shader reads them. The first four are the large bass shells.
        const int Peony = 0;
        const int Chrysanthemum = 1;
        const int Willow = 2;
        const int Ringed = 3;
        const int Ring = 4;
        const int TwinRing = 5;
        const int Crackle = 6;

        const float Floor = -1f;
        const float NotBurst = 1000f;

        // Where shells may open: the full width of the fountain row, and up into the top of the frame.
        const float SkyHalfWidth = 1.15f;
        const float SkyLow = 0.0f;
        const float SkyHigh = 0.74f;

        // Rate limits, so that busy music cannot make the sky strobe.
        const float ShellGap = 0.36f;
        const float RingGap = 0.38f;
        const float CrackleGap = 0.34f;

        static readonly int OriginId = Shader.PropertyToID("_FwOrigin");
        static readonly int MotionId = Shader.PropertyToID("_FwMotion");
        static readonly int ShapeId = Shader.PropertyToID("_FwShape");
        static readonly int SpinId = Shader.PropertyToID("_FwSpin");
        static readonly int ColorAId = Shader.PropertyToID("_FwColorA");
        static readonly int ColorBId = Shader.PropertyToID("_FwColorB");
        static readonly int RocketFromId = Shader.PropertyToID("_FwRocketFrom");
        static readonly int RocketToId = Shader.PropertyToID("_FwRocketTo");
        static readonly int RocketColorId = Shader.PropertyToID("_FwRocketColor");
        static readonly int RocketPathId = Shader.PropertyToID("_FwRocketPath");
        static readonly int FountainId = Shader.PropertyToID("_FwFountain");
        static readonly int JetPastId = Shader.PropertyToID("_FwJetPast");
        static readonly int DownId = Shader.PropertyToID("_FwDown");
        static readonly int AudioId = Shader.PropertyToID("_FwAudio");
        static readonly int AudioTwoId = Shader.PropertyToID("_FwAudio2");
        static readonly int GlintAId = Shader.PropertyToID("_FwGlintA");
        static readonly int GlintBId = Shader.PropertyToID("_FwGlintB");

        // Per burst: centre and age, (speed, drag, gravity, life), (shape, share of sparks, streak, brightness),
        // orientation, first colour and spark half width, second colour.
        readonly Vector4[] _origin = new Vector4[Slots];
        readonly Vector4[] _motion = new Vector4[Slots];
        readonly Vector4[] _shape = new Vector4[Slots];
        readonly Vector4[] _spin = new Vector4[Slots];
        readonly Vector4[] _colorA = new Vector4[Slots];
        readonly Vector4[] _colorB = new Vector4[Slots];

        // Per rocket: launch point and age, apex and rise time, colour and burst age, (bend, brightness, streak).
        readonly Vector4[] _rocketFrom = new Vector4[Rockets];
        readonly Vector4[] _rocketTo = new Vector4[Rockets];
        readonly Vector4[] _rocketColor = new Vector4[Rockets];
        readonly Vector4[] _rocketPath = new Vector4[Rockets];
        readonly float[] _rocketHue = new float[Rockets];

        // Fountain colour and level now, and the levels it had: a spark keeps the speed it left the nozzle with.
        readonly Vector4[] _fountain = new Vector4[Fountains];
        readonly float[] _jetLevels = new float[Fountains * JetSamples];
        readonly float[] _jetPeak = new float[Fountains];
        readonly Vector4[] _jetPast = new Vector4[Fountains * JetSamples / 4];
        readonly float[] _flashes = new float[3];

        Mesh _mesh;
        Material _material;
        Vector3 _down;
        Vector3 _lastShellAt;
        float _clock;
        float _lastShell;
        float _lastRing;
        float _lastCrackle;
        float _lastLaunch;
        float _idleExtra;
        float _hue;
        float _treble;
        float _bass;
        float _energy;
        float _jetPhase;
        int _lastShape;
        uint _seed;

        public override string Name => "Beat Fireworks";

        // The show is a wide, low box: 3.2 m across and 2.2 m tall. The flat camera fits that box, not the sphere.
        public override VisualFraming Framing => new VisualFraming(1.4f, 0.12f, 12f, StagePlacement.Floating, 1.6f, 1.12f, 0.4f);

        protected override void OnBuild()
        {
            Reset();

            Shader shader = Shader.Find("XrMusicViz/Fireworks");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/Fireworks is missing.");
                return;
            }

            _material = new Material(shader) { name = "Beat Fireworks" };
            _mesh = BuildMesh();

            var go = new GameObject("Fireworks");
            go.transform.SetParent(Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }

        void Reset()
        {
            _seed = 0x9E3779B9u;
            _down = Vector3.down;
            _lastShellAt = new Vector3(0.4f, 0.3f, 0f);
            _clock = 0f;
            // The first unprompted shell goes up about a second after the scene opens.
            _lastShell = -1.2f;
            _lastRing = _lastCrackle = _lastLaunch = -10f;
            _idleExtra = 0.4f;
            _hue = 0.05f;
            _treble = 0f;
            _bass = 0f;
            _energy = 0f;
            _jetPhase = 0f;
            _lastShape = Willow;

            for (int i = 0; i < Slots; i++)
            {
                _origin[i] = new Vector4(0f, 0f, 0f, -1f);
                _motion[i] = new Vector4(1f, 1f, 0f, 1f);
                _shape[i] = _colorA[i] = _colorB[i] = Vector4.zero;
                _spin[i] = new Vector4(0f, 0f, 0f, 1f);
            }

            for (int r = 0; r < Rockets; r++)
            {
                _rocketFrom[r] = new Vector4(0f, Floor, 0f, -1f);
                _rocketTo[r] = new Vector4(0f, 0f, 0f, 1f);
                _rocketColor[r] = new Vector4(0f, 0f, 0f, NotBurst);
                _rocketPath[r] = Vector4.zero;
                _rocketHue[r] = 0f;
            }

            for (int i = 0; i < Fountains; i++)
            {
                _fountain[i] = new Vector4(0f, 0f, 0f, 0.05f);
                _jetPeak[i] = 0.3f;
            }

            for (int i = 0; i < _jetLevels.Length; i++) _jetLevels[i] = 0.05f;
            for (int i = 0; i < _jetPast.Length; i++) _jetPast[i] = new Vector4(0.05f, 0.05f, 0.05f, 0.05f);
            for (int i = 0; i < _flashes.Length; i++) _flashes[i] = -10f;
        }

        public override void Tick(AudioFeatures f, Palette palette, float dt)
        {
            if (_material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _clock += dt;
            _energy = f.Silent ? 0f : Mathf.Clamp01(f.Energy);

            // Sparks fall toward the floor of the room however the stage is tipped or turned.
            Vector3 down = Root.InverseTransformDirection(Vector3.down);
            _down = down.sqrMagnitude > 1e-6f ? down.normalized : Vector3.down;

            Age(dt);

            // The one-frame onset flags only decide when things fire; brightness follows envelopes.
            if (f.Beat && _clock - _lastShell >= ShellGap && FlashFree(3)) Shell(f, palette, f.BeatStrength, false);
            if (f.MidBeat && _clock - _lastRing >= RingGap && FlashFree(2)) PopMid(palette, f.MidHit);
            if (f.TrebleBeat && _clock - _lastCrackle >= CrackleGap) PopCrackle(palette, f.TrebleHit);
            Unprompted(f, palette);
            KeepShellsClimbing(f, palette);
            Fountain(f, palette, dt);

            float treble = f.Silent ? 0f : Mathf.Clamp01(f.Treble);
            _treble += (treble - _treble) * (1f - Mathf.Exp(-dt / 0.12f));
            float bass = f.Silent ? 0f : Mathf.Clamp01(f.Bass);
            _bass += (bass - _bass) * (1f - Mathf.Exp(-dt / 0.1f));

            Upload(palette, f);
        }

        void Age(float dt)
        {
            for (int i = 0; i < Slots; i++)
            {
                float age = _origin[i].w;
                if (age < 0f) continue;
                age += dt;
                _origin[i].w = age > _motion[i].w * 1.15f ? -1f : age;
            }

            for (int r = 0; r < Rockets; r++)
            {
                if (_rocketFrom[r].w < 0f) continue;
                _rocketFrom[r].w += dt;
                float age = _rocketFrom[r].w;
                float burst = _rocketColor[r].w;
                // After a burst the slot is held just long enough for the streak and embers to die.
                bool spent = burst < NotBurst ? age - burst > 0.65f : age > _rocketTo[r].w + 0.75f;
                if (spent) _rocketFrom[r].w = -1f;
            }
        }

        /// <summary>A large burst: where the highest climbing shell is, or at once with its climb drawn behind it.</summary>
        void Shell(AudioFeatures f, Palette palette, float strength, bool soft)
        {
            int rocket = ReadyRocket(soft && f.Silent ? 0.7f : 0.5f);
            if (rocket < 0)
            {
                rocket = SpareRocket();
                Launch(rocket, NextApex(), 0.8f, soft ? 0.5f : 0.9f, palette);
                float rise = _rocketTo[rocket].w;
                _rocketFrom[rocket].w = rise;
                _rocketPath[rocket].z = rise * 0.8f;
            }

            float climbed = _rocketFrom[rocket].w;
            Vector3 at = RocketAt(rocket, climbed);
            _rocketColor[rocket].w = climbed;

            // The shell bursts in the colour it climbed with.
            Vector4 carried = _rocketColor[rocket];
            var first = new Color(carried.x, carried.y, carried.z, 1f);
            Color second = Vivid(palette, Mathf.Repeat(_rocketHue[rocket] + 0.42f, 1f), 0.1f);

            int shape = soft ? (Rand() < 0.65f ? Willow : Peony) : PickShape(f.Energy);
            _lastShape = shape;

            Vector4 motion; // speed, drag, gravity, life
            float streak;
            float width;
            Quaternion turn = RandomTurn();
            switch (shape)
            {
                case Chrysanthemum:
                    motion = new Vector4(2.7f, 2.9f, 0.85f, 2.6f);
                    streak = 0.55f;
                    width = 0.0125f;
                    break;
                case Willow:
                    motion = new Vector4(2.05f, 2.2f, 0.95f, 3.4f);
                    streak = 0.8f;
                    width = 0.0115f;
                    break;
                case Ringed:
                    motion = new Vector4(2.2f, 2.8f, 0.65f, 2.2f);
                    streak = 0.28f;
                    width = 0.0155f;
                    // Tipped so the outer ring reads as a ring from the front.
                    turn = Quaternion.Euler(Range(28f, 48f), 0f, Range(-40f, 40f));
                    break;
                default:
                    motion = new Vector4(2.55f, 2.8f, 0.75f, 2.3f);
                    streak = 0.3f;
                    width = 0.0150f;
                    break;
            }

            motion.x *= soft ? 0.85f : 0.84f + 0.22f * strength;
            // When the kicks come close together each shell burns out sooner, leaving sky for the next.
            motion.w *= Mathf.Lerp(0.72f, 1f, Mathf.InverseLerp(ShellGap, 1f, _clock - _lastShell));
            float sparks = soft ? 150f : Mathf.Lerp(150f, BigSparks, Mathf.InverseLerp(0.35f, 1f, strength));
            float brightness = soft ? 0.75f : 1f + 0.3f * strength;

            Open(FreeSlot(0, BigSlots), at, motion, shape, sparks / BigSparks, streak, brightness, turn, first, second, width);
            _lastShell = _clock;
            _lastShellAt = at;
            _idleExtra = Range(0f, 0.9f);
            NoteFlash();
        }

        /// <summary>A mid onset: a crisp ring or a small shell, in the emptiest part of the sky.</summary>
        void PopMid(Palette palette, float hit)
        {
            Vector3 at = NextApex();
            at.z = Range(-0.28f, 0.28f);
            float hue = Mathf.Repeat(_hue + 0.55f, 1f);
            Color first = Vivid(palette, hue, 0.12f);
            Color second = Vivid(palette, Mathf.Repeat(hue + 0.3f, 1f), 0.3f);

            if (Rand() < 0.5f)
            {
                // A small shell: a loose peony or a short chrysanthemum.
                int shell = Rand() < 0.55f ? Peony : Chrysanthemum;
                var small = new Vector4(shell == Peony ? 1.55f : 1.7f, 2.8f, 0.6f, 1.7f);
                Open(FreeSlot(0, BigSlots), at, small, shell, Mathf.Lerp(0.5f, 0.7f, hit), 0.2f,
                    0.85f + 0.2f * hit, RandomTurn(), first, second, 0.0115f);
            }
            else
            {
                Quaternion turn = Quaternion.Euler(Range(-50f, 50f), Range(-50f, 50f), Range(0f, 360f));
                int shape = Rand() < 0.3f ? TwinRing : Ring;
                var motion = new Vector4(2.2f * Range(0.88f, 1.12f), 3.7f, 0.35f, 1.55f);
                Open(FreeSlot(BigSlots, RingSlots), at, motion, shape, Mathf.Lerp(0.66f, 1f, hit), 0.075f,
                    1f + 0.25f * hit, turn, first, second, 0.0205f);
            }

            _lastRing = _clock;
            NoteFlash();
        }

        /// <summary>Glitter that crackles for most of a second: each glint pops once, at its own moment.</summary>
        void PopCrackle(Palette palette, float hit)
        {
            Vector3 at = _clock - _lastShell < 1.5f && Rand() < 0.5f
                ? _lastShellAt + new Vector3(Range(-0.5f, 0.5f), Range(-0.3f, 0.4f), Range(-0.15f, 0.15f))
                : new Vector3(Range(-1.4f, 1.4f), Range(-0.2f, 0.85f), Range(-0.3f, 0.3f));
            Color tint = Vivid(palette, Rand(), 0.35f);
            // For a crackle the first motion number is the radius of the cloud.
            var motion = new Vector4(0.42f * Range(0.8f, 1.25f), 1f, 0f, 1.4f);

            Open(FreeSlot(BigSlots + RingSlots, CrackleSlots), at, motion, Crackle, Mathf.Lerp(0.55f, 1f, hit), 0f,
                1f, RandomTurn(), tint, tint, 0f);
            _lastCrackle = _clock;
        }

        /// <summary>With no bass for a while (silence, a breakdown) a soft shell still goes up now and then.</summary>
        void Unprompted(AudioFeatures f, Palette palette)
        {
            float late = _clock - _lastShell - ((f.Silent ? 2.8f : 1.6f) + _idleExtra);
            if (late <= 0f || !FlashFree(3)) return;
            // Give a climbing shell the chance to get high first.
            if (ReadyRocket(f.Silent ? 0.7f : 0.5f) < 0 && late < 1.5f) return;
            Shell(f, palette, 0.4f, true);
        }

        /// <summary>Keeps a shell or two on the way up, so a bass hit has one to open.</summary>
        void KeepShellsClimbing(AudioFeatures f, Palette palette)
        {
            int climbing = 0;
            int empty = -1;
            for (int r = 0; r < Rockets; r++)
            {
                float age = _rocketFrom[r].w;
                if (age < 0f) empty = r;
                else if (_rocketColor[r].w >= NotBurst && age < _rocketTo[r].w) climbing++;
            }

            int wanted = f.Silent ? 1 : f.Energy < 0.45f ? 2 : 3;
            if (empty < 0 || climbing >= wanted || _clock - _lastLaunch < (f.Silent ? 1f : 0.24f)) return;
            Launch(empty, NextApex(), f.Silent ? Range(2.1f, 2.6f) : Range(0.72f, 0.95f), f.Silent ? 0.55f : 0.9f, palette);
        }

        void Launch(int r, Vector3 apex, float rise, float brightness, Palette palette)
        {
            _hue = Mathf.Repeat(_hue + 0.381966f, 1f);
            _rocketHue[r] = _hue;
            Color c = Vivid(palette, _hue, 0.06f);
            _rocketFrom[r] = new Vector4(apex.x * 0.8f + Range(-0.18f, 0.18f), Floor, apex.z + Range(-0.1f, 0.1f), 0f);
            _rocketTo[r] = new Vector4(apex.x, apex.y, apex.z, rise);
            _rocketColor[r] = new Vector4(c.r, c.g, c.b, NotBurst);
            _rocketPath[r] = new Vector4(Range(-0.22f, 0.22f), brightness, 0.18f, 0f);
            _lastLaunch = _clock;
        }

        /// <summary>The highest shell still on its way that has covered at least this share of its climb.</summary>
        int ReadyRocket(float enough)
        {
            int best = -1;
            float highest = enough;
            for (int r = 0; r < Rockets; r++)
            {
                float age = _rocketFrom[r].w;
                if (age < 0f || _rocketColor[r].w < NotBurst) continue;
                float done = age / _rocketTo[r].w;
                if (done < highest || done > 1.35f) continue;
                best = r;
                highest = done;
            }

            return best;
        }

        // An empty rocket slot, or else the one with the least left to show.
        int SpareRocket()
        {
            int best = 0;
            float most = float.MinValue;
            for (int r = 0; r < Rockets; r++)
            {
                float age = _rocketFrom[r].w;
                if (age < 0f) return r;
                float burst = _rocketColor[r].w;
                float spent = burst < NotBurst ? 100f + age - burst : age / _rocketTo[r].w;
                if (spent <= most) continue;
                best = r;
                most = spent;
            }

            return best;
        }

        // Same path as RocketAt in the shader, so a shell opens exactly where its streak ends.
        Vector3 RocketAt(int r, float t)
        {
            Vector4 a = _rocketFrom[r];
            Vector4 b = _rocketTo[r];
            float u = Mathf.Clamp01(t / b.w);
            float e = 1f - (1f - u) * (1f - u);
            var at = new Vector3(
                a.x + (b.x - a.x) * e + _rocketPath[r].x * e * (1f - e),
                a.y + (b.y - a.y) * e,
                a.z + (b.z - a.z) * e);
            float over = Mathf.Max(t - b.w, 0f);
            return at + _down * (0.15f * over * over);
        }

        // The best of a few random spots: the one farthest from every burst still alight, every shell on its way up
        // and the last shell. Both ends of the row and the top of the frame get their turn.
        Vector3 NextApex()
        {
            float high = Mathf.Lerp(0.5f, SkyHigh, _energy);
            Vector3 best = new Vector3(0f, 0.3f, 0f);
            float bestScore = -1f;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                var c = new Vector3(Range(-SkyHalfWidth, SkyHalfWidth), Range(SkyLow, high), Range(-0.18f, 0.18f));
                float score = Gap(c, _lastShellAt) * 0.7f;
                for (int i = 0; i < BigSlots; i++)
                {
                    if (_origin[i].w < 0f) continue;
                    score = Mathf.Min(score, Gap(c, _origin[i]));
                }

                for (int r = 0; r < Rockets; r++)
                {
                    if (_rocketFrom[r].w < 0f) continue;
                    score = Mathf.Min(score, Gap(c, _rocketTo[r]));
                }

                if (score <= bestScore) continue;
                best = c;
                bestScore = score;
            }

            return best;
        }

        // Squared distance across the picture; a height difference counts for a little more than a width one.
        static float Gap(Vector3 a, Vector4 b)
        {
            float dx = a.x - b.x;
            float dy = (a.y - b.y) * 1.25f;
            return dx * dx + dy * dy;
        }

        // Quiet passages favour the slow willow, loud ones the crisp shells; not the same twice running.
        int PickShape(float energy)
        {
            float willow = energy < 0.4f ? 0.45f : 0.18f;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float roll = Rand();
                int shape = roll < willow ? Willow
                    : roll < willow + (1f - willow) * 0.4f ? Peony
                    : roll < willow + (1f - willow) * 0.72f ? Chrysanthemum
                    : Ringed;
                if (shape != _lastShape) return shape;
            }

            return _lastShape == Peony ? Chrysanthemum : Peony;
        }

        void Open(int slot, Vector3 at, Vector4 motion, int shape, float share, float streak, float brightness,
            Quaternion turn, Color first, Color second, float width)
        {
            // Born a frame old, so it shows on the very frame of the onset.
            _origin[slot] = new Vector4(at.x, at.y, at.z, 0.014f);
            _motion[slot] = motion;
            _shape[slot] = new Vector4(shape, share, streak, brightness);
            _spin[slot] = new Vector4(turn.x, turn.y, turn.z, turn.w);
            _colorA[slot] = new Vector4(first.r, first.g, first.b, width);
            _colorB[slot] = new Vector4(second.r, second.g, second.b, 1f);
        }

        // An idle slot, or else the burst closest to burnt out.
        int FreeSlot(int first, int count)
        {
            int best = first;
            float most = -1f;
            for (int i = first; i < first + count; i++)
            {
                if (_origin[i].w < 0f) return i;
                float spent = _origin[i].w / _motion[i].w;
                if (spent <= most) continue;
                best = i;
                most = spent;
            }

            return best;
        }

        // At most three flashes in any second. Shells and rings that open together count as one.
        bool FlashFree(int limit)
        {
            int recent = 0;
            for (int i = 0; i < _flashes.Length; i++)
            {
                float ago = _clock - _flashes[i];
                if (ago < 0.06f) return true;
                if (ago < 1f) recent++;
            }

            return recent < limit;
        }

        void NoteFlash()
        {
            int oldest = 0;
            for (int i = 0; i < _flashes.Length; i++)
            {
                if (_clock - _flashes[i] < 0.06f) return;
                if (_flashes[i] < _flashes[oldest]) oldest = i;
            }

            _flashes[oldest] = _clock;
        }

        // Fountain i plays its own slice of the spectrum, low on the left to high on the right. Music always has less
        // energy up high, so each slice is divided by its own recent peak: every jet reaches full height on its own
        // loudest moments and the whole palette shows along the row.
        void Fountain(AudioFeatures f, Palette palette, float dt)
        {
            // dt is never longer than a step, so at most one sample moves into the past per frame.
            _jetPhase += dt;
            bool record = _jetPhase >= JetStep;
            if (record) _jetPhase -= JetStep;

            int bands = f.BandCount;
            for (int i = 0; i < Fountains; i++)
            {
                int first = i * bands / Fountains;
                int end = Mathf.Max(first + 1, (i + 1) * bands / Fountains);
                float mean = 0f;
                float top = 0f;
                for (int b = first; b < end; b++)
                {
                    mean += f.Bands[b];
                    top = Mathf.Max(top, f.Bands[b]);
                }

                mean /= end - first;
                float raw = 0.45f * mean + 0.55f * top;
                // Fast to catch a new peak, slow to forget it; never trusting a band that is only noise.
                _jetPeak[i] = Mathf.Max(raw, _jetPeak[i] - dt * 0.09f);
                float target = Mathf.Clamp01(raw / Mathf.Max(_jetPeak[i], 0.14f));
                // Every jet plays a little all the time, so the top of the spectrum (always the quietest) is never dead.
                target = 0.12f + 0.88f * Mathf.Pow(target, 1.25f);
                // Idle: a slow wave rolls along the row.
                if (f.Silent) target = 0.2f + 0.12f * Mathf.Sin(_clock * 0.8f + i * 0.9f);

                float level = _fountain[i].w;
                level += (target - level) * (1f - Mathf.Exp(-dt / (target > level ? 0.06f : 0.28f)));
                level = Mathf.Clamp01(level);
                Color c = Vivid(palette, i / (Fountains - 1f), 0.05f);
                _fountain[i] = new Vector4(c.r, c.g, c.b, level);

                // Sample 0 is now; sample k was recorded _jetPhase + (k - 1) steps ago.
                int now = i * JetSamples;
                if (record)
                {
                    for (int k = JetSamples - 1; k > 0; k--) _jetLevels[now + k] = _jetLevels[now + k - 1];
                }

                _jetLevels[now] = level;
                for (int block = now / 4; block < (now + JetSamples) / 4; block++)
                {
                    _jetPast[block] = new Vector4(_jetLevels[block * 4], _jetLevels[block * 4 + 1],
                        _jetLevels[block * 4 + 2], _jetLevels[block * 4 + 3]);
                }
            }
        }

        void Upload(Palette palette, AudioFeatures f)
        {
            _material.SetVectorArray(OriginId, _origin);
            _material.SetVectorArray(MotionId, _motion);
            _material.SetVectorArray(ShapeId, _shape);
            _material.SetVectorArray(SpinId, _spin);
            _material.SetVectorArray(ColorAId, _colorA);
            _material.SetVectorArray(ColorBId, _colorB);
            _material.SetVectorArray(RocketFromId, _rocketFrom);
            _material.SetVectorArray(RocketToId, _rocketTo);
            _material.SetVectorArray(RocketColorId, _rocketColor);
            _material.SetVectorArray(RocketPathId, _rocketPath);
            _material.SetVectorArray(FountainId, _fountain);
            _material.SetVectorArray(JetPastId, _jetPast);
            _material.SetVector(DownId, _down);
            _material.SetVector(AudioId, new Vector4(_treble, Mathf.Clamp01(f.TrebleHit), _clock, _jetPhase));
            _material.SetVector(AudioTwoId, new Vector4(_bass, f.Silent ? 0f : Mathf.Clamp01(f.BassHit),
                f.Silent ? 0f : Mathf.Clamp01(f.MidHit), _energy));
            _material.SetVector(GlintAId, Vivid(palette, 0.9f, 0.35f));
            _material.SetVector(GlintBId, Vivid(palette, 0.45f, 0.25f));
        }

        // A palette colour lifted toward full brightness (some ramps start very dark), ready for the shader.
        // Blue and violet are dim to the eye and sink into the purple sky, so they are paled a little further.
        static Color Vivid(Palette palette, float t, float white)
        {
            Color c = palette.Sample(t);
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float gain = max > 0.001f ? Mathf.Lerp(1f, 1f / max, 0.75f) : 1f;
            var lifted = new Color(c.r * gain, c.g * gain, c.b * gain, 1f);
            float luma = 0.2126f * lifted.r + 0.7152f * lifted.g + 0.0722f * lifted.b;
            float blue = Mathf.Clamp01(lifted.b - lifted.r * 0.5f);
            white = Mathf.Clamp01(white + Mathf.Max(0f, 0.6f - luma) * 0.9f * blue);
            return CreatureDraw.ToVertex(Color.Lerp(lifted, Color.white, white));
        }

        // xorshift32: the same show every time the scene is built.
        float Rand()
        {
            _seed ^= _seed << 13;
            _seed ^= _seed >> 17;
            _seed ^= _seed << 5;
            return (_seed & 0xFFFFFFu) / 16777216f;
        }

        float Range(float from, float to) => from + (to - from) * Rand();

        Quaternion RandomTurn() => Quaternion.Euler(Range(0f, 360f), Range(0f, 360f), Range(0f, 360f));

        Vector3 InBall()
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var v = new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f));
                if (v.sqrMagnitude <= 1f) return v;
            }

            return Vector3.up * 0.5f;
        }

        Mesh BuildMesh()
        {
            const int quads = CrackleSlots * CrackleSparks + Slots + Rockets * (RocketEmbers + 1) + Glints + Fountains;
            const int bigStreaks = BigSlots * BigSparks;
            const int ringStreaks = RingSlots * RingSparks;
            const int jetStreaks = Fountains * FountainSparks;
            // A streak of n segments has a round nose and n + 1 cross-sections behind it.
            const int vertices = quads * 4 + 2 * (bigStreaks * (BigSegments + 2) + ringStreaks * (RingSegments + 2)
                + Rockets * (RocketSegments + 2) + jetStreaks * (FountainSegments + 2));
            const int indices = 6 * (quads + bigStreaks * (BigSegments + 1) + ringStreaks * (RingSegments + 1)
                + Rockets * (RocketSegments + 1) + jetStreaks * (FountainSegments + 1));
            var mesh = new Builder(vertices, indices);

            // Large shells: a Fibonacci sphere of launch directions.
            var order = new int[BigSparks];
            for (int slot = 0; slot < BigSlots; slot++)
            {
                // Shuffled ranks, so a shell with fewer sparks is thinner all over rather than missing a cap.
                for (int i = 0; i < BigSparks; i++) order[i] = i;
                for (int i = BigSparks - 1; i > 0; i--)
                {
                    int j = Mathf.Min(i, (int)(Rand() * (i + 1)));
                    (order[i], order[j]) = (order[j], order[i]);
                }

                for (int i = 0; i < BigSparks; i++)
                {
                    float y = 1f - 2f * (i + 0.5f) / BigSparks;
                    float girth = Mathf.Sqrt(1f - y * y);
                    float turn = i * 2.399963f;
                    var direction = new Vector3(Mathf.Cos(turn) * girth, y, Mathf.Sin(turn) * girth) + InBall() * 0.08f;
                    mesh.Streak(KindSpark, slot, (order[i] + 0.5f) / BigSparks, Rand(), Rand(), direction.normalized, BigSegments);
                }
            }

            // Rings: directions round a circle. Golden-ratio ranks keep any share of them evenly spread.
            for (int slot = BigSlots; slot < BigSlots + RingSlots; slot++)
            {
                for (int i = 0; i < RingSparks; i++)
                {
                    float angle = (i + Range(-0.2f, 0.2f)) / RingSparks * Mathf.PI * 2f;
                    var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), Range(-0.03f, 0.03f));
                    mesh.Streak(KindSpark, slot, Mathf.Repeat(i * 0.618034f, 1f), Rand(), Rand(), direction, RingSegments);
                }
            }

            for (int slot = BigSlots + RingSlots; slot < Slots; slot++)
            {
                for (int i = 0; i < CrackleSparks; i++)
                    mesh.Quad(KindCrackle, slot, (i + 0.5f) / CrackleSparks, Rand(), Rand(), InBall());
            }

            for (int slot = 0; slot < Slots; slot++) mesh.Quad(KindFlash, slot, 0f, 0f, 0f, Vector3.zero);

            for (int r = 0; r < Rockets; r++)
            {
                mesh.Streak(KindRocket, r, 0f, 0f, 0f, Vector3.zero, RocketSegments);
                // A negative rank marks the one quad that is the shell's head; the others are its embers.
                mesh.Quad(KindEmber, r, -1f, 0f, 0f, Vector3.zero);
                for (int i = 0; i < RocketEmbers; i++)
                    mesh.Quad(KindEmber, r, (i + Rand()) / RocketEmbers, Rand(), Rand(), InBall());
            }

            // Fountains stand along a deep arc under the show, farthest in the middle: from a headset below the
            // row bows like a smile, and from the front it stays a row.
            for (int i = 0; i < Fountains; i++)
            {
                var home = NozzleAt(i);
                mesh.Quad(KindNozzle, i, 0f, 0f, 0f, home);
                for (int k = 0; k < FountainSparks; k++)
                {
                    var jitter = new Vector3(Range(-0.02f, 0.02f), 0f, Range(-0.02f, 0.02f));
                    mesh.Streak(KindFountain, i, (k + Range(0f, 0.8f)) / FountainSparks, Rand(), Rand(), home + jitter, FountainSegments);
                }
            }

            // Glints all through the volume, for the high end and for depth.
            for (int i = 0; i < Glints; i++)
            {
                var home = new Vector3(Range(-1.8f, 1.8f), Range(-0.8f, 1.3f), Range(-0.5f, 0.5f));
                mesh.Quad(KindGlint, 0, Rand(), Rand(), Rand(), home);
            }

            return mesh.ToMesh("Beat Fireworks");
        }

        static Vector3 NozzleAt(int i)
        {
            float u = i / (Fountains - 1f);
            return new Vector3(Mathf.Lerp(-1.25f, 1.25f, u), Floor + 0.02f, 0.02f + 0.38f * Mathf.Sin(Mathf.PI * u));
        }

        /// <summary>
        /// Collects the static geometry. Every vertex of an element carries the same position (a launch
        /// direction, a scatter or a home point) and the shader pulls the corners apart.
        /// </summary>
        sealed class Builder
        {
            readonly Vector3[] _vertices;
            readonly Vector4[] _element;
            readonly Vector4[] _corner;
            readonly int[] _indices;
            int _vertex;
            int _index;

            public Builder(int vertices, int indices)
            {
                _vertices = new Vector3[vertices];
                _element = new Vector4[vertices];
                _corner = new Vector4[vertices];
                _indices = new int[indices];
            }

            public void Quad(int kind, int slot, float rank, float randomA, float randomB, Vector3 at)
            {
                var element = new Vector4(kind, slot, rank, randomA);
                int first = _vertex;
                for (int c = 0; c < 4; c++)
                {
                    Add(at, element, new Vector4((c & 1) == 0 ? -1f : 1f, c < 2 ? -1f : 1f, 0f, randomB));
                }

                Join(first);
            }

            public void Streak(int kind, int slot, float rank, float randomA, float randomB, Vector3 at, int segments)
            {
                var element = new Vector4(kind, slot, rank, randomA);
                int first = _vertex;
                for (int p = 0; p <= segments + 1; p++)
                {
                    // Cross-section 0 is the round nose, 1 the head, and the rest run back to the end of the tail.
                    float tail = p <= 1 ? 0f : (p - 1) / (float)segments;
                    float nose = p == 0 ? 1f : 0f;
                    Add(at, element, new Vector4(tail, -1f, nose, randomB));
                    Add(at, element, new Vector4(tail, 1f, nose, randomB));
                }

                for (int p = 0; p <= segments; p++) Join(first + p * 2);
            }

            void Add(Vector3 at, Vector4 element, Vector4 corner)
            {
                _vertices[_vertex] = at;
                _element[_vertex] = element;
                _corner[_vertex] = corner;
                _vertex++;
            }

            // Two triangles over the four vertices starting at first.
            void Join(int first)
            {
                _indices[_index++] = first;
                _indices[_index++] = first + 2;
                _indices[_index++] = first + 1;
                _indices[_index++] = first + 1;
                _indices[_index++] = first + 2;
                _indices[_index++] = first + 3;
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (_vertices.Length > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.vertices = _vertices;
                mesh.SetUVs(0, _element);
                mesh.SetUVs(1, _corner);
                mesh.triangles = _indices;
                // The shader moves everything, so the bounds are those of the show, not of the mesh data: the
                // fountains and glints, and the big shells that open about 1 m from the middle.
                mesh.bounds = new Bounds(new Vector3(0f, 0.2f, 0f), new Vector3(3.8f, 2.6f, 1.6f));
                return mesh;
            }
        }
    }
}
