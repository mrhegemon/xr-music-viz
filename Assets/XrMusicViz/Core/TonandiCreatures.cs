using System;
using static XrMusicViz.Core.TonandiMath;

namespace XrMusicViz.Core
{
    /// <summary>
    /// A pointer sample in chandelier-local metres. Engine-free so creature sims can be tested
    /// without Unity. XR hands, controllers, and the desktop mouse all convert into this.
    /// </summary>
    public struct CreatureHand
    {
        public bool Active;
        public float X;
        public float Y;
        public float Z;
        public bool Pinching;
        public float Strength;
        /// <summary>True for a reachable fingertip; false for a mouse pointer or a far aim ray.</summary>
        public bool Direct;

        public static CreatureHand At(float x, float y, float z, bool pinch = true, float strength = 1f, bool direct = false)
        {
            return new CreatureHand
            {
                Active = true,
                X = x,
                Y = y,
                Z = z,
                Pinching = pinch,
                Strength = strength,
                Direct = direct
            };
        }
    }

    public static class CreatureHands
    {
        public static float Weight(CreatureHand hand)
        {
            if (!hand.Active) return 0f;
            float s = CoreMath.Clamp01(hand.Strength);
            if (hand.Pinching) s = 1f;
            else if (s < 0.05f) s = 0.35f;
            return s;
        }

        /// <summary>Drawing takes a pinch (or a held button): a hand merely in view must not scribble.</summary>
        public static bool IsDrawing(CreatureHand hand)
        {
            return hand.Active && hand.Pinching;
        }

        public static CreatureHand DrawingPen(CreatureHand primary, CreatureHand secondary)
        {
            if (IsDrawing(primary)) return primary;
            if (IsDrawing(secondary)) return secondary;
            return default;
        }

        public static CreatureHand Nearest(CreatureHand a, CreatureHand b, float x, float y, float z)
        {
            if (!a.Active) return b.Active ? b : default;
            if (!b.Active) return a;
            return Dist2(a, x, y, z) <= Dist2(b, x, y, z) ? a : b;
        }

        public static float Dist2(CreatureHand hand, float x, float y, float z)
        {
            float dx = hand.X - x;
            float dy = hand.Y - y;
            float dz = hand.Z - z;
            return dx * dx + dy * dy + dz * dz;
        }

        public static float SampleBand(AudioFeatures features, float t)
        {
            if (features == null || features.BandCount <= 0) return 0f;
            t = CoreMath.Clamp01(t);
            float pos = t * (features.BandCount - 1);
            int i = (int)pos;
            int j = i + 1;
            if (j >= features.BandCount) return features.Bands[features.BandCount - 1];
            float u = pos - i;
            return features.Bands[i] * (1f - u) + features.Bands[j] * u;
        }

        public static float BandGroup(AudioFeatures features, int group, int groups)
        {
            if (features == null || features.BandCount <= 0 || groups <= 0) return 0f;
            int n = features.BandCount;
            int start = group * n / groups;
            int end = (group + 1) * n / groups;
            if (end <= start) end = Math.Min(n, start + 1);
            float sum = 0f;
            int count = 0;
            for (int i = start; i < end && i < n; i++)
            {
                sum += features.Bands[i];
                count++;
            }

            return count == 0 ? 0f : sum / count;
        }

        /// <summary>Mean level of the bands in the slice [from, to) of the spectrum (0..1).</summary>
        public static float Range(AudioFeatures features, float from, float to)
        {
            int n = features.BandCount;
            if (n <= 0) return 0f;
            int a = Math.Min(n - 1, (int)(CoreMath.Clamp01(from) * n));
            int b = Math.Max(a + 1, Math.Min(n, (int)(CoreMath.Clamp01(to) * n + 0.999f)));
            float sum = 0f;
            for (int i = a; i < b; i++) sum += features.Bands[i];
            return sum / (b - a);
        }

        /// <summary>True when any band in the slice [from, to) of the spectrum had an onset this frame.</summary>
        public static bool Struck(AudioFeatures features, float from, float to)
        {
            int n = features.BandCount;
            int a = (int)(CoreMath.Clamp01(from) * n);
            int b = Math.Min(n, (int)(CoreMath.Clamp01(to) * n));
            for (int i = a; i < b; i++)
            {
                if (features.BandBeats[i]) return true;
            }

            return false;
        }

        /// <summary>
        /// Where a hand touches a creature that lives on a floor. A fingertip is where it is. A flat screen's
        /// pointer lies on a plane facing a camera that looks down on the floor, so its height above the
        /// framing centre is read as depth: pointing higher on the screen reaches farther back.
        /// </summary>
        public static void OnFloor(CreatureHand hand, float centreY, float reach, out float x, out float z)
        {
            x = hand.X;
            z = hand.Z;
            if (!hand.Direct) z = CoreMath.Clamp(z + 1.8f * (hand.Y - centreY), -reach, reach);
        }

        public static void Normalize(ref float x, ref float y, ref float z)
        {
            float m = (float)Math.Sqrt(x * x + y * y + z * z);
            if (m < 1e-5f)
            {
                x = 0f;
                y = 1f;
                z = 0f;
                return;
            }

            x /= m;
            y /= m;
            z /= m;
        }
    }

    /// <summary>
    /// A round meadow of light on its own floor. Rings of blades follow rings of the spectrum (bass in the
    /// middle, treble at the rim), each kick rolls a wave outward that bows the grass and flashes the tips,
    /// and a hand parts it. XrFilamentMeadow poses the blades; <see cref="BladePoint"/> is the same formula.
    /// </summary>
    public sealed class FilamentMeadowSim
    {
        public const int Filaments = 1500;
        public const int Segments = 7;
        public const int Stalks = XrDeviceBudget.MeadowStalks;
        public const int Zones = 16;
        public const int Waves = 4;
        public const float Floor = -1.3f;
        public const float CentreY = -0.95f;
        public const float MaxHeight = 0.85f;
        public const float PartRadius = 0.5f;

        public readonly float Radius;
        public readonly float Clearing;
        public readonly float HeightScale;
        public float WaveSpeed = 1.9f;

        /// <summary>Read a screen pointer's height as depth. Off in the grove, where the viewer stands inside.</summary>
        public bool ScreenPointerDepth = true;

        /// <summary>Fill <see cref="Points"/> for previews; the Unity visual poses the blades on the GPU.</summary>
        public bool FillPoints = true;

        public readonly float[] Points = new float[Filaments * Segments * 3];
        public readonly float[] StalkPoints = new float[Stalks * Segments * 3];
        public readonly float[] Levels = new float[Filaments];

        internal readonly float[] RootX = new float[Filaments];
        internal readonly float[] RootZ = new float[Filaments];
        internal readonly float[] Tall = new float[Filaments];
        internal readonly float[] LeanX = new float[Filaments];
        internal readonly float[] LeanZ = new float[Filaments];
        internal readonly float[] Seed = new float[Filaments];
        internal readonly int[] Zone = new int[Filaments];
        internal readonly float[] PodAngle = new float[Stalks];
        internal readonly float[] PodRing = new float[Stalks];
        internal readonly float[] PodRise = new float[Stalks];
        internal readonly float[] PodSize = new float[Stalks];

        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public readonly TonandiUniform[] Uniforms;

        readonly TonandiUniform _clock = new TonandiUniform("_Clock");
        readonly TonandiUniform _audio = new TonandiUniform("_Audio");
        readonly TonandiUniform _shape = new TonandiUniform("_Shape");
        readonly TonandiUniform _zone = new TonandiUniform("_Zone", Zones / 4);
        readonly TonandiUniform _wave = new TonandiUniform("_Wave", Waves);
        readonly TonandiUniform _hand = new TonandiUniform("_Hand", 2);
        readonly TonandiUniform _pod = new TonandiUniform("_Pod", Stalks);

        readonly TonandiEvents _waves = new TonandiEvents(Waves);
        float _time, _wind, _flutter, _twinkle, _sinceWave, _bass, _mid;

        public FilamentMeadowSim() : this(1.35f, 0f, 1f)
        {
        }

        public FilamentMeadowSim(float radius, float clearing, float heightScale)
        {
            Radius = radius;
            Clearing = clearing;
            HeightScale = heightScale;
            Uniforms = new[] { _clock, _audio, _shape, _zone, _wave, _hand, _pod };
            float inner = clearing / radius;
            for (int i = 0; i < Filaments; i++)
            {
                // A sunflower spiral spreads the roots evenly; the jitter keeps it from reading as a pattern.
                float u = (i + 0.5f) / Filaments;
                float r = radius * Sqrt(inner * inner + u * (1f - inner * inner));
                float a = i * Golden + (Hash(i * 7 + 1) - 0.5f) * 0.6f;
                RootX[i] = Cos(a) * r + (Hash(i * 7 + 2) - 0.5f) * 0.06f;
                RootZ[i] = Sin(a) * r + (Hash(i * 7 + 3) - 0.5f) * 0.06f;
                float rn = CoreMath.Clamp01(r / radius);
                Tall[i] = CoreMath.Lerp(0.56f, 0.28f, rn) * (0.7f + 0.6f * Hash(i * 7 + 4)) * heightScale;
                LeanX[i] = (Hash(i * 7 + 5) - 0.5f) * 0.28f + Cos(a) * 0.16f * rn;
                LeanZ[i] = (Hash(i * 7 + 6) - 0.5f) * 0.28f + Sin(a) * 0.16f * rn;
                Seed[i] = Hash(i * 7 + 7);
                Zone[i] = Math.Min(Zones - 1, (int)(rn * Zones));
            }

            for (int s = 0; s < Stalks; s++)
            {
                PodAngle[s] = s * Golden + 0.6f;
                float ring = radius * (0.26f + 0.27f * (s % 3) + 0.12f * Hash(500 + s));
                PodRing[s] = Math.Max(ring, clearing + 0.4f);
                PodRise[s] = (0.56f + 0.34f * Hash(600 + s)) * heightScale;
                PodSize[s] = 0.032f + 0.032f * Hash(700 + s);
            }
        }

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _time = Wrap(_time + dt);
            _wind = Wrap(_wind + dt * (0.7f + 1.6f * features.Bass));
            _flutter = Wrap(_flutter + dt * (5f + 4f * features.Mid));
            _bass = features.Bass;
            _mid = features.Mid;
            if (features.TrebleBeat) _twinkle = (_twinkle + 1f) % 64f;

            for (int z = 0; z < Zones; z++)
            {
                float level = CreatureHands.Range(features, z / (float)Zones, (z + 1) / (float)Zones);
                if (features.Silent) level = Math.Max(level, 0.2f + 0.12f * Sin(_time * 0.9f - z * 0.45f));
                _zone.Pack(z, level);
            }

            _waves.Advance(dt);
            _sinceWave += dt;
            if (features.Beat)
            {
                _waves.Add(0.55f + 0.45f * CoreMath.Clamp01(features.BeatStrength));
                _sinceWave = 0f;
            }
            else if (features.Silent && _sinceWave > 3.8f)
            {
                _waves.Add(0.32f);
                _sinceWave = 0f;
            }

            SetHand(0, primary);
            SetHand(1, secondary);
            PosePods(features);

            float height = 0f;
            float push = 0f;
            bool handled = primary.Active || secondary.Active;
            for (int i = 0; i < Filaments; i++)
            {
                height += HeightOf(i, 0f);
                Levels[i] = _zone.Values[Zone[i]];
                if (!handled) continue;
                PushAt(RootX[i], RootZ[i], out float px, out float pz, out _);
                float m = px * px + pz * pz;
                if (m > push) push = m;
            }

            SpectrumResponse = height / Filaments;
            HandResponse = Sqrt(push);

            _clock.Set(_time, _wind, _flutter, _twinkle);
            _audio.Set(features.Bass, features.Mid, features.Treble, features.TrebleHit);
            _shape.Set(Floor, Radius, MaxHeight, WaveSpeed);
            _waves.Write(_wave);

            if (!FillPoints) return;
            for (int i = 0; i < Filaments; i++)
            {
                for (int s = 0; s < Segments; s++)
                {
                    int o = (i * Segments + s) * 3;
                    BladePoint(i, s / (float)(Segments - 1), out Points[o], out Points[o + 1], out Points[o + 2]);
                }
            }
        }

        /// <summary>A point of blade <paramref name="i"/> at 0..1 from root to tip, as the shader poses it.</summary>
        public void BladePoint(int i, float t, out float x, out float y, out float z)
        {
            float rx = RootX[i];
            float rz = RootZ[i];
            float r = Sqrt(rx * rx + rz * rz);
            float crest = Crest(r);
            PushAt(rx, rz, out float px, out float pz, out float touched);
            float h = HeightOf(i, crest) * (1f - 0.6f * touched);
            float seed = Seed[i];
            float gust = Sin(_wind * 1.3f - 1.7f * rx - 0.6f * rz) + 0.5f * Sin(_wind * 2.3f + 2.9f * rz - 0.4f * rx + 6f * seed);
            float sway = (0.025f + 0.07f * _bass) * gust;
            float flutter = (0.006f + 0.045f * _mid) * Sin(_flutter + seed * 40f);
            float bx = LeanX[i] * h + 0.8f * sway + 0.3f * flutter;
            float bz = LeanZ[i] * h + 0.45f * sway + flutter;
            if (r > 1e-3f)
            {
                bx += rx / r * crest * 0.17f;
                bz += rz / r * crest * 0.17f;
            }

            bx += px;
            bz += pz;
            float bend = Sqrt(bx * bx + bz * bz);
            float most = 0.85f * h;
            if (bend > most)
            {
                bx *= most / bend;
                bz *= most / bend;
                bend = most;
            }

            float rise = Sqrt(Math.Max(h * h - bend * bend, 0.16f * h * h));
            x = rx + bx * t * t;
            y = Floor + rise * t * (1.15f - 0.15f * t);
            z = rz + bz * t * t;
        }

        float HeightOf(int i, float crest)
        {
            return Math.Min(MaxHeight, Tall[i] * (0.38f + 0.95f * _zone.Values[Zone[i]]) * (1f + 0.28f * crest));
        }

        /// <summary>Strength of the kick wave passing radius <paramref name="r"/> right now.</summary>
        float Crest(float r)
        {
            float crest = 0f;
            for (int k = 0; k < Waves; k++)
            {
                float strength = _waves.Strength[k];
                if (strength <= 0f) continue;
                float age = _waves.Age[k];
                float d = (r - age * WaveSpeed) / 0.14f;
                crest = Math.Max(crest, Exp(-d * d) * strength * Exp(-age * 0.5f));
            }

            return crest;
        }

        void SetHand(int slot, CreatureHand hand)
        {
            if (!hand.Active)
            {
                _hand.Set(slot, 0f, 0f, 0f, 0f);
                return;
            }

            float x = hand.X;
            float z = hand.Z;
            if (ScreenPointerDepth) CreatureHands.OnFloor(hand, CentreY, Radius - 0.1f, out x, out z);
            float reachable = hand.Direct && hand.Y > Floor + MaxHeight + 0.35f ? 0f : 1f;
            float push = 0.3f * CreatureHands.Weight(hand) * (hand.Pinching ? 1.25f : 1f) * reachable;
            _hand.Set(slot, x, z, push, 0f);
        }

        /// <summary>How the hands move a root: the outward push, and how directly it is under a hand (0..1).</summary>
        void PushAt(float rx, float rz, out float px, out float pz, out float touched)
        {
            px = 0f;
            pz = 0f;
            touched = 0f;
            for (int h = 0; h < 2; h++)
            {
                float strength = _hand.Values[h * 4 + 2];
                if (strength <= 0f) continue;
                float dx = rx - _hand.Values[h * 4];
                float dz = rz - _hand.Values[h * 4 + 1];
                float d = Sqrt(dx * dx + dz * dz);
                if (d >= PartRadius) continue;
                float fall = 1f - d / PartRadius;
                touched = Math.Max(touched, fall * fall);
                float mag = fall * fall * strength / Math.Max(d, 1e-4f);
                px += dx * mag;
                pz += dz * mag;
            }
        }

        void PosePods(AudioFeatures features)
        {
            for (int s = 0; s < Stalks; s++)
            {
                float a = PodAngle[s];
                float r = PodRing[s];
                float rootX = Cos(a) * r;
                float rootZ = Sin(a) * r;
                float sway = (0.02f + 0.06f * features.Bass) * Sin(_wind * 1.3f - 1.7f * rootX - 0.6f * rootZ);
                PushAt(rootX, rootZ, out float px, out float pz, out _);
                float x = rootX + sway + px * 0.7f;
                float z = rootZ + sway * 0.5f + pz * 0.7f;
                float y = Floor + PodRise[s] + 0.03f * Sin(_time * (s % 2 == 0 ? 1.1f : 0.8f) + s * 1.7f);
                float from = 0.2f + 0.6f * s / Stalks;
                float swell = 1f + 0.35f * CreatureHands.Range(features, from, from + 0.08f) + 0.35f * features.MidHit;
                _pod.Set(s, x, y, z, swell);

                float midY = Floor + (y - Floor) * 0.8f;
                for (int p = 0; p < Segments; p++)
                {
                    float t = p / (float)(Segments - 1);
                    float u = 1f - t;
                    int o = (s * Segments + p) * 3;
                    StalkPoints[o] = u * u * rootX * 0.92f + 2f * u * t * rootX + t * t * x;
                    StalkPoints[o + 1] = u * u * Floor + 2f * u * t * midY + t * t * y;
                    StalkPoints[o + 2] = u * u * rootZ * 0.92f + 2f * u * t * rootZ + t * t * z;
                }
            }
        }
    }

    /// <summary>
    /// A crimson sea fan grown once from its root. Mids open the five limbs, bass sways and thickens them,
    /// every kick sends a pulse of light up the wood to the polyps, and the whole fan leans to a hand.
    /// XrCrimsonBranch applies the same posing as <see cref="Animate"/>.
    /// </summary>
    public sealed class CrimsonBranchSim
    {
        public const int Primaries = 5;
        const int PerLimb = 22;
        public const int Bones = 1 + Primaries * PerLimb;
        public const int Joints = Bones + 1;
        public const int RingPoints = 40;
        public const int Seeds = 4;
        public const int Pulses = 4;
        public const float Floor = XrDeviceBudget.BranchRootY;
        public const float TrunkTop = Floor + 0.18f;
        /// <summary>Path length per second of a kick's packet of light. XrCrimsonBranch.Pulse must match.</summary>
        public const float PulseSpeed = 3.2f;
        public const float BendRadius = 0.9f;

        public readonly float[] BoneLines = new float[Bones * 2 * 3];
        public readonly float[] Ring = new float[RingPoints * 3];

        /// <summary>Fill <see cref="BoneLines"/> for previews; the Unity visual poses the bones on the GPU.</summary>
        public bool FillPoints = true;
        public readonly float[] SeedPos = new float[Seeds * 3];
        public readonly float[] JointsPos = new float[Joints * 3];

        // The grown shape: each bone is a Bezier curve from A past B to C.
        internal readonly float[] A = new float[Bones * 3];
        internal readonly float[] B = new float[Bones * 3];
        internal readonly float[] C = new float[Bones * 3];
        internal readonly float[] Radius0 = new float[Bones];
        internal readonly float[] Radius1 = new float[Bones];
        internal readonly float[] Path0 = new float[Bones];
        internal readonly float[] Path1 = new float[Bones];
        internal readonly int[] Limb = new int[Bones];
        internal readonly int[] Level = new int[Bones];

        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public float RingRadius { get; private set; }
        public float SeedSpin { get; private set; }
        public readonly TonandiUniform[] Uniforms;

        readonly TonandiUniform _clock = new TonandiUniform("_Clock");
        readonly TonandiUniform _audio = new TonandiUniform("_Audio");
        readonly TonandiUniform _shape = new TonandiUniform("_Shape");
        readonly TonandiUniform _limb = new TonandiUniform("_Limb", Primaries);
        readonly TonandiUniform _pulse = new TonandiUniform("_Pulse", Pulses);
        readonly TonandiUniform _hand = new TonandiUniform("_Hand", 2);
        readonly TonandiUniform _seed = new TonandiUniform("_Seed", Seeds);

        static readonly float[] LimbLean = { -1.08f, -0.55f, 0.05f, 0.6f, 1.1f };
        static readonly float[] LimbDepth = { 0.2f, -0.24f, 0.06f, 0.26f, -0.14f };
        static readonly float[] LimbLength = { 0.40f, 0.48f, 0.52f, 0.46f, 0.38f };

        readonly TonandiEvents _pulses = new TonandiEvents(Pulses);
        float _time, _sway, _flicker, _sincePulse, _bass, _mid;
        int _grown;

        public CrimsonBranchSim()
        {
            Uniforms = new[] { _clock, _audio, _shape, _limb, _pulse, _hand, _seed };
            Add(-1, 0, 0f, Floor, 0f, 0.015f, Floor + 0.09f, 0f, 0f, TrunkTop, 0f, 0f, 0.18f);
            for (int p = 0; p < Primaries; p++)
            {
                float dx = Sin(LimbLean[p]);
                float dy = Cos(LimbLean[p]);
                float dz = LimbDepth[p];
                CreatureHands.Normalize(ref dx, ref dy, ref dz);
                Grow(p, 1, 0f, TrunkTop, 0f, dx, dy, dz, LimbLength[p], 0.18f, p * 97 + 11);
            }

            for (int i = 0; i < Primaries; i++) _limb.Set(i, 1f, 1f, 0f, 0f);
        }

        void Add(int limb, int level, float ax, float ay, float az, float bx, float by, float bz,
            float cx, float cy, float cz, float path0, float path1)
        {
            int i = _grown++;
            A[i * 3] = ax; A[i * 3 + 1] = ay; A[i * 3 + 2] = az;
            B[i * 3] = bx; B[i * 3 + 1] = by; B[i * 3 + 2] = bz;
            C[i * 3] = cx; C[i * 3 + 1] = cy; C[i * 3 + 2] = cz;
            Limb[i] = limb;
            Level[i] = level;
            Path0[i] = path0;
            Path1[i] = path1;
            Radius0[i] = level == 0 ? 0.048f : level == 1 ? 0.034f : level == 2 ? 0.021f : level == 3 ? 0.0135f : 0.0085f;
            Radius1[i] = level == 0 ? 0.038f : level == 1 ? 0.023f : level == 2 ? 0.015f : level == 3 ? 0.0095f : 0.0048f;
        }

        void Grow(int limb, int level, float sx, float sy, float sz, float dx, float dy, float dz, float length, float path, int seed)
        {
            // Every shoot turns upward toward its end, as things that grow toward light do.
            float ex = dx, ey = dy + 0.5f, ez = dz;
            CreatureHands.Normalize(ref ex, ref ey, ref ez);
            float bx = sx + dx * length * 0.5f, by = sy + dy * length * 0.5f, bz = sz + dz * length * 0.5f;
            float cx = bx + ex * length * 0.5f, cy = by + ey * length * 0.5f, cz = bz + ez * length * 0.5f;
            int bone = _grown;
            Add(limb, level, sx, sy, sz, bx, by, bz, cx, cy, cz, path, path + length);
            if (level >= 4) return;

            int children = level == 1 ? 3 : 2;
            for (int k = 0; k < children; k++)
            {
                float u = level == 1 ? (k == 0 ? 0.42f : k == 1 ? 0.72f : 1f) : (k == 0 ? 0.55f : 1f);
                Bezier(A, B, C, bone, u, out float px, out float py, out float pz, out float tx, out float ty, out float tz);
                CreatureHands.Normalize(ref tx, ref ty, ref tz);
                float h = Hash(seed * 31 + k * 7 + 1);
                float side = ((k + level + limb) & 1) == 0 ? 1f : -1f;
                // Side shoots leave at a wide angle; the leading shoot carries on, kinked the other way.
                float angle = u < 0.99f ? side * (0.72f + 0.35f * h) : -side * (0.2f + 0.28f * h);
                float c = Cos(angle), s = Sin(angle);
                float nx = tx * c - ty * s;
                float ny = Math.Max(tx * s + ty * c, -0.05f);
                float nz = tz * 0.5f + (Hash(seed * 31 + k * 7 + 2) - 0.5f) * 0.6f;
                CreatureHands.Normalize(ref nx, ref ny, ref nz);
                float shorter = length * (0.6f + 0.17f * Hash(seed * 31 + k * 7 + 3));
                Grow(limb, level + 1, px, py, pz, nx, ny, nz, shorter, path + u * length, seed * 5 + k + 3);
            }
        }

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _time = Wrap(_time + dt);
            _sway = Wrap(_sway + dt * (0.8f + 1.2f * features.Bass));
            _bass = features.Bass;
            _mid = features.Mid;
            if (features.TrebleBeat) _flicker = (_flicker + 1f) % 64f;

            float energy = features.Silent ? 0f : features.Energy;
            float reach = 0f;
            for (int p = 0; p < Primaries; p++)
            {
                float level = CreatureHands.Range(features, 0.1f + 0.16f * p, 0.26f + 0.16f * p);
                // A breakdown folds the fan in and a drop throws it wide; a snare flicks the limbs open for a moment.
                float scale = 0.80f + 0.42f * (0.45f * features.Mid + 0.20f * level + 0.35f * energy) + 0.04f * features.Pulse;
                float open = -Math.Sign(LimbLean[p]) * (0.42f * (features.Mid - 0.30f) + 0.12f * features.MidHit);
                if (p == 2) open *= 0.2f;
                _limb.Set(p, scale, Cos(open), Sin(open), level);
                reach += scale * 0.95f;
            }

            _pulses.Advance(dt);
            _sincePulse += dt;
            // At most three packets of light a second, whatever the detector lets through.
            if (features.Beat && _sincePulse > 0.34f)
            {
                _pulses.Add(0.55f + 0.45f * CoreMath.Clamp01(features.BeatStrength));
                _sincePulse = 0f;
            }
            else if (features.Silent && _sincePulse > 3.2f)
            {
                _pulses.Add(0.35f);
                _sincePulse = 0f;
            }

            RingRadius = 0.42f * (1f + features.Pulse * 0.28f + (features.Beat ? 0.12f : 0f));
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i / (float)RingPoints * Tau;
                Ring[i * 3] = Cos(a) * RingRadius;
                Ring[i * 3 + 1] = Floor + 0.01f;
                Ring[i * 3 + 2] = Sin(a) * RingRadius;
            }

            SeedSpin = Wrap(SeedSpin + dt * (0.3f + 0.9f * features.Treble));
            float orbit = 0.62f + 0.25f * features.Treble;
            for (int i = 0; i < Seeds; i++)
            {
                float a = SeedSpin + i * 1.5708f;
                SeedPos[i * 3] = Cos(a) * orbit;
                SeedPos[i * 3 + 1] = Floor + 0.5f + 0.25f * i + Sin(_time * 0.9f + i) * 0.08f;
                SeedPos[i * 3 + 2] = Sin(a) * orbit * 0.6f;
                _seed.Set(i, SeedPos[i * 3], SeedPos[i * 3 + 1], SeedPos[i * 3 + 2], features.Treble);
            }

            SetHand(0, primary);
            SetHand(1, secondary);
            PoseJoints(primary, secondary);
            SpectrumResponse = reach / Primaries;

            _clock.Set(_time, _sway, _flicker, features.BassHit);
            _audio.Set(features.Bass, features.Mid, features.Treble, features.TrebleHit);
            _shape.Set(Floor, TrunkTop, RingRadius, energy);
            _pulses.Write(_pulse);
        }

        /// <summary>Moves a rest-shape point of limb <paramref name="limb"/> into this frame's pose.</summary>
        public void Animate(ref float x, ref float y, ref float z, int limb, float path)
        {
            if (limb >= 0)
            {
                float scale = _limb.Values[limb * 4];
                float c = _limb.Values[limb * 4 + 1];
                float s = _limb.Values[limb * 4 + 2];
                float dx = x;
                float dy = y - TrunkTop;
                x = (dx * c - dy * s) * scale;
                y = TrunkTop + (dx * s + dy * c) * scale;
                z *= scale;
            }

            float h = CoreMath.Clamp01((y - Floor) / 1.4f);
            float bend = h * Sqrt(h);
            x += bend * (0.014f + 0.03f * _bass) * Sin(_sway + y * 2.4f + limb * 1.3f);
            z += bend * (0.012f + 0.025f * _mid) * Sin(_sway * 0.8f + x * 3f + limb * 2.1f);

            float flex = CoreMath.Clamp01(path / 0.9f);
            for (int i = 0; i < 2; i++)
            {
                float weight = _hand.Values[i * 4 + 3];
                if (weight <= 0f) continue;
                float hx = _hand.Values[i * 4] - x;
                float hy = _hand.Values[i * 4 + 1] - y;
                float hz = _hand.Values[i * 4 + 2] - z;
                float d = Sqrt(hx * hx + hy * hy + hz * hz);
                if (d >= BendRadius) continue;
                float fall = 1f - d / BendRadius;
                float k = fall * fall * weight * flex * 0.45f;
                x += hx * k;
                y += hy * k;
                z += hz * k;
            }
        }

        void SetHand(int slot, CreatureHand hand)
        {
            if (hand.Active) _hand.Set(slot, hand.X, hand.Y, hand.Z, CreatureHands.Weight(hand));
            else _hand.Set(slot, 0f, 0f, 0f, 0f);
        }

        void PoseJoints(CreatureHand primary, CreatureHand secondary)
        {
            JointsPos[0] = 0f;
            JointsPos[1] = Floor;
            JointsPos[2] = 0f;
            float pull = 0f;
            for (int i = 0; i < Bones; i++)
            {
                float x = C[i * 3], y = C[i * 3 + 1], z = C[i * 3 + 2];
                Animate(ref x, ref y, ref z, Limb[i], Path1[i]);
                int j = (i + 1) * 3;
                JointsPos[j] = x;
                JointsPos[j + 1] = y;
                JointsPos[j + 2] = z;

                if (FillPoints)
                {
                    float sx = A[i * 3], sy = A[i * 3 + 1], sz = A[i * 3 + 2];
                    Animate(ref sx, ref sy, ref sz, Limb[i], Path0[i]);
                    int o = i * 6;
                    BoneLines[o] = sx;
                    BoneLines[o + 1] = sy;
                    BoneLines[o + 2] = sz;
                    BoneLines[o + 3] = x;
                    BoneLines[o + 4] = y;
                    BoneLines[o + 5] = z;
                }

                CreatureHand hand = CreatureHands.Nearest(primary, secondary, x, y, z);
                if (!hand.Active) continue;
                float d = Sqrt(CreatureHands.Dist2(hand, x, y, z));
                if (d >= XrDeviceBudget.BranchHandRadius) continue;
                float fall = 1f - d / XrDeviceBudget.BranchHandRadius;
                pull = Math.Max(pull, fall * fall * CreatureHands.Weight(hand));
            }

            HandResponse = pull;
        }
    }

    /// <summary>
    /// Four jellyfish, each the voice of a quarter of the spectrum with its own hits: a hit snaps the bell
    /// shut, kicks the animal upward and sends the jolt and a ripple of light down its tendrils. The nearest
    /// one reaches for a hand. XrTendrilQuartet draws them with the formulas of <see cref="TendrilPoint"/>.
    /// </summary>
    public sealed class TendrilQuartetSim
    {
        public const int Creatures = 4;
        public const int Marginal = 24;
        public const int Oral = 8;
        public const int Tendrils = Marginal + Oral;
        public const int Segments = 22;
        public const float HandRadius = 0.9f;

        // A pod, not a row: the big bass animal sits left at mid depth, the pink one swims high and far behind, the
        // violet one comes nearest (so it reads against the violet backdrop) and the small treble one hangs
        // to the right. Smaller z is nearer the viewer, who looks along +z.
        public static readonly float[] CenterX = { -0.76f, -0.08f, 0.30f, 0.86f };
        public static readonly float[] CenterY = { 0.06f, 0.50f, 0.04f, 0.34f };
        public static readonly float[] CenterZ = { -0.05f, 0.42f, -0.42f, -0.18f };
        public static readonly float[] BellRadius = { 0.27f, 0.23f, 0.215f, 0.19f };
        static readonly float[] LengthScale = { 1f, 1f, 0.86f, 0.95f };
        static readonly float[] Tilt = { 0.38f, 0.34f, 0.28f, 0.34f };
        static readonly float[] Roll = { 0.17f, -0.07f, 0.08f, -0.18f };

        public readonly float[] Points = new float[Creatures * Tendrils * Segments * 3];
        public readonly float[] Core = new float[Creatures * 3];
        public readonly float[] GroupEnergy = new float[Creatures];
        public bool FillPoints = true;
        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public readonly TonandiUniform[] Uniforms;

        // Per tendril, read by the mesh builder and repeated by the shader. Marginal tendrils grow in clumps of four
        // that pull together toward a shared axis (Pull is that angle, to be eased in along the tendril); a few
        // are long feeders; Curl is how far a tendril winds as it falls.
        public readonly float[] Angle = new float[Creatures * Tendrils];
        public readonly float[] Seed = new float[Creatures * Tendrils];
        public readonly float[] Reach = new float[Creatures * Tendrils];
        public readonly float[] Pull = new float[Creatures * Tendrils];
        public readonly float[] Curl = new float[Creatures * Tendrils];

        readonly TonandiUniform _clock = new TonandiUniform("_Clock");
        readonly TonandiUniform _audio = new TonandiUniform("_Audio");
        readonly TonandiUniform _jelly = new TonandiUniform("_Jelly", Creatures);
        readonly TonandiUniform _beat = new TonandiUniform("_Beat", Creatures);
        readonly TonandiUniform _orient = new TonandiUniform("_Orient", Creatures);
        readonly TonandiUniform _pull = new TonandiUniform("_Pull", Creatures);
        readonly TonandiUniform _mood = new TonandiUniform("_Mood", Creatures);

        readonly float[] _hitAge = { 9f, 9f, 9f, 9f };
        readonly float[] _hitStrength = new float[Creatures];
        readonly float[] _peak = new float[Creatures];
        readonly BeatDetector[] _voice = new BeatDetector[Creatures];
        readonly float[] _phase = { 0f, 1.7f, 3.4f, 5.1f };
        readonly float[] _grip = new float[Creatures];
        float _time, _mid;

        public TendrilQuartetSim()
        {
            Uniforms = new[] { _clock, _audio, _jelly, _beat, _orient, _pull, _mood };
            for (int c = 0; c < Creatures; c++)
            {
                _orient.Set(c, Cos(Tilt[c]), Sin(Tilt[c]), Cos(Roll[c]), Sin(Roll[c]));
                _voice[c] = new BeatDetector { Threshold = 1.3f, MinIntervalSeconds = 0.4f, HistorySeconds = 2f };
                for (int t = 0; t < Tendrils; t++)
                {
                    int i = c * Tendrils + t;
                    int n = t < Marginal ? Marginal : Oral;
                    int k = t < Marginal ? t : t - Marginal;
                    float angle = (k + (t < Marginal ? 0.5f : 0.2f)) / n * Tau + c * 0.4f;
                    float own = Hash(i * 13 + 5);
                    Angle[i] = angle;
                    if (t >= Marginal)
                    {
                        Seed[i] = own;
                        Reach[i] = 0.82f + 0.36f * Hash(i * 13 + 9);
                        Pull[i] = 0f;
                        Curl[i] = 0.035f;
                        continue;
                    }

                    // Six clumps of four around the margin. A clump shares a swaying phase, a length and an axis;
                    // its middle strands may be feeders, half as long again.
                    int clump = k / 4;
                    int member = k % 4;
                    float axis = (clump * 4 + 2f) / Marginal * Tau + c * 0.4f;
                    float feeder = member == 1 && Hash(c * 17 + clump * 3 + 2) > 0.58f ? 1f : 0f;
                    Pull[i] = (axis - angle) * 0.62f;
                    float shared = Hash(c * 31 + clump * 7 + 3) + 0.07f * own;
                    Seed[i] = shared - (float)Math.Floor(shared);
                    Reach[i] = Math.Min(1.5f, (0.66f + 0.42f * Hash(c * 29 + clump * 5 + 1)) * (0.88f + 0.24f * Hash(i * 13 + 9))
                        * (1f + 0.32f * feeder));
                    Curl[i] = 0.012f + 0.05f * feeder;
                }
            }
        }

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _time = Wrap(_time + dt);
            _mid = features.Mid;
            float lengthSum = 0f;
            float reaching = 0f;

            for (int c = 0; c < Creatures; c++)
            {
                float energy = CreatureHands.BandGroup(features, c, Creatures);
                float shaped = c == 0 ? energy * 0.7f + features.Bass * 0.3f
                    : c == 3 ? energy * 0.7f + features.Treble * 0.3f
                    : energy * 0.75f + features.Mid * 0.25f;
                GroupEnergy[c] = shaped;
                // Each quarter is measured against its own recent peak, so a quiet top end still lives.
                _peak[c] = Math.Max(0.35f, Math.Max(shaped, _peak[c] * Exp(-dt * 0.2f)));
                float level = shaped / _peak[c];
                float length = (0.36f + 0.52f * level) * LengthScale[c];
                lengthSum += length;

                _hitAge[c] += dt;
                // Each voice listens for its own onsets: how many bands of its quarter flag at once, plus the
                // analyser's kick, mid and treble hits, set against what that voice did over the last two seconds.
                // On a dense track it follows its part instead of sitting on the refractory period.
                float onsets = QuarterFlags(features, c) + (c == 0 && features.Beat ? 6f : 0f)
                    + (c == 1 && features.MidBeat ? 3f : 0f) + (c == 3 && features.TrebleBeat ? 3f : 0f);
                bool struck = _voice[c].Update(features.Silent ? 0f : onsets, dt, out float punch);
                if (struck && !features.Silent && _hitAge[c] > 0.4f)
                {
                    _hitAge[c] = 0f;
                    _hitStrength[c] = 0.5f + 0.5f * CoreMath.Clamp01(0.6f * level + 0.4f * punch);
                }

                _phase[c] = Wrap(_phase[c] + dt * (1.7f + 1.6f * level));

                float bob = 0.035f * Sin(_time * 0.7f + c * 1.9f);
                float cx = CenterX[c], cy = CenterY[c] + bob, cz = CenterZ[c];
                Core[c * 3] = cx;
                Core[c * 3 + 1] = cy;
                Core[c * 3 + 2] = cz;

                CreatureHand hand = CreatureHands.Nearest(primary, secondary, cx, CenterY[c], cz);
                float grip = 0f;
                if (hand.Active)
                {
                    float d = Sqrt(CreatureHands.Dist2(hand, cx, CenterY[c], cz));
                    if (d < HandRadius)
                    {
                        float fall = 1f - d / HandRadius;
                        grip = fall * fall * 0.85f * CreatureHands.Weight(hand);
                    }
                }

                reaching = Math.Max(reaching, grip);
                _grip[c] = Follow(_grip[c], grip, dt, 0.15f);
                if (hand.Active) _pull.Set(c, hand.X, hand.Y, hand.Z, _grip[c]);
                else _pull.Set(c, _pull.Values[c * 4], _pull.Values[c * 4 + 1], _pull.Values[c * 4 + 2], _grip[c]);

                _jelly.Set(c, cx, cy, cz, BellRadius[c]);
                _beat.Set(c, _hitAge[c], _hitStrength[c], length, _phase[c]);
                _mood.Set(c, level, shaped, 0f, 0f);
            }

            SpectrumResponse = lengthSum / Creatures;
            HandResponse = reaching;
            _clock.Set(_time, 0f, 0f, 0f);
            _audio.Set(features.Bass, features.Mid, features.Treble, features.TrebleHit);

            if (!FillPoints) return;
            for (int c = 0; c < Creatures; c++)
            {
                for (int t = 0; t < Tendrils; t++)
                {
                    for (int s = 0; s < Segments; s++)
                    {
                        int o = ((c * Tendrils + t) * Segments + s) * 3;
                        TendrilPoint(c, t, s / (float)(Segments - 1), out Points[o], out Points[o + 1], out Points[o + 2]);
                    }
                }
            }
        }

        /// <summary>How many bands of a creature's quarter of the spectrum had an onset this frame.</summary>
        static int QuarterFlags(AudioFeatures features, int c)
        {
            int n = features.BandCount;
            int end = Math.Min(n, (c + 1) * n / Creatures);
            int flags = 0;
            for (int b = c * n / Creatures; b < end; b++)
            {
                if (features.BandBeats[b]) flags++;
            }

            return flags;
        }

        /// <summary>The upward jolt of a hit, <paramref name="age"/> seconds after it.</summary>
        public static float Jolt(float age, float strength)
        {
            if (age <= 0f) return 0f;
            float k = age / 0.2f;
            return strength * 0.13f * k * Exp(1f - k);
        }

        /// <summary>How far shut a bell is: the snap of a hit over a slow swimming rhythm.</summary>
        public static float Contraction(float age, float strength, float phase)
        {
            float hit = age <= 0f ? 0f : strength * (age < 0.09f ? Smooth(age / 0.09f) : Exp(-(age - 0.09f) / 0.28f));
            float swim = Math.Max(0f, Sin(phase));
            swim = 0.45f * swim * swim * swim;
            return hit + swim * (1f - hit);
        }

        /// <summary>A point of tendril <paramref name="t"/> of creature <paramref name="c"/>, 0..1 from the bell.</summary>
        public void TendrilPoint(int c, int t, float s, out float x, out float y, out float z)
        {
            int i = c * Tendrils + t;
            float age = _beat.Values[c * 4];
            float strength = _beat.Values[c * 4 + 1];
            float length = _beat.Values[c * 4 + 2] * Reach[i];
            float phase = _beat.Values[c * 4 + 3];
            float radius = BellRadius[c];
            float theta = Angle[i];
            float seed = Seed[i];
            float shut = Contraction(age - 0.32f * s, strength, phase - 1.8f * s);
            float amp = (0.06f + 0.07f * _mid) * s * Sqrt(Sqrt(s));
            float sway = Sin(phase * 1.7f - 5.2f * s + theta * 2f + seed * 6.3f) * amp
                + Curl[i] * s * s * Sin(s * 11f + seed * 30f + phase * 1.3f);
            float swing = Cos(phase * 1.2f - 3.9f * s + seed * 9f) * amp * 0.7f;
            float radial, side, lift;
            if (t < Marginal)
            {
                radial = radius * 0.99f * (1f - 0.22f * shut) * (1f - 0.35f * s) + swing + 0.12f * radius * Sin(s * 3.1416f);
                side = sway;
                lift = -length * s;
            }
            else
            {
                radial = radius * 0.17f * (1f - 0.4f * shut) + 0.05f * s + swing * 0.6f;
                side = sway * 0.6f + 0.016f * Sin(s * 26f + seed * 20f) * s;
                lift = 0.03f - length * 0.62f * s;
            }

            lift += Jolt(age - 0.35f * s, strength) - Jolt(age, strength);
            float swirl = theta + Pull[i] * Smooth(s);
            float ct = Cos(swirl), st = Sin(swirl);
            Place(c, ct * radial - st * side, lift, st * radial + ct * side, out x, out y, out z);
            y += Jolt(age, strength);

            float grip = _pull.Values[c * 4 + 3];
            if (grip <= 0f) return;
            float k = grip * s * Sqrt(s);
            x += (_pull.Values[c * 4] - x) * k;
            y += (_pull.Values[c * 4 + 1] - y) * k;
            z += (_pull.Values[c * 4 + 2] - z) * k;
        }

        /// <summary>From a jellyfish's own frame (apex up) to the stage: tipped away, fanned, and moved.</summary>
        void Place(int c, float lx, float ly, float lz, out float x, out float y, out float z)
        {
            float ct = _orient.Values[c * 4], st = _orient.Values[c * 4 + 1];
            float cr = _orient.Values[c * 4 + 2], sr = _orient.Values[c * 4 + 3];
            float ty = ly * ct - lz * st;
            float tz = ly * st + lz * ct;
            x = _jelly.Values[c * 4] + lx * cr - ty * sr;
            y = _jelly.Values[c * 4 + 1] + lx * sr + ty * cr;
            z = _jelly.Values[c * 4 + 2] + tz;
        }
    }

    /// <summary>
    /// Five lumens, one per register, flying their own paths and writing the music into trails: width and
    /// brightness are fixed at the moment a point is laid. A pinch takes the nearest lumen as a pen; the
    /// strokes break on release and fade over ten seconds. Kicks send a glint down every trail.
    /// The whole drawing is a small dynamic mesh written here.
    /// </summary>
    public sealed class LumenTrailSim
    {
        public const int Lumens = 5;
        /// <summary>Samples of every lumen's path kept in its trail: five and a half units of the path's parameter.</summary>
        public const int TrailPoints = 180;
        public const int Capacity = 480;
        public const int WispPoints = 12;
        public const int Sparks = 240;
        public const float StrokeLife = 10f;
        /// <summary>
        /// How far a path runs between two samples of a trail, in its own parameter. Samples are laid at equal steps
        /// along the path and not at equal steps of time, so a lumen that darts draws the same smooth curve, only
        /// faster, and a strip never has to span a long chord of a tight turn.
        /// </summary>
        const float TauStep = 0.03f;
        const float PenStep = 0.015f;

        /// <summary>
        /// Vertices of the drawing: trail strips (three at every sample: edge, middle, edge, all at the one point),
        /// stroke segments, lumen heads, sparks, beads.
        /// </summary>
        public const int TrailVertices = Lumens * (TrailPoints + 1) * 3;
        public const int StrokeVertices = Capacity * 4;
        public const int HeadVertices = Lumens * 2 * 4;
        public const int SparkVertices = Sparks * 4;
        /// <summary>
        /// Broad, soft glows laid along the newest part of every trail, written last: the light a lumen throws round
        /// itself as it flies, small and bright where it has just been and wide and faint further back.
        /// </summary>
        public const int Beads = 12;
        public const int BeadVertices = Lumens * Beads * 4;
        public const int Vertices = TrailVertices + StrokeVertices + HeadVertices + SparkVertices + BeadVertices;

        public readonly float[] Stroke = new float[Capacity * 3];
        public readonly float[] Wisp = new float[WispPoints * 3];

        /// <summary>
        /// Lowest then highest x, y and z of everything in the drawing as of the last tick: trails, strokes, heads
        /// and live sparks. It is the box a renderer has to cull by; the shader widens every point by its radius.
        /// </summary>
        public readonly float[] Extent = new float[6];

        /// <summary>
        /// Floats per vertex of <see cref="VertexBuffer"/>: the centre point (3), the tangent (3), then
        /// (half width, palette position, brightness, kind) (4), then the point before its own on the same strip (3).
        /// With the tangent (which runs from that point to the one after) the shader can see how sharply the strip
        /// turns and keep its glow inside the turn.
        /// </summary>
        public const int VertexFloats = 13;

        /// <summary>
        /// Every vertex of the drawing in the order the mesh streams them, so a consumer moves a run of them to the
        /// GPU in one copy.
        /// </summary>
        public readonly float[] VertexBuffer = new float[Vertices * VertexFloats];

        public int Count { get; private set; }
        /// <summary>Index into <see cref="Stroke"/> where the newest stroke begins.</summary>
        public int NewestStart { get; private set; }
        public float Width { get; private set; }
        public float ColorT { get; private set; }
        public float HeadX { get; private set; }
        public float HeadY { get; private set; }
        public float HeadZ { get; private set; }
        public bool Drawing => _pen >= 0;
        /// <summary>
        /// Whether the stroke vertices were written this tick. A drawing nobody is making is written once and
        /// then left alone, so a consumer need not read that block of <see cref="VertexBuffer"/> again.
        /// </summary>
        public bool StrokeChanged { get; private set; } = true;
        public float SpectrumResponse => Width;
        public float HandResponse => Count;
        public readonly TonandiUniform[] Uniforms;

        readonly TonandiUniform _clock = new TonandiUniform("_Clock");

        static readonly float[] Low = { 0f, 0.125f, 0.29f, 0.5f, 0.71f };
        static readonly float[] High = { 0.125f, 0.29f, 0.5f, 0.71f, 1f };
        static readonly float[] Pace = { 0.55f, 0.66f, 0.8f, 0.98f, 1.2f };
        static readonly float[] Girth = { 0.026f, 0.0206f, 0.0163f, 0.0131f, 0.0106f };
        /// <summary>
        /// How thick a ribbon is drawn against the girth of the lumen that draws it, at rest and at its loudest
        /// (0.6 to 1.35 of it). A broad strip cannot turn as tightly as a path does: where the turn is tighter
        /// than the strip is wide the quads fold into spikes, so the strips stay narrow and the glow carries the weight.
        /// </summary>
        const float RibbonGirth = 1.06f;
        static readonly float[] Tint = { 0.04f, 0.27f, 0.5f, 0.73f, 0.96f };
        // How bright a lumen's ribbon is with nothing playing in its range: the bass one carries the picture.
        static readonly float[] RestGlow = { 0.62f, 0.52f, 0.46f, 0.42f, 0.4f };
        // Each path is a slow sweep and a quicker wobble in every axis. The outer two lumens swing widest across;
        // the middle ones reach furthest in depth, so the drawing is a tangle of loops and not a flat sheet.
        static readonly float[] SweepX = { 0.74f, 0.46f, 0.66f, 0.46f, 0.74f };
        static readonly float[] WobbleX = { 0.22f, 0.16f, 0.2f, 0.16f, 0.22f };
        static readonly float[] SweepZ = { 0.28f, 0.4f, 0.34f, 0.4f, 0.28f };
        static readonly float[] WobbleZ = { 0.1f, 0.14f, 0.12f, 0.14f, 0.1f };
        const float SweepY = 0.44f, WobbleY = 0.15f;
        // The excursion a hit launches: how many can run at once on one path (a hit every 0.34 s at the fastest pace
        // is more than BumpSpan apart, so three is never short), how long each is, and how high, per lumen.
        const int Bumps = 3;
        const float BumpSpan = 1.1f;
        static readonly float[] BumpHeight = { 0.075f, 0.068f, 0.06f, 0.05f, 0.042f };
        // Where the glows sit on a trail, in samples back from the head, and how wide each lumen's are where they are
        // narrowest (the bass lumen throws the broadest light).
        static readonly int[] BeadLag = { 4, 10, 17, 25, 34, 44, 55, 67, 80, 94, 109, 125 };
        static readonly float[] BeadSize = { 0.15f, 0.13f, 0.115f, 0.1f, 0.088f };
        /// <summary>Fewest seconds between two glints, and between two bursts from one lumen.</summary>
        const float Gate = 0.34f;
        /// <summary>Seconds a glint takes to run from the head of a trail to its tail.</summary>
        const float GlintSpan = 1.1f;
        /// <summary>Smallest radius of a lumen's halo, so the treble ones do not shrink to a speck.</summary>
        const float HeadMin = 0.016f;
        /// <summary>The widest a ribbon's core may be, as a fraction of the radius of the bend it is in.</summary>
        const float BendLimit = 0.3f;
        /// <summary>How fast a ribbon may widen, per metre of path: faster than that and its quads flare into spikes.</summary>
        const float WidthSlope = 0.3f;

        /// <summary>
        /// How far the paths reach from the centre at their widest (the whole drawing breathes between 0.84 and
        /// 1.14 of its size, across excepted): for a box round the drawing and for framing.
        /// </summary>
        public const float ReachX = 1.1f, ReachY = 0.76f, ReachZ = 0.72f;

        // Width and brightness of a trail at each sample, thin and faint at the tail and full at the head.
        static readonly float[] WidthTaper = new float[TrailPoints + 1];
        static readonly float[] GlowTaper = new float[TrailPoints + 1];

        static LumenTrailSim()
        {
            for (int k = 0; k <= TrailPoints; k++)
            {
                float t = k / (float)TrailPoints;
                // The old end of a trail fades out as light: still some width, almost no brightness, and not a thread.
                WidthTaper[k] = 0.38f + 0.62f * Sqrt(t);
                GlowTaper[k] = 0.04f + 0.96f * (float)Math.Pow(t, 1.15);
            }
        }

        readonly float[] _trail = new float[Lumens * TrailPoints * 3];
        readonly float[] _trailWidth = new float[Lumens * TrailPoints];
        readonly float[] _trailGlow = new float[Lumens * TrailPoints];
        readonly float[] _head = new float[Lumens * 3];
        readonly float[] _away = new float[Lumens * 3];
        readonly float[] _path = new float[Lumens * 3];
        readonly float[] _tau = new float[Lumens];
        readonly float[] _envelope = new float[Lumens];
        readonly float[] _sinceBurst = new float[Lumens];
        readonly float[] _level = new float[Lumens];
        // Level and hit eased in over a few frames: a ribbon must not step in width.
        readonly float[] _body = new float[Lumens];
        // What the ribbons are written with: the register's level eased over a quarter second, so the width follows
        // the music's swell along the trail and not the flutter of one frame, plus the burst's own quick decay.
        readonly float[] _slow = new float[Lumens];
        readonly float[] _ribbon = new float[Lumens];
        // Samples still to lay unlit after a pen lets go, so no strip spans the jump back.
        readonly int[] _lifted = new int[Lumens];
        readonly float[] _strokeWidth = new float[Capacity];
        readonly float[] _strokeTint = new float[Capacity];
        readonly float[] _strokeBirth = new float[Capacity];
        readonly bool[] _strokeStart = new bool[Capacity];
        readonly float[] _spark = new float[Sparks * 3];
        readonly float[] _sparkVelocity = new float[Sparks * 3];
        readonly float[] _sparkLife = new float[Sparks];
        readonly float[] _sparkTint = new float[Sparks];
        // A dead spark and an empty drawing are written once, then skipped until something changes.
        readonly bool[] _sparkBlank = new bool[Sparks];
        readonly TonandiEvents _glints = new TonandiEvents(3);
        // The drawing breathes with each lumen's own register, slowly.
        readonly float[] _swell = new float[Lumens];
        readonly float[] _shed = new float[Lumens];
        // One trail laid out oldest first with the head last, so writing it needs no wrapping.
        readonly float[] _line = new float[(TrailPoints + 1) * 3];
        readonly float[] _lineWidth = new float[TrailPoints + 1];
        readonly float[] _lineGlow = new float[TrailPoints + 1];
        readonly float[] _gap = new float[TrailPoints + 1];
        readonly float[] _glintProfile = new float[TrailPoints + 1];
        readonly float[] _glintAt = new float[3];
        readonly float[] _glintStrength = new float[3];
        // Each bead: where it sits (3), how wide it is and how bright, written with the trail and drawn last.
        readonly float[] _bead = new float[Lumens * Beads * 5];
        readonly float[] _strokeExtent = new float[6];
        // Per lumen: where its newest (still moving) sample sits in its trail, and how far its path has run since the
        // last sample was laid. Each lumen lays samples at its own pace.
        readonly int[] _newest = new int[Lumens];
        readonly float[] _since = new float[Lumens];
        // What this tick moved each path by, and where it started, for laying samples between the two.
        readonly float[] _tauBefore = new float[Lumens];
        readonly float[] _advance = new float[Lumens];
        readonly float[] _breath = new float[Lumens];
        // The same two as they were before this tick: a tick that lays several samples (a slow frame) eases them
        // from one to the other across those samples, and the trail does not step.
        readonly float[] _breathBefore = new float[Lumens];
        readonly float[] _ribbonBefore = new float[Lumens];
        // How far each lumen swings across and in depth (0.84 to 1.04 of its path), eased over about a second from how
        // loud its register has been, and as it was before this tick (a tick that lays several samples eases between).
        readonly float[] _reach = new float[Lumens];
        readonly float[] _reachBefore = new float[Lumens];
        // Every hit launches an excursion: a smooth bump of the path, BumpSpan long in the path's own parameter (so a
        // slow lumen and a darting one draw the same gentle wave, never a kink), in a direction of its own.
        readonly float[] _bumpTau = new float[Lumens * Bumps];
        readonly float[] _bumpAmp = new float[Lumens * Bumps];
        readonly float[] _bumpDir = new float[Lumens * Bumps * 3];
        readonly int[] _nextBump = new int[Lumens];
        float _time, _sinceGlint = 10f, _energy;
        int _pen = -1, _nextSpark, _random;
        bool _strokeBlank;

        public LumenTrailSim()
        {
            Uniforms = new[] { _clock };
            for (int i = 0; i < Lumens; i++)
            {
                _tau[i] = 3f + i * 5.3f;
                _reach[i] = _reachBefore[i] = 0.9f;
            }

            // Give every lumen a past, so the very first frame already shows whole trails.
            for (int k = TrailPoints - 1; k >= 0; k--)
            {
                for (int i = 0; i < Lumens; i++)
                {
                    Path(i, _tau[i] - k * TauStep, 0.9f, 0.9f, out float x, out float y, out float z);
                    int slot = i * TrailPoints + (TrailPoints - 1 - k);
                    _trail[slot * 3] = x;
                    _trail[slot * 3 + 1] = y;
                    _trail[slot * 3 + 2] = z;
                    _trailWidth[slot] = Girth[i] * RibbonGirth * 0.9f;
                    _trailGlow[slot] = RestGlow[i];
                }
            }

            for (int i = 0; i < Lumens; i++)
            {
                _newest[i] = TrailPoints - 1;
                _breath[i] = 0.9f;
                Path(i, _tau[i], 0.9f, 0.9f, out _head[i * 3], out _head[i * 3 + 1], out _head[i * 3 + 2]);
            }
        }

        /// <summary>
        /// Where lumen <paramref name="i"/> is when its path has run for <paramref name="tau"/>. The rates are all
        /// multiples of 0.1, so <see cref="TonandiMath.Wrap"/> can keep tau small without a jump. The drawing
        /// swells in height and depth by <paramref name="breath"/> (about 0.84 to 1.14), not across, so a phone
        /// held upright still holds all of it. <paramref name="reach"/> opens the figure across and in depth (0.84 to
        /// 1.04) with how loud the lumen's register has been, and every hit adds its own smooth excursion.
        /// </summary>
        void Path(int i, float tau, float breath, float reach, out float x, out float y, out float z)
        {
            float p = i * 1.37f;
            x = reach * (SweepX[i] * Sin(tau * 0.9f + p * 2.1f) + WobbleX[i] * Sin(tau * 2.3f + p));
            y = (SweepY * Sin(tau * 1.3f + p * 3.7f) + WobbleY * Sin(tau * 2.9f + p * 1.3f)) * breath;
            z = reach * (SweepZ[i] * Cos(tau * 0.7f + p * 1.1f) + WobbleZ[i] * Sin(tau * 1.9f + p * 0.7f)) * breath;
            for (int n = 0; n < Bumps; n++)
            {
                int b = i * Bumps + n;
                if (_bumpAmp[b] <= 0f) continue;
                // How far along the path this excursion is: it starts at nothing, peaks halfway and ends at nothing.
                float u = tau - _bumpTau[b];
                if (u < -31.4f) u += 62.831853f;
                u *= 1f / BumpSpan;
                if (u <= 0f || u >= 1f) continue;
                float w = Sin(u * 3.1415927f);
                w *= w * _bumpAmp[b];
                x += w * _bumpDir[b * 3];
                y += w * _bumpDir[b * 3 + 1];
                z += w * _bumpDir[b * 3 + 2];
            }
        }

        // A hit on lumen i launches an excursion from where its path has got to.
        void LaunchBump(int i, float tau, float height)
        {
            int b = i * Bumps + _nextBump[i];
            _nextBump[i] = (_nextBump[i] + 1) % Bumps;
            float a = Random() * Tau;
            _bumpTau[b] = tau;
            _bumpAmp[b] = height;
            _bumpDir[b * 3] = 0.8f * Cos(a);
            _bumpDir[b * 3 + 1] = Sin(a);
            _bumpDir[b * 3 + 2] = 0.8f * Cos(a * 1.7f + 1f);
        }

        // Once a path has run past the end of an excursion and every sample of it is laid, it is forgotten, so it
        // cannot come round again when the path's parameter wraps.
        void ExpireBumps()
        {
            for (int i = 0; i < Lumens; i++)
            {
                for (int n = 0; n < Bumps; n++)
                {
                    int b = i * Bumps + n;
                    if (_bumpAmp[b] <= 0f) continue;
                    float u = _tau[i] - _bumpTau[b];
                    if (u < -31.4f) u += 62.831853f;
                    if (u >= BumpSpan) _bumpAmp[b] = 0f;
                }
            }
        }

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _time += dt;
            Width = 0.01f + 0.07f * features.Rms + 0.02f * features.Loudness + (features.Beat ? 0.012f * features.BeatStrength : 0f);
            ColorT = CoreMath.Clamp01(features.Centroid);
            _glints.Advance(dt);
            _sinceGlint += dt;
            // No more than three glints a second, whatever the detector lets through.
            if (features.Beat && _sinceGlint > Gate)
            {
                _glints.Add(0.6f + 0.4f * CoreMath.Clamp01(features.BeatStrength));
                _sinceGlint = 0f;
            }

            // The drawing breathes with the loudness, slowly: a path that moved with every beat would kink its trail.
            _energy = Follow(_energy, features.Silent ? 0f : features.Energy, dt, 0.5f);
            for (int i = 0; i < Lumens; i++)
            {
                _level[i] = CreatureHands.Range(features, Low[i], High[i]);
                _sinceBurst[i] += dt;
                _envelope[i] *= Exp(-dt / 0.24f);
                bool struck = CreatureHands.Struck(features, Low[i], High[i])
                    || (i == 0 && features.Beat) || (i == 2 && features.MidBeat) || (i == 4 && features.TrebleBeat);
                bool launch = false;
                if (struck && !features.Silent && _sinceBurst[i] > Gate)
                {
                    _sinceBurst[i] = 0f;
                    _envelope[i] = 1f;
                    Burst(i, i == 0 ? 26 : 13);
                    launch = true;
                }

                float body = features.Silent ? 0.22f + 0.14f * Sin(_time * 0.9f + i * 1.9f) : 0.9f * _level[i] + 0.6f * _envelope[i];
                _body[i] = Follow(_body[i], body, dt, 0.08f);
                _slow[i] = Follow(_slow[i], _level[i], dt, 0.25f);
                _ribbonBefore[i] = _ribbon[i];
                _ribbon[i] = Follow(_ribbon[i], features.Silent ? body : 0.9f * _slow[i] + 0.6f * _envelope[i], dt, 0.05f);
                _swell[i] = Follow(_swell[i], CoreMath.Clamp01(_body[i]), dt, 0.3f);
                float pace = Pace[i] * (features.Silent ? 0.75f : 1f) * (0.75f + 1.5f * _envelope[i] + 0.7f * _level[i]);
                // Never more than half a unit of the path in one tick, whatever the frame time.
                _tauBefore[i] = _tau[i];
                _advance[i] = Math.Min(dt * pace, 0.5f);
                _tau[i] = Wrap(_tau[i] + _advance[i]);
                float breath = 0.84f + 0.2f * _swell[i] + 0.1f * _energy;
                _breathBefore[i] = _breath[i];
                _breath[i] = breath;
                // A build opens the figure up and a breakdown draws it in: how wide a lumen swings follows how loud its
                // register has been over the last second or so, and a hit launches its excursion from here.
                float swing = features.Silent ? 0.86f : 0.84f + 0.2f * CoreMath.Clamp01(1.4f * _slow[i] - 0.1f);
                _reachBefore[i] = _reach[i];
                _reach[i] = Follow(_reach[i], swing, dt, 0.8f);
                if (launch) LaunchBump(i, _tau[i], BumpHeight[i] * (0.6f + 0.4f * _level[i]));
                Path(i, _tau[i], breath, _reach[i], out _path[i * 3], out _path[i * 3 + 1], out _path[i * 3 + 2]);
            }

            Draw(primary, secondary);
            float ease = Exp(-dt / 0.9f);
            for (int i = 0; i < Lumens; i++)
            {
                if (i == _pen) continue;
                for (int a = 0; a < 3; a++)
                {
                    _away[i * 3 + a] *= ease;
                    _head[i * 3 + a] = _path[i * 3 + a] + _away[i * 3 + a];
                }
            }

            Expire();
            Record();
            ExpireBumps();
            Shed(features, dt);
            StepSparks(dt);

            if (_pen < 0)
            {
                HeadX = _head[0];
                HeadY = _head[1];
                HeadZ = _head[2];
            }

            for (int k = 0; k < WispPoints; k++)
            {
                int slot = Wrapped(_newest[0] - (WispPoints - 1 - k));
                Wisp[k * 3] = _trail[slot * 3];
                Wisp[k * 3 + 1] = _trail[slot * 3 + 1];
                Wisp[k * 3 + 2] = _trail[slot * 3 + 2];
            }

            _clock.Set(_time, 0f, 0f, 0f);
            WriteVertices();
        }

        static int Wrapped(int k) => (k % TrailPoints + TrailPoints) % TrailPoints;

        void Draw(CreatureHand primary, CreatureHand secondary)
        {
            CreatureHand pen = CreatureHands.DrawingPen(primary, secondary);
            if (!pen.Active)
            {
                if (_pen < 0) return;
                // Let go: the lumen drifts from where the stroke ended back onto its own path.
                for (int a = 0; a < 3; a++) _away[_pen * 3 + a] = _head[_pen * 3 + a] - _path[_pen * 3 + a];
                _pen = -1;
                return;
            }

            bool started = _pen < 0;
            if (started)
            {
                float best = float.MaxValue;
                for (int i = 0; i < Lumens; i++)
                {
                    float d = CreatureHands.Dist2(pen, _head[i * 3], _head[i * 3 + 1], _head[i * 3 + 2]);
                    if (d >= best) continue;
                    best = d;
                    _pen = i;
                }
            }

            _head[_pen * 3] = pen.X;
            _head[_pen * 3 + 1] = pen.Y;
            _head[_pen * 3 + 2] = pen.Z;
            HeadX = pen.X;
            HeadY = pen.Y;
            HeadZ = pen.Z;

            bool push = started || Count == 0;
            if (!push)
            {
                int o = (Count - 1) * 3;
                push = CreatureHands.Dist2(pen, Stroke[o], Stroke[o + 1], Stroke[o + 2]) > PenStep * PenStep;
            }

            if (!push) return;
            if (Count == Capacity) Drop(1);
            Stroke[Count * 3] = pen.X;
            Stroke[Count * 3 + 1] = pen.Y;
            Stroke[Count * 3 + 2] = pen.Z;
            float width = 0.006f + 0.014f * _level[_pen] + 0.01f * _envelope[_pen] + 0.12f * Width;
            if (!started && Count > 0) width = CoreMath.Lerp(_strokeWidth[Count - 1], width, 0.25f);
            _strokeWidth[Count] = width;
            _strokeTint[Count] = Tint[_pen];
            _strokeBirth[Count] = _time;
            _strokeStart[Count] = started || Count == 0;
            if (_strokeStart[Count]) NewestStart = Count;
            Count++;
        }

        void Drop(int n)
        {
            n = Math.Min(n, Count);
            if (n <= 0) return;
            int keep = Count - n;
            Array.Copy(Stroke, n * 3, Stroke, 0, keep * 3);
            Array.Copy(_strokeWidth, n, _strokeWidth, 0, keep);
            Array.Copy(_strokeTint, n, _strokeTint, 0, keep);
            Array.Copy(_strokeBirth, n, _strokeBirth, 0, keep);
            Array.Copy(_strokeStart, n, _strokeStart, 0, keep);
            Count = keep;
            NewestStart = Math.Max(0, NewestStart - n);
            if (Count > 0) _strokeStart[0] = true;
        }

        void Expire()
        {
            int old = 0;
            while (old < Count && _time - _strokeBirth[old] > StrokeLife) old++;
            Drop(old);
        }

        void Record()
        {
            for (int i = 0; i < Lumens; i++)
            {
                // A sample is laid every TauStep along the path, however far the lumen ran this tick: the strip
                // is a smooth curve at any pace. The newest sample is the head itself and moves with it.
                float total = _since[i] + _advance[i];
                int laid = (int)(total / TauStep);
                float perStep = _advance[i] > 1e-6f ? 1f / _advance[i] : 0f;
                for (int c = 1; c <= laid; c++)
                {
                    if (i != _pen)
                    {
                        int at = i * TrailPoints + _newest[i];
                        // How far through the tick this sample was laid, for what changed during it.
                        float into = Math.Min(1f, (c * TauStep - _since[i]) * perStep);
                        float breath = _breathBefore[i] + (_breath[i] - _breathBefore[i]) * into;
                        float ribbon = _ribbonBefore[i] + (_ribbon[i] - _ribbonBefore[i]) * into;
                        float reach = _reachBefore[i] + (_reach[i] - _reachBefore[i]) * into;
                        Path(i, Wrap(_tauBefore[i] + c * TauStep - _since[i]), breath, reach, out float x, out float y, out float z);
                        _trail[at * 3] = x + _away[i * 3];
                        _trail[at * 3 + 1] = y + _away[i * 3 + 1];
                        _trail[at * 3 + 2] = z + _away[i * 3 + 2];
                        bool laidLit = _lifted[i] == 0;
                        _trailWidth[at] = laidLit ? Girth[i] * RibbonGirth * (0.6f + 0.5f * ribbon) : 0f;
                        _trailGlow[at] = laidLit ? RestGlow[i] + 0.65f * ribbon : 0f;
                        if (_lifted[i] > 0) _lifted[i]--;
                    }

                    _newest[i] = Wrapped(_newest[i] + 1);
                }

                _since[i] = total - laid * TauStep;

                int slot = i * TrailPoints + _newest[i];
                if (i == _pen)
                {
                    // The pen's own trail is the stroke. The lumen's strip parks where it was picked up, unlit.
                    int before = i * TrailPoints + Wrapped(_newest[i] - 1);
                    for (int a = 0; a < 3; a++) _trail[slot * 3 + a] = _trail[before * 3 + a];
                    _trailWidth[slot] = 0f;
                    _trailGlow[slot] = 0f;
                    _lifted[i] = 2;
                    continue;
                }

                _trail[slot * 3] = _head[i * 3];
                _trail[slot * 3 + 1] = _head[i * 3 + 1];
                _trail[slot * 3 + 2] = _head[i * 3 + 2];
                bool lit = _lifted[i] == 0;
                _trailWidth[slot] = lit ? Girth[i] * RibbonGirth * (0.6f + 0.5f * _ribbon[i]) : 0f;
                _trailGlow[slot] = lit ? RestGlow[i] + 0.65f * _ribbon[i] : 0f;
            }
        }

        float Random()
        {
            _random++;
            return Hash(_random * 3 + 17);
        }

        void Burst(int lumen, int count)
        {
            for (int n = 0; n < count; n++)
            {
                int s = _nextSpark;
                _nextSpark = (_nextSpark + 1) % Sparks;
                float z = Random() * 2f - 1f;
                float a = Random() * Tau;
                float r = Sqrt(Math.Max(0f, 1f - z * z));
                float speed = 0.18f + 0.5f * Random();
                _spark[s * 3] = _head[lumen * 3];
                _spark[s * 3 + 1] = _head[lumen * 3 + 1];
                _spark[s * 3 + 2] = _head[lumen * 3 + 2];
                _sparkVelocity[s * 3] = Cos(a) * r * speed;
                _sparkVelocity[s * 3 + 1] = Sin(a) * r * speed + 0.08f;
                _sparkVelocity[s * 3 + 2] = z * speed;
                _sparkLife[s] = 0.55f + 0.55f * Random();
                _sparkTint[s] = Tint[lumen];
            }
        }

        /// <summary>
        /// Every lumen throws off a fine dust of light as it flies: more while its register is loud, a little even
        /// in silence. It shares the sparks' pool and falls the same way, but dies sooner and drifts slower.
        /// </summary>
        void Shed(AudioFeatures features, float dt)
        {
            for (int i = 0; i < Lumens; i++)
            {
                if (i == _pen) continue;
                float rate = features.Silent ? 2f : 5f + 22f * _level[i] + 10f * _envelope[i];
                _shed[i] += dt * rate;
                int count = Math.Min(4, (int)_shed[i]);
                _shed[i] -= (int)_shed[i];
                for (int n = 0; n < count; n++) Dust(i);
            }
        }

        void Dust(int lumen)
        {
            int s = _nextSpark;
            _nextSpark = (_nextSpark + 1) % Sparks;
            float z = Random() * 2f - 1f;
            float a = Random() * Tau;
            float r = Sqrt(Math.Max(0f, 1f - z * z));
            float speed = 0.03f + 0.06f * Random();
            _spark[s * 3] = _head[lumen * 3] + (Random() - 0.5f) * 0.03f;
            _spark[s * 3 + 1] = _head[lumen * 3 + 1] + (Random() - 0.5f) * 0.03f;
            _spark[s * 3 + 2] = _head[lumen * 3 + 2] + (Random() - 0.5f) * 0.03f;
            _sparkVelocity[s * 3] = Cos(a) * r * speed;
            _sparkVelocity[s * 3 + 1] = Sin(a) * r * speed;
            _sparkVelocity[s * 3 + 2] = z * speed;
            _sparkLife[s] = 0.4f + 0.35f * Random();
            _sparkTint[s] = Tint[lumen];
        }

        void StepSparks(float dt)
        {
            float drag = Exp(-dt * 2.2f);
            for (int s = 0; s < Sparks; s++)
            {
                if (_sparkLife[s] <= 0f) continue;
                _sparkLife[s] -= dt;
                _sparkVelocity[s * 3] *= drag;
                _sparkVelocity[s * 3 + 1] = _sparkVelocity[s * 3 + 1] * drag - 0.25f * dt;
                _sparkVelocity[s * 3 + 2] *= drag;
                for (int a = 0; a < 3; a++) _spark[s * 3 + a] += _sparkVelocity[s * 3 + a] * dt;
            }
        }

        /// <summary>
        /// Averages each lit value of a strip with its lit neighbours two samples either way (1 4 6 4 1), so what
        /// differs from one sample to the next is evened out. Unlit samples stay unlit and add nothing.
        /// </summary>
        static void Soften(float[] values)
        {
            int n = TrailPoints + 1;
            // The values as they were at the two samples before this one: the strip is smoothed in place.
            float before2 = 0f, before1 = 0f;
            for (int k = 0; k < n; k++)
            {
                float here = values[k];
                float next1 = k + 1 < n ? values[k + 1] : 0f;
                float next2 = k + 2 < n ? values[k + 2] : 0f;
                if (here > 0f)
                {
                    if (before2 > 0f && before1 > 0f && next1 > 0f && next2 > 0f)
                    {
                        values[k] = (6f * here + 4f * (before1 + next1) + before2 + next2) * 0.0625f;
                    }
                    else
                    {
                        float sum = 6f * here;
                        float weight = 6f;
                        if (before1 > 0f) { sum += 4f * before1; weight += 4f; }
                        if (next1 > 0f) { sum += 4f * next1; weight += 4f; }
                        if (before2 > 0f) { sum += before2; weight += 1f; }
                        if (next2 > 0f) { sum += next2; weight += 1f; }
                        values[k] = sum / weight;
                    }
                }

                before2 = before1;
                before1 = here;
            }
        }

        /// <summary>
        /// Lowers each lit value of a strip to the lowest lit value within two samples either way, so a narrow
        /// stretch takes its neighbours down with it.
        /// </summary>
        static void Narrow(float[] values)
        {
            int n = TrailPoints + 1;
            float before2 = 0f, before1 = 0f;
            for (int k = 0; k < n; k++)
            {
                float here = values[k];
                if (here > 0f)
                {
                    float low = here;
                    if (before1 > 0f && before1 < low) low = before1;
                    if (before2 > 0f && before2 < low) low = before2;
                    if (k + 1 < n && values[k + 1] > 0f && values[k + 1] < low) low = values[k + 1];
                    if (k + 2 < n && values[k + 2] > 0f && values[k + 2] < low) low = values[k + 2];
                    values[k] = low;
                }

                before2 = before1;
                before1 = here;
            }
        }

        /// <summary>
        /// Keeps the widths of a strip from changing faster along the path than <see cref="WidthSlope"/> allows:
        /// a thin stretch holds down the fat stretches beside it, which would otherwise flare out of it in a
        /// spike. Unlit samples hold nothing down. <see cref="_gap"/> is the distance between neighbours.
        /// </summary>
        void Limit(float[] widths)
        {
            int n = TrailPoints + 1;
            for (int k = 1; k < n; k++)
            {
                if (widths[k] <= 0f || widths[k - 1] <= 0f) continue;
                float cap = widths[k - 1] + WidthSlope * _gap[k - 1];
                if (widths[k] > cap) widths[k] = cap;
            }

            for (int k = n - 2; k >= 0; k--)
            {
                if (widths[k] <= 0f || widths[k + 1] <= 0f) continue;
                float cap = widths[k + 1] + WidthSlope * _gap[k];
                if (widths[k] > cap) widths[k] = cap;
            }
        }

        void Vertex(int v, float x, float y, float z, float tx, float ty, float tz, float width, float tint, float glow, float kind)
        {
            float[] b = VertexBuffer;
            int o = v * VertexFloats;
            b[o] = x;
            b[o + 1] = y;
            b[o + 2] = z;
            b[o + 3] = tx;
            b[o + 4] = ty;
            b[o + 5] = tz;
            b[o + 6] = width;
            b[o + 7] = tint;
            b[o + 8] = glow;
            b[o + 9] = kind;
            // Unless told otherwise the strip runs straight through here, so the shader finds no turn to keep inside.
            b[o + 10] = x - 0.5f * tx;
            b[o + 11] = y - 0.5f * ty;
            b[o + 12] = z - 0.5f * tz;
        }

        void Prev(int v, float x, float y, float z)
        {
            int o = v * VertexFloats + 10;
            VertexBuffer[o] = x;
            VertexBuffer[o + 1] = y;
            VertexBuffer[o + 2] = z;
        }

        void WriteVertices()
        {
            int v = 0;
            float lowX = float.MaxValue, lowY = float.MaxValue, lowZ = float.MaxValue;
            float highX = float.MinValue, highY = float.MinValue, highZ = float.MinValue;
            bool glinting = false;
            for (int g = 0; g < 3; g++)
            {
                bool live = _glints.Strength[g] > 0f && _glints.Age[g] < GlintSpan + 0.2f;
                _glintStrength[g] = live ? _glints.Strength[g] : 0f;
                _glintAt[g] = _glints.Age[g] / GlintSpan;
                glinting |= live;
            }

            // A glint is a bump of light running down every trail from the head, at the same age on all of them.
            for (int k = 0; k <= TrailPoints; k++)
            {
                float glint = 0f;
                float age = (TrailPoints - k) * (1f / TrailPoints);
                for (int g = 0; glinting && g < 3; g++)
                {
                    if (_glintStrength[g] <= 0f) continue;
                    float d = (age - _glintAt[g]) * (1f / 0.06f);
                    float dd = d * d;
                    if (dd >= 16f) continue;
                    // (1 + x / 16) to the power -16 is close enough to exp(-x) for a bump and needs no call.
                    float f = 1f / (1f + dd * 0.0625f);
                    f *= f;
                    f *= f;
                    f *= f;
                    f *= f;
                    glint = Math.Max(glint, _glintStrength[g] * f);
                }

                _glintProfile[k] = glint;
            }

            for (int i = 0; i < Lumens; i++)
            {
                // The trail oldest first with the head last, so nothing below has to wrap an index.
                int first = i * TrailPoints;
                int slot = first + Wrapped(_newest[i] + 1);
                for (int k = 0; k < TrailPoints; k++)
                {
                    _line[k * 3] = _trail[slot * 3];
                    _line[k * 3 + 1] = _trail[slot * 3 + 1];
                    _line[k * 3 + 2] = _trail[slot * 3 + 2];
                    _lineWidth[k] = _trailWidth[slot];
                    _lineGlow[k] = _trailGlow[slot];
                    if (++slot == first + TrailPoints) slot = first;
                }

                _line[TrailPoints * 3] = _head[i * 3];
                _line[TrailPoints * 3 + 1] = _head[i * 3 + 1];
                _line[TrailPoints * 3 + 2] = _head[i * 3 + 2];
                _lineWidth[TrailPoints] = _lineWidth[TrailPoints - 1];
                _lineGlow[TrailPoints] = _lineGlow[TrailPoints - 1];
                for (int k = 0; k < TrailPoints; k++)
                {
                    float gx = _line[k * 3 + 3] - _line[k * 3], gy = _line[k * 3 + 4] - _line[k * 3 + 1], gz = _line[k * 3 + 5] - _line[k * 3 + 2];
                    _gap[k] = Sqrt(gx * gx + gy * gy + gz * gz);
                }

                float held = 1f;
                for (int k = 0; k <= TrailPoints; k++)
                {
                    // k = 0 is the oldest sample, k = TrailPoints is the head itself. The last two samples sit on the
                    // head: they share one tangent and one turn, taken one sample back.
                    int a = k == 0 ? 0 : Math.Min(k, TrailPoints - 2) - 1;
                    int b = Math.Min(TrailPoints - 1, k + 1);
                    float ax = _line[a * 3], ay = _line[a * 3 + 1], az = _line[a * 3 + 2];
                    float bx = _line[b * 3], by = _line[b * 3 + 1], bz = _line[b * 3 + 2];
                    float x = _line[k * 3], y = _line[k * 3 + 1], z = _line[k * 3 + 2];
                    float width = _lineWidth[k] * WidthTaper[k];
                    float thin = held;
                    if (k > 0 && k < TrailPoints - 1)
                    {
                        // Thin the stroke where the path turns hard; a wide strip would fan out there. The two
                        // samples on the head keep the factor of the one before them.
                        float ux = x - ax, uy = y - ay, uz = z - az, wx = bx - x, wy = by - y, wz = bz - z;
                        float lengths = Sqrt((ux * ux + uy * uy + uz * uz) * (wx * wx + wy * wy + wz * wz));
                        float straight = lengths > 1e-9f ? (ux * wx + uy * wy + uz * wz) / lengths : 1f;
                        thin = 0.3f + 0.7f * CoreMath.Clamp01((straight - 0.55f) * 2.5f);
                        if (straight < 0.995f && lengths > 1e-12f)
                        {
                            // A ribbon cannot be wider than the bend it follows, or its quads fan out over the turn.
                            // The turn is about sqrt(2 (1 - straight)) and the radius of the bend about the mean
                            // length of the two segments over it, so the ratio of the two is squared to spare roots.
                            float turnSquared = Math.Max(2f * (1f - straight), 1e-6f);
                            float wide = width * thin;
                            thin /= Sqrt(1f + wide * wide * turnSquared / (BendLimit * BendLimit * lengths));
                        }

                        held = thin;
                    }

                    _lineWidth[k] = width * thin;
                }

                // Where the path turns tight the strip stays narrow for a few samples either side, then widens no faster
                // than it can without its quads fanning out over each other.
                Narrow(_lineWidth);
                Soften(_lineWidth);
                // Both ends of a strip close to a point, or each would end in a straight edge across its glow.
                for (int k = 0; k < 4; k++)
                {
                    float tip = k * 0.25f;
                    float close = tip * tip * (3f - 2f * tip);
                    _lineWidth[k] *= close;
                    _lineWidth[TrailPoints - k] *= close;
                }

                Limit(_lineWidth);

                for (int k = 0; k <= TrailPoints; k++)
                {
                    int a = k == 0 ? 0 : Math.Min(k, TrailPoints - 2) - 1;
                    int b = Math.Min(TrailPoints - 1, k + 1);
                    float ax = _line[a * 3], ay = _line[a * 3 + 1], az = _line[a * 3 + 2];
                    float bx = _line[b * 3], by = _line[b * 3 + 1], bz = _line[b * 3 + 2];
                    float x = _line[k * 3], y = _line[k * 3 + 1], z = _line[k * 3 + 2];
                    float width = _lineWidth[k];
                    float glow = _lineGlow[k] * GlowTaper[k] + _glintProfile[k] * 0.9f * (_lineGlow[k] > 0f ? 1f : 0f);
                    // The three vertices of a cross-section are the one point: the first is written and repeated twice.
                    Vertex(v, x, y, z, bx - ax, by - ay, bz - az, width, Tint[i], glow, 0f);
                    int before = k == 0 ? 0 : Math.Min(k, TrailPoints - 1) - 1;
                    Prev(v, _line[before * 3], _line[before * 3 + 1], _line[before * 3 + 2]);
                    Array.Copy(VertexBuffer, v * VertexFloats, VertexBuffer, (v + 1) * VertexFloats, VertexFloats);
                    Array.Copy(VertexBuffer, v * VertexFloats, VertexBuffer, (v + 2) * VertexFloats, VertexFloats);
                    v += 3;
                    if (x < lowX) lowX = x;
                    if (x > highX) highX = x;
                    if (y < lowY) lowY = y;
                    if (y > highY) highY = y;
                    if (z < lowZ) lowZ = z;
                    if (z > highZ) highZ = z;
                }

                // The light it throws: a glow on the trail at each bead's age, as bright as the trail was when it was
                // laid (so the music's recent past is in it), brightening with the register now and with every glint.
                float now = 0.65f + 0.7f * _slow[i] + 0.35f * _envelope[i];
                for (int n = 0; n < Beads; n++)
                {
                    int k = TrailPoints - BeadLag[n];
                    float age = BeadLag[n] * (1f / TrailPoints);
                    float lit = _lineGlow[k] > 0f && _lineGlow[k + 1] > 0f ? 1f : 0f;
                    int at = (i * Beads + n) * 5;
                    _bead[at] = _line[k * 3];
                    _bead[at + 1] = _line[k * 3 + 1];
                    _bead[at + 2] = _line[k * 3 + 2];
                    _bead[at + 3] = lit * BeadSize[i] * (0.45f + 1.35f * age) * (0.85f + 0.3f * _swell[i]);
                    // It follows the trail's own fade, so no glow is left hanging where the ribbon has gone.
                    _bead[at + 4] = lit * (0.12f + 0.24f * _lineGlow[k] + 0.19f * _glintProfile[k]) * GlowTaper[k] * (1f - 0.3f * age) * now;
                }
            }

            StrokeChanged = Count > 0 || !_strokeBlank;
            if (!StrokeChanged) v += StrokeVertices;
            for (int p = 0; StrokeChanged && p < Capacity; p++)
            {
                bool live = p > 0 && p < Count && !_strokeStart[p];
                if (!live)
                {
                    for (int c = 0; c < 4; c++) Vertex(v++, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 0f);
                    continue;
                }

                // A segment is two cross-sections, one at each joint, and each is two vertices (one per side).
                for (int joint = 0; joint < 2; joint++)
                {
                    int at = joint == 0 ? p - 1 : p;
                    JointTangent(p - 1, p, at, out float tx, out float ty, out float tz);
                    float age = _time - _strokeBirth[at];
                    float fade = CoreMath.Clamp01(1f - age / StrokeLife);
                    float fresh = Exp(-age * 3f);
                    bool end = at == Count - 1 || _strokeStart[at] || (at + 1 < Count && _strokeStart[at + 1]);
                    float width = _strokeWidth[at] * (end ? 0.35f : 1f);
                    float glow = fade * (0.8f + 0.6f * fresh);
                    for (int side = 0; side < 2; side++)
                    {
                        Vertex(v++, Stroke[at * 3], Stroke[at * 3 + 1], Stroke[at * 3 + 2], tx, ty, tz,
                            width, _strokeTint[at], glow, 0f);
                    }
                }
            }

            if (StrokeChanged)
            {
                _strokeBlank = Count == 0;
                _strokeExtent[0] = _strokeExtent[1] = _strokeExtent[2] = float.MaxValue;
                _strokeExtent[3] = _strokeExtent[4] = _strokeExtent[5] = float.MinValue;
                for (int p = 0; p < Count; p++)
                {
                    for (int a = 0; a < 3; a++)
                    {
                        float c = Stroke[p * 3 + a];
                        if (c < _strokeExtent[a]) _strokeExtent[a] = c;
                        if (c > _strokeExtent[3 + a]) _strokeExtent[3 + a] = c;
                    }
                }
            }

            if (_strokeExtent[0] <= _strokeExtent[3])
            {
                lowX = Math.Min(lowX, _strokeExtent[0]);
                lowY = Math.Min(lowY, _strokeExtent[1]);
                lowZ = Math.Min(lowZ, _strokeExtent[2]);
                highX = Math.Max(highX, _strokeExtent[3]);
                highY = Math.Max(highY, _strokeExtent[4]);
                highZ = Math.Max(highZ, _strokeExtent[5]);
            }

            for (int i = 0; i < Lumens; i++)
            {
                float hx = _head[i * 3], hy = _head[i * 3 + 1], hz = _head[i * 3 + 2];
                // The halo is the light a lumen puts on the air round it: wide and soft, wider with every hit.
                float size = Math.Max(Girth[i], HeadMin) * (5.6f + 4.4f * _envelope[i] + 2.2f * _level[i]);
                float glow = 0.4f + 0.45f * _level[i] + 0.55f * _envelope[i];
                for (int c = 0; c < 4; c++) Vertex(v++, hx, hy, hz, 0f, 0f, 0f, size, Tint[i], glow, 1f);
                for (int c = 0; c < 4; c++) Vertex(v++, hx, hy, hz, 0f, 0f, 0f, size * 0.3f, Tint[i], 1.1f + _envelope[i], 2f);
                lowX = Math.Min(lowX, hx);
                lowY = Math.Min(lowY, hy);
                lowZ = Math.Min(lowZ, hz);
                highX = Math.Max(highX, hx);
                highY = Math.Max(highY, hy);
                highZ = Math.Max(highZ, hz);
            }

            for (int s = 0; s < Sparks; s++)
            {
                float life = Math.Max(0f, _sparkLife[s]);
                if (life <= 0f && _sparkBlank[s])
                {
                    v += 4;
                    continue;
                }

                _sparkBlank[s] = life <= 0f;
                float size = life > 0f ? 0.006f + 0.008f * life : 0f;
                for (int c = 0; c < 4; c++) Vertex(v++, _spark[s * 3], _spark[s * 3 + 1], _spark[s * 3 + 2], 0f, 0f, 0f, size, _sparkTint[s], life * 1.6f, 2f);
                if (life <= 0f) continue;
                lowX = Math.Min(lowX, _spark[s * 3]);
                lowY = Math.Min(lowY, _spark[s * 3 + 1]);
                lowZ = Math.Min(lowZ, _spark[s * 3 + 2]);
                highX = Math.Max(highX, _spark[s * 3]);
                highY = Math.Max(highY, _spark[s * 3 + 1]);
                highZ = Math.Max(highZ, _spark[s * 3 + 2]);
            }

            // The beads sit on the trails, so the box round those already holds their centres.
            for (int n = 0; n < Lumens * Beads; n++)
            {
                int at = n * 5;
                for (int c = 0; c < 4; c++)
                {
                    Vertex(v++, _bead[at], _bead[at + 1], _bead[at + 2], 0f, 0f, 0f, _bead[at + 3], Tint[n / Beads], _bead[at + 4], 3f);
                }
            }

            Extent[0] = lowX;
            Extent[1] = lowY;
            Extent[2] = lowZ;
            Extent[3] = highX;
            Extent[4] = highY;
            Extent[5] = highZ;
        }

        /// <summary>
        /// The direction of the stroke at one end of a segment: the mean of the two segments that meet there,
        /// or the segment's own where the hand turned back sharply and a mean would point sideways.
        /// </summary>
        void JointTangent(int from, int to, int at, out float x, out float y, out float z)
        {
            Direction(from, to, out x, out y, out z);
            int other = at == from
                ? (_strokeStart[from] ? -1 : from - 1)
                : (to + 1 < Count && !_strokeStart[to + 1] ? to + 1 : -1);
            if (other < 0) return;
            float ox, oy, oz;
            if (at == from) Direction(other, from, out ox, out oy, out oz);
            else Direction(to, other, out ox, out oy, out oz);
            if (x * ox + y * oy + z * oz < 0.2f) return;
            x += ox;
            y += oy;
            z += oz;
        }

        void Direction(int a, int b, out float x, out float y, out float z)
        {
            x = Stroke[b * 3] - Stroke[a * 3];
            y = Stroke[b * 3 + 1] - Stroke[a * 3 + 1];
            z = Stroke[b * 3 + 2] - Stroke[a * 3 + 2];
            float length = Math.Max(1e-6f, Sqrt(x * x + y * y + z * z));
            x /= length;
            y /= length;
            z /= length;
        }
    }

    /// <summary>
    /// A spectral landscape flowing away along the floor: across is frequency (bass in the middle, mirrored),
    /// depth is time. A new ridge is laid every 45 ms, kicks light their ridge so beats march to the horizon,
    /// a hand raises a hill and a pinch raises it higher. XrWireTerrain reads <see cref="History"/>.
    /// </summary>
    public sealed class WireTerrainSim
    {
        public const int Width = 64;
        public const int Height = 52;
        public const int Vertices = Width * Height;
        public const float Floor = -0.55f;
        public const float CentreY = -0.3f;
        public const float SpanX = 2.6f;
        public const float SpanZ = 2.7f;
        public const float RowSeconds = 0.045f;
        public const float HandRadius = XrDeviceBudget.WireHandRadius;

        public readonly float[] Positions = new float[Vertices * 3];
        public readonly float[] AudioHeight = new float[Vertices];
        public readonly int[] LineIndices;

        /// <summary>Heights in age order: row 0 is now, the last row is the oldest.</summary>
        public readonly float[] History = new float[Vertices];

        /// <summary>Fill <see cref="Positions"/> for previews; the Unity visual poses the grid on the GPU.</summary>
        public bool FillPoints = true;

        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public float Scroll => _sinceRow / RowSeconds;
        public readonly TonandiUniform[] Uniforms;

        readonly TonandiUniform _clock = new TonandiUniform("_Clock");
        readonly TonandiUniform _audio = new TonandiUniform("_Audio");
        readonly TonandiUniform _grid = new TonandiUniform("_Grid");
        readonly TonandiUniform _flash = new TonandiUniform("_Flash", Height / 4);
        readonly TonandiUniform _hand = new TonandiUniform("_Hand", 2);
        readonly float[] _target = new float[Width];
        readonly float[] _live = new float[Width];
        float _sinceRow, _time, _sinceSwell;

        public WireTerrainSim()
        {
            Uniforms = new[] { _clock, _audio, _grid, _flash, _hand };
            LineIndices = new int[((Width - 1) * Height + Width * (Height - 1)) * 2];
            int w = 0;
            for (int z = 0; z < Height; z++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int id = z * Width + x;
                    if (x < Width - 1)
                    {
                        LineIndices[w++] = id;
                        LineIndices[w++] = id + 1;
                    }

                    if (z < Height - 1)
                    {
                        LineIndices[w++] = id;
                        LineIndices[w++] = id + Width;
                    }
                }
            }
        }

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _time = Wrap(_time + dt);
            float sum = 0f;
            for (int x = 0; x < Width; x++)
            {
                float u = x / (float)(Width - 1);
                float m = Math.Abs(2f * u - 1f);
                float level = (CreatureHands.SampleBand(features, m * 0.94f) * 2f
                    + CreatureHands.SampleBand(features, m * 0.94f + 0.045f)) / 3f;
                // The contrast curve keeps valleys low; the top end is tilted up so it is not left flat.
                float h = 0.012f + 0.62f * (float)Math.Pow(level, 1.6) * (1f + 0.45f * m);
                if (features.Silent)
                {
                    h = Math.Max(h, 0.03f + 0.11f * (0.5f + 0.5f * Sin(_time * 2.1f + m * 9f)) * (0.6f + 0.4f * Sin(_time * 0.7f - m * 4f)));
                }

                _target[x] = h;
                sum += h;
            }

            _sinceRow += Math.Min(dt, 0.5f);
            while (_sinceRow >= RowSeconds)
            {
                _sinceRow -= RowSeconds;
                Array.Copy(History, 0, History, Width, Width * (Height - 1));
                Array.Copy(_flash.Values, 0, _flash.Values, 1, Height - 1);
                _flash.Values[0] = 0f;
            }

            for (int x = 0; x < Width; x++)
            {
                _live[x] = Follow(_live[x], _target[x], dt, 0.025f);
                History[x] = _live[x];
            }

            if (features.Beat) _flash.Values[0] = Math.Max(_flash.Values[0], 0.55f + 0.45f * CoreMath.Clamp01(features.BeatStrength));
            // At rest one faint ridge still sets off every couple of seconds.
            _sinceSwell = features.Silent ? _sinceSwell + dt : 2f;
            if (_sinceSwell >= 2.2f)
            {
                _sinceSwell = 0f;
                _flash.Values[0] = Math.Max(_flash.Values[0], 0.4f);
            }

            SetHand(0, primary);
            SetHand(1, secondary);

            float lifted = 0f;
            if (!FillPoints)
            {
                if (primary.Active || secondary.Active) lifted = HandLift();
            }
            else
            {
                for (int z = 0; z < Height; z++)
                {
                    float pz = RowZ(z);
                    for (int x = 0; x < Width; x++)
                    {
                        float px = (x / (float)(Width - 1) - 0.5f) * SpanX;
                        float extra = Lift(px, pz);
                        if (extra > lifted) lifted = extra;
                        int id = z * Width + x;
                        AudioHeight[id] = History[id];
                        Positions[id * 3] = px;
                        Positions[id * 3 + 1] = Floor + History[id] + extra;
                        Positions[id * 3 + 2] = pz;
                    }
                }
            }

            SpectrumResponse = sum / Width;
            HandResponse = lifted;
            _clock.Set(_time, 0f, 0f, 0f);
            _audio.Set(features.Bass, features.Mid, features.Treble, features.TrebleHit);
            _grid.Set(Scroll, SpanX, SpanZ, Floor);
        }

        /// <summary>Height of grid point (x across, z back) above the visual's origin.</summary>
        public float VertexHeight(int x, int z)
        {
            x = CoreMath.Clamp(x, 0, Width - 1);
            z = CoreMath.Clamp(z, 0, Height - 1);
            float px = (x / (float)(Width - 1) - 0.5f) * SpanX;
            return Floor + History[z * Width + x] + Lift(px, RowZ(z));
        }

        float RowZ(int row) => -0.5f * SpanZ + (row + Scroll) * (SpanZ / Height);

        void SetHand(int slot, CreatureHand hand)
        {
            if (!hand.Active)
            {
                _hand.Set(slot, 0f, 0f, 0f, 0f);
                return;
            }

            CreatureHands.OnFloor(hand, CentreY, SpanZ * 0.45f, out float x, out float z);
            float reachable = hand.Direct && Math.Abs(hand.Y - Floor) > 1f ? 0f : 1f;
            float amount = (hand.Pinching ? 0.5f : 0.28f) * CreatureHands.Weight(hand) * reachable;
            _hand.Set(slot, x, z, amount, 0f);
        }

        /// <summary>
        /// An estimate of the most a hand lifts the grid, read where the grid's outline is nearest each hand
        /// rather than at all of its points (within a few per cent of the full pass; only the figure is wanted,
        /// since the wires are raised on the GPU).
        /// </summary>
        float HandLift()
        {
            float lifted = 0f;
            float halfSpan = 0.5f * SpanX;
            for (int h = 0; h < 2; h++)
            {
                if (_hand.Values[h * 4 + 2] <= 0f) continue;
                float x = CoreMath.Clamp(_hand.Values[h * 4], -halfSpan, halfSpan);
                float z = CoreMath.Clamp(_hand.Values[h * 4 + 1], RowZ(0), RowZ(Height - 1));
                lifted = Math.Max(lifted, Lift(x, z));
            }

            return lifted;
        }

        float Lift(float x, float z)
        {
            float lift = 0f;
            for (int h = 0; h < 2; h++)
            {
                float amount = _hand.Values[h * 4 + 2];
                if (amount <= 0f) continue;
                float dx = x - _hand.Values[h * 4];
                float dz = z - _hand.Values[h * 4 + 1];
                float d = Sqrt(dx * dx + dz * dz);
                if (d >= HandRadius) continue;
                float fall = 1f - d / HandRadius;
                lift += fall * fall * amount;
            }

            return lift;
        }
    }

    /// <summary>
    /// A curved net of neurons. Every kick fires a pulse from the centre that travels the links cell by cell,
    /// mids start pulses at the rim, treble sparks single synapses, treble also draws the long axons out, and
    /// a hand draws the net toward it. XrNeuralVeil runs the pulses along the precomputed path lengths.
    /// </summary>
    public sealed class NeuralVeilSim
    {
        public const int Blobs = 6;
        public const int Filaments = 12;
        public const int Sources = 4;
        public const int PulseSlots = 8;
        public const float PulseSpeed = 1.9f;
        public const float RestY = -0.02f;
        public const float HandRadius = 1.2f;
        public const float HalfWidth = 1.05f;
        public const float HalfHeight = 0.78f;
        const int MaxNodes = 150;

        public readonly float[] BlobPos = new float[Blobs * 3];
        public readonly float[] BlobScale = new float[Blobs];
        public readonly float[] FilamentLines = new float[Filaments * 2 * 3];

        internal int NodeCount;
        internal readonly float[] Node = new float[MaxNodes * 3];
        internal readonly float[] Distance = new float[MaxNodes * Sources];
        internal readonly int[] EdgeA = new int[MaxNodes * 4];
        internal readonly int[] EdgeB = new int[MaxNodes * 4];
        internal int EdgeCount;
        internal readonly int[] Hub = new int[Blobs];
        internal readonly float[] AxonA = new float[Filaments * 3];
        internal readonly float[] AxonB = new float[Filaments * 3];
        internal readonly float[] AxonC = new float[Filaments * 3];
        internal readonly float[] AxonLength = new float[Filaments];
        internal readonly int[] AxonNode = new int[Filaments];

        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public float CenterX { get; private set; }
        public float CenterY { get; private set; } = RestY;
        public float CenterZ { get; private set; }
        public readonly TonandiUniform[] Uniforms;

        readonly TonandiUniform _clock = new TonandiUniform("_Clock");
        readonly TonandiUniform _audio = new TonandiUniform("_Audio");
        readonly TonandiUniform _center = new TonandiUniform("_Center");
        readonly TonandiUniform _pulse = new TonandiUniform("_Pulse", PulseSlots);
        readonly TonandiUniform _touch = new TonandiUniform("_Touch");
        readonly TonandiUniform _axon = new TonandiUniform("_Axon", Filaments / 4);

        readonly TonandiEvents _pulses = new TonandiEvents(PulseSlots);
        float _time, _sinceIdle, _spark, _wobble, _offsetX, _offsetY, _offsetZ, _touchAge = 100f;
        float _thump, _sinceThump = 10f; // whole-net swell on a kick, 0..1, at most about three a second
        int _rim, _idle;
        bool _pinched;

        public NeuralVeilSim()
        {
            Uniforms = new[] { _clock, _audio, _center, _pulse, _touch, _axon };
            Scatter();
            Link();
            Measure();
            PickHubs();
            GrowAxons();
        }

        /// <summary>The net's resting shape: a draped dish, its edges curving away from the viewer.</summary>
        internal static float Dish(float x, float y)
        {
            float u = x / HalfWidth;
            float v = y / HalfHeight;
            return 0.34f * u * u + 0.16f * v * v - 0.14f + 0.055f * Sin(x * 6.2f + y * 1.6f);
        }

        void Scatter()
        {
            AddNode(0f, 0f, Dish(0f, 0f));
            for (int tryAt = 0; tryAt < 6000 && NodeCount < MaxNodes; tryAt++)
            {
                float x = (Hash(tryAt * 3 + 1) * 2f - 1f) * HalfWidth;
                float y = (Hash(tryAt * 3 + 2) * 2f - 1f) * HalfHeight;
                float u = x / HalfWidth, v = y / HalfHeight;
                if (u * u + v * v > 1f) continue;
                // Cells crowd toward the centre and thin out toward the rim, so the net has a dense heart and an airy edge.
                float spacing = 0.108f + 0.052f * (u * u + v * v);
                bool clear = true;
                for (int i = 0; i < NodeCount && clear; i++)
                {
                    float dx = Node[i * 3] - x, dy = Node[i * 3 + 1] - y;
                    clear = dx * dx + dy * dy > spacing * spacing;
                }

                if (clear) AddNode(x, y, Dish(x, y) + (Hash(tryAt * 3 + 3) - 0.5f) * 0.14f);
            }
        }

        void AddNode(float x, float y, float z)
        {
            Node[NodeCount * 3] = x;
            Node[NodeCount * 3 + 1] = y;
            Node[NodeCount * 3 + 2] = z;
            NodeCount++;
        }

        internal float Gap(int a, int b)
        {
            float dx = Node[a * 3] - Node[b * 3];
            float dy = Node[a * 3 + 1] - Node[b * 3 + 1];
            float dz = Node[a * 3 + 2] - Node[b * 3 + 2];
            return Sqrt(dx * dx + dy * dy + dz * dz);
        }

        void Link()
        {
            for (int a = 0; a < NodeCount; a++)
            {
                int first = -1, second = -1, third = -1;
                float d1 = float.MaxValue, d2 = float.MaxValue, d3 = float.MaxValue;
                for (int b = 0; b < NodeCount; b++)
                {
                    if (a == b) continue;
                    float d = Gap(a, b);
                    if (d < d1) { d3 = d2; third = second; d2 = d1; second = first; d1 = d; first = b; }
                    else if (d < d2) { d3 = d2; third = second; d2 = d; second = b; }
                    else if (d < d3) { d3 = d; third = b; }
                }

                Connect(a, first);
                Connect(a, second);
                if (d3 < 0.24f) Connect(a, third);
            }

            // Join any island to the net, so a pulse from the centre reaches every cell.
            var reached = new bool[NodeCount];
            while (true)
            {
                Array.Clear(reached, 0, reached.Length);
                reached[0] = true;
                bool grew = true;
                while (grew)
                {
                    grew = false;
                    for (int e = 0; e < EdgeCount; e++)
                    {
                        if (reached[EdgeA[e]] == reached[EdgeB[e]]) continue;
                        reached[EdgeA[e]] = reached[EdgeB[e]] = true;
                        grew = true;
                    }
                }

                int from = -1, to = -1;
                float best = float.MaxValue;
                for (int a = 0; a < NodeCount; a++)
                {
                    if (!reached[a]) continue;
                    for (int b = 0; b < NodeCount; b++)
                    {
                        if (reached[b] || Gap(a, b) >= best) continue;
                        best = Gap(a, b);
                        from = a;
                        to = b;
                    }
                }

                if (from < 0) return;
                Connect(from, to);
            }
        }

        void Connect(int a, int b)
        {
            if (b < 0 || EdgeCount >= EdgeA.Length) return;
            int low = Math.Min(a, b), high = Math.Max(a, b);
            for (int e = 0; e < EdgeCount; e++)
            {
                if (EdgeA[e] == low && EdgeB[e] == high) return;
            }

            EdgeA[EdgeCount] = low;
            EdgeB[EdgeCount] = high;
            EdgeCount++;
        }

        /// <summary>Path length along the links from each source cell to every other.</summary>
        void Measure()
        {
            int left = 0, right = 0, top = 0;
            for (int i = 0; i < NodeCount; i++)
            {
                if (Node[i * 3] < Node[left * 3]) left = i;
                if (Node[i * 3] > Node[right * 3]) right = i;
                if (Node[i * 3 + 1] > Node[top * 3 + 1]) top = i;
            }

            int[] sources = { 0, left, right, top };
            for (int s = 0; s < Sources; s++)
            {
                for (int i = 0; i < NodeCount; i++) Distance[i * Sources + s] = 100f;
                Distance[sources[s] * Sources + s] = 0f;
                bool changed = true;
                while (changed)
                {
                    changed = false;
                    for (int e = 0; e < EdgeCount; e++)
                    {
                        int a = EdgeA[e], b = EdgeB[e];
                        float gap = Gap(a, b);
                        if (Distance[a * Sources + s] + gap < Distance[b * Sources + s] - 1e-4f)
                        {
                            Distance[b * Sources + s] = Distance[a * Sources + s] + gap;
                            changed = true;
                        }
                        else if (Distance[b * Sources + s] + gap < Distance[a * Sources + s] - 1e-4f)
                        {
                            Distance[a * Sources + s] = Distance[b * Sources + s] + gap;
                            changed = true;
                        }
                    }
                }
            }
        }

        void PickHubs()
        {
            float[] wantX = { 0f, 0.55f, -0.55f, 0.48f, -0.5f, 0.05f };
            float[] wantY = { 0f, 0.31f, 0.29f, -0.34f, -0.32f, 0.52f };
            for (int h = 0; h < Blobs; h++)
            {
                float best = float.MaxValue;
                for (int i = 0; i < NodeCount; i++)
                {
                    float dx = Node[i * 3] - wantX[h], dy = Node[i * 3 + 1] - wantY[h];
                    if (dx * dx + dy * dy >= best) continue;
                    best = dx * dx + dy * dy;
                    Hub[h] = i;
                }
            }
        }

        /// <summary>
        /// Long tracts between the hub cells and out to the rim, arching in front of the net. Each starts at a
        /// hub; it ends at another hub, or (negative) at the rim in the direction of that many degrees.
        /// </summary>
        void GrowAxons()
        {
            int[] from = { 0, 0, 0, 1, 2, 5, 5, 1, 2, 3, 4, 3 };
            int[] to = { -360, 4, 5, 3, 4, 1, 2, -8, -188, -295, -245, 4 };
            float[] bows = { 0.14f, 0.18f, -0.22f, 0.3f, -0.3f, 0.26f, -0.26f, -0.2f, -0.2f, 0.18f, -0.18f, 0.22f };
            for (int i = 0; i < Filaments; i++)
            {
                int start = Hub[from[i]];
                AxonNode[i] = start;
                float ax = Node[start * 3], ay = Node[start * 3 + 1];
                float x, y;
                if (to[i] >= 0)
                {
                    x = Node[Hub[to[i]] * 3];
                    y = Node[Hub[to[i]] * 3 + 1];
                }
                else
                {
                    float angle = -to[i] / 360f * Tau;
                    float cx = Cos(angle), cy = Sin(angle);
                    float edge = 1f / Sqrt(cx * cx / (HalfWidth * HalfWidth) + cy * cy / (HalfHeight * HalfHeight));
                    float reach = i == 0 ? 0.96f : edge;
                    x = cx * reach;
                    y = cy * reach;
                }

                float mx = (ax + x) * 0.5f - (y - ay) * bows[i];
                float my = (ay + y) * 0.5f + (x - ax) * bows[i];
                AxonA[i * 3] = ax;
                AxonA[i * 3 + 1] = ay;
                AxonA[i * 3 + 2] = Node[start * 3 + 2] - 0.02f;
                AxonC[i * 3] = x;
                AxonC[i * 3 + 1] = y;
                AxonC[i * 3 + 2] = Dish(x, y) - 0.04f;
                AxonB[i * 3] = mx;
                AxonB[i * 3 + 1] = my;
                AxonB[i * 3 + 2] = Dish(mx, my) - 0.2f;
                float dx = x - ax, dy = y - ay, dz = AxonC[i * 3 + 2] - AxonA[i * 3 + 2];
                AxonLength[i] = Sqrt(dx * dx + dy * dy + dz * dz);
            }
        }

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _time = Wrap(_time + dt);
            _wobble = features.Silent ? 0f : features.Energy;
            if (features.TrebleBeat) _spark = (_spark + 1f) % 64f;

            _pulses.Advance(dt);
            // The whole net swells on a kick and settles in about a fifth of a second. The lock-out keeps it under three a second.
            _sinceThump += dt;
            _thump = Math.Max(0f, _thump - 4.5f * dt);
            if (features.Beat && _sinceThump >= 0.34f)
            {
                _sinceThump = 0f;
                _thump = 0.6f + 0.4f * CoreMath.Clamp01(features.BeatStrength);
            }

            if (features.Beat) _pulses.Add(0.6f + 0.4f * CoreMath.Clamp01(features.BeatStrength), 0);
            if (features.MidBeat)
            {
                _rim = (_rim + 1) % 3;
                _pulses.Add(0.62f, 1 + _rim);
            }

            _sinceIdle += dt;
            if (features.Silent && _sinceIdle > 1.8f)
            {
                _sinceIdle = 0f;
                _idle++;
                _pulses.Add(0.38f, (int)(Hash(_idle) * Sources) % Sources);
            }

            float bob = Sin(_time * 0.7f) * 0.025f;
            float restY = RestY + bob;
            CreatureHand hand = CreatureHands.Nearest(primary, secondary, 0f, restY, 0f);
            float pull = 0f;
            float tx = 0f, ty = 0f, tz = 0f;
            if (hand.Active)
            {
                float d = Sqrt(CreatureHands.Dist2(hand, 0f, restY, 0f));
                if (d < HandRadius)
                {
                    pull = 0.7f * (1f - d / HandRadius) * CreatureHands.Weight(hand);
                    // A share of the way to the hand, never past it.
                    tx = hand.X * pull;
                    ty = (hand.Y - restY) * pull;
                    tz = hand.Z * pull;
                }
            }

            _offsetX = Follow(_offsetX, tx, dt, 0.06f);
            _offsetY = Follow(_offsetY, ty, dt, 0.06f);
            _offsetZ = Follow(_offsetZ, tz, dt, 0.06f);
            CenterX = _offsetX;
            CenterY = restY + _offsetY;
            CenterZ = _offsetZ;
            HandResponse = pull;

            bool pinched = hand.Active && hand.Pinching;
            _touchAge += dt;
            if (pinched && !_pinched && pull > 0f)
            {
                _touchAge = 0f;
                _touch.Set(hand.X - CenterX, hand.Y - CenterY, hand.Z - CenterZ, 0f);
            }

            _pinched = pinched;
            _touch.Values[3] = _touchAge;

            _center.Set(CenterX, CenterY, CenterZ, 0.025f + 0.075f * _wobble);
            _clock.Set(_time, _spark, _thump, _wobble);
            _audio.Set(features.Bass, features.Mid, features.Treble, features.TrebleHit);
            _pulses.Write(_pulse);

            float reachSum = 0f;
            for (int i = 0; i < Filaments; i++)
            {
                float reach = Math.Min(AxonLength[i], 0.3f * AxonLength[i] + XrDeviceBudget.VeilLength * features.Treble);
                float f = reach / AxonLength[i];
                _axon.Pack(i, f);
                reachSum += reach;
                int o = i * 6;
                float x = AxonA[i * 3], y = AxonA[i * 3 + 1], z = AxonA[i * 3 + 2];
                Pose(ref x, ref y, ref z);
                FilamentLines[o] = x;
                FilamentLines[o + 1] = y;
                FilamentLines[o + 2] = z;
                Bezier(AxonA, AxonB, AxonC, i, f, out x, out y, out z, out _, out _, out _);
                Pose(ref x, ref y, ref z);
                FilamentLines[o + 3] = x;
                FilamentLines[o + 4] = y;
                FilamentLines[o + 5] = z;
            }

            SpectrumResponse = reachSum / Filaments;

            for (int b = 0; b < Blobs; b++)
            {
                int n = Hub[b];
                float x = Node[n * 3], y = Node[n * 3 + 1], z = Node[n * 3 + 2];
                Pose(ref x, ref y, ref z);
                BlobPos[b * 3] = x;
                BlobPos[b * 3 + 1] = y;
                BlobPos[b * 3 + 2] = z;
                BlobScale[b] = (b == 0 ? 0.12f : 0.08f) * (1f + 0.3f * features.BassHit);
            }
        }

        /// <summary>The same slow ripple, kick swell and offset the shader applies.</summary>
        void Pose(ref float x, ref float y, ref float z)
        {
            z += _center.Values[3] * Sin(x * 3f + _time * 1.2f) * Cos(y * 2.4f - _time * 0.8f);
            float swell = 1f + 0.035f * _thump;
            x = x * swell + CenterX;
            y = y * swell + CenterY;
            z += CenterZ;
        }
    }
}
