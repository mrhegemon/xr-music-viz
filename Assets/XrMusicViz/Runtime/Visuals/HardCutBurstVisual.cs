using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// BeatDrop-inspired hard cuts: 48 shards of light stand in one formation (sunburst, iris, twin wheels,
    /// urchin or four-way cross) and, on a strong bass beat, snap into the next one in a new pair of colours while a
    /// shock ring and a spray of sparks burst from the middle. Cuts are a few seconds apart, so each is an event; the
    /// kicks between them send a faint ring and an echo of the whole figure that swells outward and fades, and they
    /// swell the hub. Each shard follows its own band (mirrored, so no side goes quiet), mids light the shards,
    /// hi-hats flash their points and bass swells the hub and the aura behind the figure. A soft band of light marks
    /// where the shards stand. Every shard is a lit tube of colour with a hot ridge and its own bloom, and the
    /// shards lean toward the viewer (the twin wheels sit a long way apart) so the figure has depth. Between cuts
    /// the figure turns gently. Cuts come from strong bass beats, from weaker kicks when the beat flags are off
    /// (the Calm feel), and after a while from the clock alone. One draw call (XrMusicViz/HardCutBurst).
    /// </summary>
    public sealed class HardCutBurstVisual : VisualBase
    {
        const int Blades = 48;                 // CUT_BLADES in XrHardCutBurst.shader
        const int Bursts = 2;                  // CUT_BURSTS
        const int Rings = 5;                   // CUT_RINGS: four shock rings and the standing ring of light
        const int ShockRings = Rings - 1;
        const int Sparks = 150;
        const int RingSegments = 96;
        const int Formations = 5;
        const float OpeningHold = 4.2f;      // the sunburst the scene opens on stays a little longer than the others
        const float ShortestGap = 2.2f;      // a cut is an event: a strong beat cuts once this long has passed
        const float SoftGap = 4.5f;          // a weaker kick cuts after this long (the Calm feel has no beat flags)
        const float LongestGap = 6.5f;       // and with no kick at all the clock cuts, so a quiet input still changes
        const float KickLevel = 0.2f;        // the bass onset envelope rising through this is a kick
        const float ClockWrap = 400f * Mathf.PI;   // every slow swing completes whole cycles, so nothing jumps

        static readonly int BaseId = Shader.PropertyToID("_Base");
        static readonly int TipId = Shader.PropertyToID("_Tip");
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int BurstId = Shader.PropertyToID("_Burst");
        static readonly int RingId = Shader.PropertyToID("_Ring");
        static readonly int HubId = Shader.PropertyToID("_Hub");
        static readonly int AuraId = Shader.PropertyToID("_Aura");
        static readonly int EchoId = Shader.PropertyToID("_Echo");
        static readonly int ToneAId = Shader.PropertyToID("_ToneA");
        static readonly int ToneBId = Shader.PropertyToID("_ToneB");
        static readonly float[] HubSides = { 24f, 6f, 8f, 48f, 4f };
        // The iris opens wide around its hub, so that hub is the largest; the others sit inside their shards.
        static readonly float[] HubRadius = { 0.15f, 0.3f, 0.15f, 0.15f, 0.15f };
        // Where the feet of each formation stand: the radius of its band of light.
        static readonly float[] FootRing = { 0.34f, 1f, 0.62f, 0.28f, 0.26f };
        // How far the soft light behind each formation reaches, and how strong it is: the twin wheels have an empty
        // middle, which the light fills so it does not read as a dark disc inside the band.
        static readonly float[] AuraRadius = { 0.85f, 1.05f, 0.9f, 0.85f, 0.85f };
        static readonly float[] AuraBoost = { 1f, 1f, 1.8f, 1f, 1f };
        // Half the width of the band of light the shards stand on.
        static readonly float[] BandHalf = { 0.13f, 0.13f, 0.2f, 0.13f, 0.13f };

        readonly Vector4[] _base = new Vector4[Blades];
        readonly Vector4[] _tip = new Vector4[Blades];
        readonly Vector4[] _tint = new Vector4[Blades];
        readonly Vector4[] _burst = new Vector4[Bursts];
        readonly Vector4[] _ring = new Vector4[Rings];
        readonly float[] _ringAge = new float[Rings];
        readonly float[] _ringPeak = new float[Rings];
        readonly float[] _ringReach = new float[Rings];
        readonly float[] _level = new float[Blades];
        readonly Vector3[] _urchin = new Vector3[Blades];

        Material _material;
        Mesh _mesh;
        Palette _palette;
        Vector4 _toneA, _toneB;
        float _time, _sinceCut, _sinceBeat, _angle, _spin, _hue, _hat, _mid, _bass, _prevHit;
        float _echoAge, _echoPeak, _echoReach;
        int _formation, _nextRing, _nextBurst, _cuts;

        public override string Name => "Hard-Cut Burst";

        // Panel: the formations are drawn to be seen face on. They reach about 1.1 m from the middle, which this
        // radius frames at roughly two thirds of the screen's height.
        public override VisualFraming Framing => new VisualFraming(1.3f, 0f, 10f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _time = _sinceBeat = _angle = _hat = _mid = _bass = _prevHit = 0f;
            _sinceCut = ShortestGap - OpeningHold;
            _spin = 1f;
            _hue = 0.04f;
            _echoAge = 10f;
            _echoPeak = _echoReach = 0f;
            _formation = _nextRing = _nextBurst = _cuts = 0;
            _palette = null;
            System.Array.Clear(_level, 0, Blades);
            System.Array.Clear(_ring, 0, Rings);
            System.Array.Clear(_burst, 0, Bursts);
            System.Array.Clear(_ringPeak, 0, Rings);
            System.Array.Clear(_ringAge, 0, Rings);
            for (int i = 0; i < Blades; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / Blades;
                float r = Mathf.Sqrt(1f - y * y);
                _urchin[i] = new Vector3(r * Mathf.Cos(i * 2.39996f), y, r * Mathf.Sin(i * 2.39996f));
            }

            Shader shader = Shader.Find("XrMusicViz/HardCutBurst");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/HardCutBurst is missing.");
                return;
            }

            _material = new Material(shader) { name = "Hard-Cut Burst" };
            _mesh = BuildMesh();
            SpectrogramHistory.Attach(Root, "Cut", _mesh, _material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time = Mathf.Repeat(_time + dt, ClockWrap);
            bool silent = features.Silent;
            _sinceCut += dt;
            _sinceBeat += dt;
            _echoAge = Mathf.Min(10f, _echoAge + dt);
            float hit = silent ? 0f : features.BassHit;
            _bass = silent ? _bass * Mathf.Exp(-dt * 8f) : hit;
            float mid = silent ? 0f : features.MidHit;
            _mid += (mid - _mid) * (1f - Mathf.Exp(-dt * 18f));
            float hatNow = silent ? 0f : features.TrebleHit;
            _hat += (hatNow - _hat) * (1f - Mathf.Exp(-dt * 20f));

            bool recolor = !ReferenceEquals(palette, _palette);
            if (!silent)
            {
                // A kick is a beat flag, or the bass onset envelope rising through a low level: the second works in
                // the Calm feel, which switches the beat flags off, and with weak or beatless input.
                bool rising = hit >= KickLevel && _prevHit < KickLevel;
                bool kick = features.Beat || rising;
                float strength = Mathf.Max(features.BeatStrength, hit);
                bool cut = (kick && hit >= 0.62f && _sinceCut >= ShortestGap)
                    || (rising && _sinceCut >= SoftGap)
                    || (kick && _sinceCut >= LongestGap)
                    || _sinceCut >= LongestGap + 1.5f;
                if (cut)
                {
                    Cut(strength);
                    recolor = true;
                }
                else if (kick)
                {
                    LaunchRing(0.32f + 0.3f * strength, 0.8f);
                    Echo(0.3f + 0.3f * strength, 0.18f);
                }

                if (kick) _sinceBeat = 0f;
            }

            _prevHit = hit;
            if (recolor) Recolor(palette);

            _angle = Mathf.Repeat(_angle + _spin * dt * (silent ? 2.5f : 4f + 4f * features.Energy), 360f * 5f);
            PlaceBlades(features, silent, dt);
            UpdateRingsAndSparks(dt, silent);

            float hub = HubRadius[_formation] * (1f + 0.4f * _bass) + (silent ? 0.006f * Mathf.Sin(_time * 1.3f) : 0.01f * features.Loudness);
            float glow = silent ? 0.2f + 0.08f * Mathf.Sin(_time * 1.3f) : Mathf.Clamp01(0.2f + 0.8f * _bass);
            _material.SetVector(HubId, new Vector4(hub, HubSides[_formation], -_angle * Mathf.Deg2Rad, glow));

            // The soft light behind the figure breathes with the bass and the mids.
            float aura = silent ? (0.22f + 0.06f * Mathf.Sin(_time * 1.3f)) * AuraBoost[_formation] : 0.26f * AuraBoost[_formation] + 0.3f * _bass + 0.12f * _mid;
            _material.SetVector(AuraId, new Vector4(AuraRadius[_formation] * (1f + 0.07f * _bass), aura, 0f, 0f));

            // The echo of the shards: the figure again, pushed out and back, fading as it goes.
            float echoStrength = silent ? 0f : _echoPeak * Mathf.Exp(-_echoAge * 7f) * Mathf.Min(1f, _echoAge * 25f);
            float echoScale = 1f + _echoReach * (1f - Mathf.Exp(-_echoAge * 8f));
            _material.SetVector(EchoId, new Vector4(echoScale, echoStrength, 0.25f, 0f));

            _material.SetVectorArray(BaseId, _base);
            _material.SetVectorArray(TipId, _tip);
            _material.SetVectorArray(TintId, _tint);
            _material.SetVectorArray(RingId, _ring);
            _material.SetVectorArray(BurstId, _burst);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
            _palette = null;
        }

        void Cut(float strength)
        {
            _formation = (_formation + 1) % Formations;
            _sinceCut = 0f;
            _cuts++;
            _spin = -_spin;
            _hue = Mathf.Repeat(_hue + 0.29f, 1f);

            LaunchRing(0.85f + 0.15f * strength, 1.2f);
            Echo(1f, 0.42f);
            _burst[_nextBurst] = new Vector4(0f, 0.75f + 0.25f * strength, _cuts * 2.4f, 0f);
            _nextBurst = (_nextBurst + 1) % Bursts;
        }

        void LaunchRing(float peak, float reach)
        {
            _ringAge[_nextRing] = 0f;
            _ringPeak[_nextRing] = peak;
            _ringReach[_nextRing] = reach;
            _nextRing = (_nextRing + 1) % ShockRings;
        }

        void Echo(float peak, float reach)
        {
            _echoAge = 0f;
            _echoPeak = peak;
            _echoReach = reach;
        }

        void UpdateRingsAndSparks(float dt, bool silent)
        {
            for (int k = 0; k < ShockRings; k++)
            {
                float age = _ringAge[k];
                float radius = 0.18f + _ringReach[k] * (1f - Mathf.Exp(-age * 5.5f));
                float strength = _ringPeak[k] * (1f - Mathf.SmoothStep(0f, 1f, (age - 0.08f) / 0.5f));
                float width = 0.007f + 0.024f * _ringPeak[k] * (1f - Mathf.SmoothStep(0f, 1f, age / 0.45f));
                _ring[k] = new Vector4(radius, strength, width, 0f);
                _ringAge[k] = Mathf.Min(10f, age + dt);
            }

            // The band the shards stand on: a fine line of light in a wide soft glow that breathes with the bass and
            // the mids.
            float standing = silent ? 0.3f + 0.06f * Mathf.Sin(_time * 1.3f) : 0.36f + 0.25f * _bass + 0.12f * _mid;
            _ring[ShockRings] = new Vector4(FootRing[_formation], standing, BandHalf[_formation] + 0.03f * _bass, 0f);

            for (int b = 0; b < Bursts; b++)
            {
                _burst[b].x = Mathf.Min(10f, _burst[b].x + dt);
                if (_burst[b].x > 1.5f) _burst[b].y = 0f;
            }
        }

        void PlaceBlades(AudioFeatures features, bool silent, float dt)
        {
            float release = Mathf.Exp(-dt * 7f);
            float spin = _angle * Mathf.Deg2Rad;
            // A cut lands too long and springs back.
            float punch = _cuts > 0 ? 1f + 0.22f * Mathf.Exp(-_sinceCut * 9f) * Mathf.Cos(_sinceCut * 21f) : 1f;
            float flash = _cuts > 0 ? Mathf.Exp(-_sinceCut * 7f) : 0f;
            float nudge = silent ? 0f : 0.14f * Mathf.Exp(-_sinceBeat * 9f);
            // The whole figure swells a little with every kick.
            float pulse = 1f + 0.045f * _bass;
            Quaternion tumble = Quaternion.Euler(18f, _angle * 1.4f, 0f);

            for (int i = 0; i < Blades; i++)
            {
                // Bass at the quarter points, treble between them; in the cross, bass down the middle of each arm.
                int k = i % 24;
                float u = _formation == 4 ? Mathf.Abs(i % 12 - 5.5f) / 5.5f : (k <= 12 ? k : 24 - k) / 12f;
                float target;
                if (silent)
                {
                    target = 0.28f + 0.11f * Mathf.Sin(_time * 0.9f + i * 0.5236f);
                }
                else
                {
                    float level = VisualUtil.BandRange(features, u * 0.84f, u * 0.84f + 0.05f) * (1f + 0.6f * u);
                    target = Mathf.Clamp01((level - Mathf.Lerp(0.2f, 0.08f, u)) / 0.64f);
                }

                _level[i] = Mathf.Max(target, _level[i] * release);
                float s = _level[i];
                float stretch = punch + nudge;

                Vector3 foot;
                Vector3 tip;
                float width;
                bool second;
                float facing = 1f;   // shards seen end on pile up in the middle, so they are dimmed
                switch (_formation)
                {
                    case 0: // Sunburst: long and short shards out from a ring, swept a little, leaning at the viewer.
                    {
                        Vector3 d = Radial(i / (float)Blades, spin);
                        bool minor = (i & 1) != 0;
                        float length = (0.3f + 0.62f * s) * (minor ? 0.55f : 1f);
                        Vector3 sweep = new Vector3(d.x - d.y * 0.1f, d.y + d.x * 0.1f, 0f).normalized;
                        foot = d * FootRing[0];
                        tip = foot + sweep * (length * stretch);
                        tip.z = -0.36f * length * stretch;
                        width = minor ? 0.019f : 0.034f;
                        second = minor;
                        break;
                    }
                    case 1: // Iris: shards leaning in from a wide ring, a shallow cone opening toward the viewer.
                    {
                        Vector3 d = Radial(i / (float)Blades, spin);
                        Vector3 inward = Radial(i / (float)Blades, spin + 0.62f);
                        float length = 0.3f + 0.55f * s;
                        foot = d * FootRing[1];
                        tip = foot - inward * (length * stretch);
                        tip.z = -0.3f * length * stretch;
                        width = 0.036f;
                        second = (i & 3) >= 2;
                        break;
                    }
                    case 2: // Twin wheels a long way apart, turning against each other: the far one (drawn first) is
                    {       // the big warm one, the near one small and cool, so the pair has depth from any side.
                        bool outer = i < 24;
                        float way = outer ? -1f : 1f;
                        Vector3 d = Radial((i % 24) / 24f, spin * 1.6f * way);
                        var tangent = new Vector3(-d.y * way, d.x * way, 0f);
                        Vector3 lean = (tangent + d * (outer ? 0.75f : 0.55f)).normalized;
                        float length = outer ? 0.52f + 0.45f * s : 0.26f + 0.34f * s;
                        foot = d * (outer ? FootRing[2] : 0.2f);
                        foot.z = outer ? 0.32f : -0.3f;
                        tip = foot + lean * (length * stretch);
                        width = outer ? 0.052f : 0.036f;
                        second = outer;
                        break;
                    }
                    case 3: // Urchin: shards on every side, flattened toward the viewer.
                    {
                        Vector3 d = tumble * _urchin[i];
                        d.z *= 0.7f;
                        facing = 0.45f + 0.55f * Mathf.Clamp01(Mathf.Sqrt(d.x * d.x + d.y * d.y));
                        float length = 0.32f + 0.56f * s;
                        foot = d * FootRing[3];
                        tip = d * (FootRing[3] + length * stretch);
                        width = 0.034f;
                        second = (i & 1) != 0;
                        break;
                    }
                    default: // Cross: four fans of shards, longest down the middle of each.
                    {
                        int arm = i / 12;
                        float spread = (i % 12 - 5.5f) / 5.5f;
                        Vector3 d = Radial(arm * 0.25f + 0.125f + spread * 0.062f, spin);
                        float inner = 0.2f + 0.1f * Mathf.Abs(spread);
                        float length = (0.34f + 0.72f * s) * (1f - 0.4f * Mathf.Abs(spread));
                        foot = d * inner;
                        foot.z = (i & 1) != 0 ? 0.16f : -0.16f;
                        tip = d * (inner + length * stretch);
                        tip.z = foot.z;
                        width = 0.03f;
                        second = (arm & 1) != 0;
                        break;
                    }
                }

                float bright = (silent ? 0.7f : 0.6f + 0.6f * s + 0.4f * _mid + 0.3f * flash) * facing;
                float glint = silent
                    ? 0.14f * Mathf.Max(0f, Mathf.Sin(_time * 0.8f + i * 2.39996f))
                    : Mathf.Clamp01(_hat * (0.25f + 0.9f * u) * ((i * 7 + _cuts) % 3 == 0 ? 1f : 0.3f) + 0.7f * flash);

                float thick = width * (1f + 0.45f * _bass * (1f - u));
                foot *= pulse;
                tip *= pulse;
                _base[i] = new Vector4(foot.x, foot.y, foot.z, thick);
                _tip[i] = new Vector4(tip.x, tip.y, tip.z, bright);
                Vector4 tone = second ? _toneB : _toneA;
                _tint[i] = new Vector4(tone.x, tone.y, tone.z, glint);
            }
        }

        // Every cut moves the pair of colours on around the palette.
        void Recolor(Palette palette)
        {
            _palette = palette;
            // Half a ramp apart, so the two never come out the same.
            Color a = Vivid(palette.Sample(_hue));
            Color b = Vivid(palette.Sample(Mathf.Repeat(_hue + 0.5f, 1f)));
            Color la = CreatureDraw.ToVertex(a);
            Color lb = CreatureDraw.ToVertex(b);
            _toneA = new Vector4(la.r, la.g, la.b, 1f);
            _toneB = new Vector4(lb.r, lb.g, lb.b, 1f);
            _material.SetVector(ToneAId, _toneA);
            _material.SetVector(ToneBId, _toneB);
        }

        // Full brightness and a little more colour, so the shards come out as light and not as pastels.
        static Color Vivid(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            Color o = Color.HSVToRGB(h, Mathf.Min(1f, s * 1.2f), Mathf.Min(1f, v * 2.4f));
            return new Color(o.r, o.g, o.b, 1f);
        }

        // A unit vector in the plane: fraction 0 points up.
        static Vector3 Radial(float fraction, float turn)
        {
            float a = Mathf.PI * 0.5f + fraction * Mathf.PI * 2f + turn;
            return new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
        }

        static Mesh BuildMesh()
        {
            var mesh = new SpectrogramMesh(Blades * 3 + 1 + Rings * RingSegments + Bursts * Sparks + 1);

            // Layer 0: the shards.
            for (int i = 0; i < Blades; i++)
            {
                var at = new Vector3(0f, 0f, 0f);
                mesh.Quad(at, new Vector4(-0.12f, -1f, i, 0f), at, new Vector4(-0.12f, 1f, i, 0f),
                    at, new Vector4(1.12f, -1f, i, 0f), at, new Vector4(1.12f, 1f, i, 0f));
            }

            // Layer 1: the glints at their points.
            for (int i = 0; i < Blades; i++)
            {
                var at = new Vector3(0f, 0f, 1f);
                mesh.Quad(at, new Vector4(-1f, -1f, i, 0f), at, new Vector4(1f, -1f, i, 0f),
                    at, new Vector4(-1f, 1f, i, 0f), at, new Vector4(1f, 1f, i, 0f));
            }

            // Layer 2: the hub.
            var hub = new Vector3(0f, 0f, 2f);
            mesh.Quad(hub, new Vector4(-1f, -1f, 0f, 0f), hub, new Vector4(1f, -1f, 0f, 0f),
                hub, new Vector4(-1f, 1f, 0f, 0f), hub, new Vector4(1f, 1f, 0f, 0f));

            // Layer 3: the shock rings and the band the shards stand on.
            var ring = new Vector3(0f, 0f, 3f);
            for (int k = 0; k < Rings; k++)
            {
                for (int s = 0; s < RingSegments; s++)
                {
                    float a0 = Mathf.PI * 2f * s / RingSegments;
                    float a1 = Mathf.PI * 2f * (s + 1) / RingSegments;
                    float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0), c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
                    mesh.Quad(ring, new Vector4(c0, s0, -1f, k), ring, new Vector4(c0, s0, 1f, k),
                        ring, new Vector4(c1, s1, -1f, k), ring, new Vector4(c1, s1, 1f, k));
                }
            }

            // Layer 4: the sparks.
            var random = new System.Random(23);
            for (int b = 0; b < Bursts; b++)
            {
                for (int s = 0; s < Sparks; s++)
                {
                    // Even angles with a little jitter, so no side of a burst is bare.
                    float angle = (s + (float)random.NextDouble()) / Sparks;
                    var at = new Vector3(angle, (float)random.NextDouble(), 4f);
                    float seed = (float)random.NextDouble();
                    mesh.Quad(at, new Vector4(0f, -1f, b, seed), at, new Vector4(0f, 1f, b, seed),
                        at, new Vector4(1f, -1f, b, seed), at, new Vector4(1f, 1f, b, seed));
                }
            }

            // Layer 5: the aura behind the figure.
            var aura = new Vector3(0f, 0f, 5f);
            mesh.Quad(aura, new Vector4(-1f, -1f, 0f, 0f), aura, new Vector4(1f, -1f, 0f, 0f),
                aura, new Vector4(-1f, 1f, 0f, 0f), aura, new Vector4(1f, 1f, 0f, 0f));

            // Layer 6: the echo of each shard.
            for (int i = 0; i < Blades; i++)
            {
                var at = new Vector3(0f, 0f, 6f);
                mesh.Quad(at, new Vector4(-0.12f, -1f, i, 0f), at, new Vector4(-0.12f, 1f, i, 0f),
                    at, new Vector4(1.12f, -1f, i, 0f), at, new Vector4(1.12f, 1f, i, 0f));
            }

            // The figure fills about 2.3 m across and 1.1 m deep; a spark at the end of its flight reaches further, but
            // only for a moment, so the bounds hold the figure, which is what the cameras frame.
            return mesh.Build("Hard-Cut Burst", new Bounds(Vector3.zero, new Vector3(2.4f, 2.4f, 1.2f)));
        }
    }
}
