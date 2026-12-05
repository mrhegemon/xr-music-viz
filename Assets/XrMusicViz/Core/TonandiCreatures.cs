using System;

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
        /// <summary>True for a tracked XR hand, which draws by presence. Mouse and controllers draw on pinch.</summary>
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

        public static bool IsDrawing(CreatureHand hand)
        {
            return hand.Active && (hand.Pinching || hand.Direct);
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

    /// <summary>Hanging filament meadow. Bass sways, mids flutter, a nearby hand parts the blades.</summary>
    public sealed class FilamentMeadowSim
    {
        public const int Columns = XrDeviceBudget.MeadowColumns;
        public const int Rows = XrDeviceBudget.MeadowRows;
        public const int Filaments = Columns * Rows;
        public const int Segments = XrDeviceBudget.MeadowSegments;
        public const int Stalks = XrDeviceBudget.MeadowStalks;

        public readonly float[] Points = new float[Filaments * Segments * 3];
        public readonly float[] StalkPoints = new float[Stalks * Segments * 3];
        public readonly float[] Levels = new float[Filaments];
        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public float MoteRate { get; private set; }
        float _phase;

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _phase += dt * (0.85f + 2.4f * features.Bass);
            float lengthSum = 0f;
            float pushMax = 0f;
            for (int i = 0; i < Filaments; i++)
            {
                int col = i % Columns;
                int row = i / Columns;
                // Scatter off the grid: a lattice reads as man-made, a jittered clump reads as growth.
                float h0 = Hash(i * 3 + 1), h1 = Hash(i * 3 + 2), h2 = Hash(i * 3 + 3);
                float u = (col + 0.5f + (h0 - 0.5f) * 0.95f) / Columns;
                float v = (row + 0.5f + (h1 - 0.5f) * 0.95f) / Rows;
                float x = (u - 0.5f) * XrDeviceBudget.MeadowExtentX;
                float z = (v - 0.5f) * XrDeviceBudget.MeadowExtentZ;
                // Clumps: denser, longer tufts where low-frequency noise is high.
                float clump = 0.5f + 0.5f * (float)Math.Sin(x * 1.3f + 0.7f) * (float)Math.Cos(z * 1.7f - 0.3f);
                float band = CreatureHands.SampleBand(features, (u + v) * 0.5f);
                int wave = (i * 5) % features.Waveform.Length;
                float waveBend = features.Waveform[wave] * 0.04f;
                float genes = 0.55f + 0.9f * h2 * (0.4f + 0.6f * clump);
                float length = (0.1f + 0.48f * features.Bass + 0.36f * band + 0.14f * features.Mid) * 1.7f * genes;
                // Wind: two travelling waves across the field, so gusts roll through instead of every blade nodding together.
                float gust = (float)Math.Sin(_phase * 1.3f - x * 0.9f - z * 0.35f) + 0.5f * (float)Math.Sin(_phase * 2.1f + z * 1.4f - x * 0.2f + h0 * 6f);
                float sway = gust * (0.03f + 0.14f * features.Bass);
                float flutter = (float)Math.Sin(_phase * 4.2f + h1 * 12f) * (0.015f + 0.09f * features.Mid) + waveBend;
                float leanX = (h0 - 0.5f) * 0.18f;
                float leanZ = (h1 - 0.5f) * 0.18f;
                float pushX = 0f;
                float pushZ = 0f;
                float pushMag = Part(x, z, primary, secondary, ref pushX, ref pushZ);
                for (int s = 0; s < Segments; s++)
                {
                    float t = s / (float)(Segments - 1);
                    float curve = t * t;
                    int o = (i * Segments + s) * 3;
                    Points[o] = x + (sway + pushX + leanX) * curve;
                    Points[o + 1] = -0.05f - length * t + (pushMag * 0.6f) * curve;
                    Points[o + 2] = z + (flutter + pushZ + leanZ) * curve;
                }

                Levels[i] = band * (0.6f + 0.4f * h2);
                lengthSum += length;
                if (pushMag > pushMax) pushMax = pushMag;
            }

            for (int s = 0; s < Stalks; s++)
            {
                float hs = Hash(1000 + s);
                float ang = s / (float)Stalks * (float)(Math.PI * 2.0) + 0.4f + (hs - 0.5f) * 0.4f;
                float rad = 1.2f + (s % 3) * 0.55f + hs * 0.3f;
                float sx = (float)Math.Cos(ang) * rad;
                float sz = (float)Math.Sin(ang) * rad * 0.72f;
                float length = (0.7f + 1.35f * features.Mid + 0.4f * features.Bass) * (0.75f + 0.5f * hs);
                float sway = (float)Math.Sin(_phase * 1.1f + s) * (0.08f + 0.2f * features.Bass);
                // Fiddlehead: the last third curls back on itself; the curl opens with the mids.
                float curl = (2.4f - 1.6f * features.Mid) * (0.7f + 0.6f * hs);
                float dirX = (float)Math.Cos(ang + 1.3f), dirZ = (float)Math.Sin(ang + 1.3f);
                for (int p = 0; p < Segments; p++)
                {
                    float t = p / (float)(Segments - 1);
                    float bend = t > 0.6f ? (t - 0.6f) / 0.4f : 0f;
                    float a = bend * curl;
                    float r = length * 0.18f;
                    int o = (s * Segments + p) * 3;
                    StalkPoints[o] = sx + sway * t * t + dirX * r * (float)Math.Sin(a);
                    StalkPoints[o + 1] = -0.05f - length * Math.Min(t, 0.6f) / 0.6f * 0.82f - r * (1f - (float)Math.Cos(a)) * -1f;
                    StalkPoints[o + 2] = sz + dirZ * r * (float)Math.Sin(a);
                }
            }

            SpectrumResponse = lengthSum / Filaments;
            HandResponse = pushMax;
            MoteRate = 40f + 320f * features.Treble + (features.Beat || features.TrebleBeat ? 140f : 0f);
        }

        static float Hash(int n)
        {
            unchecked
            {
                uint h = (uint)n * 2654435761u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float Part(float x, float z, CreatureHand primary, CreatureHand secondary, ref float pushX, ref float pushZ)
        {
            CreatureHand hand = CreatureHands.Nearest(primary, secondary, x, -0.2f, z);
            if (!hand.Active) return 0f;
            float dx = x - hand.X;
            float dz = z - hand.Z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            const float radius = 0.55f;
            if (d >= radius) return 0f;
            float fall = 1f - d / radius;
            fall *= fall;
            if (d < 1e-4f)
            {
                dx = 1f;
                dz = 0f;
                d = 1f;
            }

            float mag = fall * 0.22f * CreatureHands.Weight(hand) * (hand.Pinching ? 1.25f : 1f);
            pushX = dx / d * mag;
            pushZ = dz / d * mag;
            return mag;
        }
    }

    /// <summary>Branching coral with a beat-pulsed ground ring and floating seeds.</summary>
    public sealed class CrimsonBranchSim
    {
        public const int Bones = 16;
        public const int Joints = Bones + 1;
        public const int RingPoints = 40;
        public const int Seeds = 4;
        public const int Nodes = 8;

        public readonly float[] BoneLines = new float[Bones * 2 * 3];
        public readonly float[] Ring = new float[RingPoints * 3];
        public readonly float[] SeedPos = new float[Seeds * 3];
        public readonly float[] NodePos = new float[Nodes * 3];
        public readonly float[] NodeLevel = new float[Nodes];
        public readonly float[] JointsPos = new float[Joints * 3];
        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public float RingRadius { get; private set; }
        public float SeedSpin { get; private set; }
        float _phase;

        static readonly int[] Parent =
        {
            0, 1, 2, 1, 1, 1, 2, 2, 2, 3, 3, 4, 4, 7, 5, 8
        };

        static readonly int[] NodeJoint = { 3, 4, 5, 6, 7, 8, 10, 12 };

        static readonly float[] Dir =
        {
            0f, 1f, 0f,
            0f, 1f, 0f,
            0f, 1f, 0f,
            0.86f, 0.48f, 0.16f,
            -0.72f, 0.58f, 0.28f,
            0.15f, 0.42f, -0.88f,
            0.90f, 0.38f, -0.22f,
            -0.80f, 0.42f, -0.18f,
            0.05f, 0.62f, 0.78f,
            0.45f, 0.82f, 0.32f,
            -0.50f, 0.78f, -0.28f,
            0.55f, 0.42f, 0.70f,
            0.20f, 0.85f, -0.45f,
            0.62f, 0.28f, 0.55f,
            -0.48f, 0.55f, 0.48f,
            -0.35f, 0.70f, -0.55f
        };

        static readonly float[] RestLen =
        {
            0.28f, 0.24f, 0.22f, 0.36f, 0.34f, 0.32f, 0.38f, 0.34f,
            0.30f, 0.22f, 0.20f, 0.18f, 0.16f, 0.17f, 0.16f, 0.15f
        };

        static readonly float[] BandT =
        {
            0.05f, 0.10f, 0.15f, 0.28f, 0.32f, 0.36f, 0.48f, 0.52f,
            0.55f, 0.70f, 0.74f, 0.80f, 0.84f, 0.88f, 0.90f, 0.94f
        };

        readonly float[] _restX = new float[Bones];
        readonly float[] _restY = new float[Bones];
        readonly float[] _restZ = new float[Bones];

        public CrimsonBranchSim()
        {
            for (int i = 0; i < Bones; i++)
            {
                float x = Dir[i * 3];
                float y = Dir[i * 3 + 1];
                float z = Dir[i * 3 + 2];
                CreatureHands.Normalize(ref x, ref y, ref z);
                _restX[i] = x;
                _restY[i] = y;
                _restZ[i] = z;
            }
        }

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _phase += dt * (0.4f + 1.4f * features.Treble + 0.6f * features.Mid);
            JointsPos[0] = 0f;
            JointsPos[1] = XrDeviceBudget.BranchRootY;
            JointsPos[2] = 0f;
            float lengthSum = 0f;
            float bendMax = 0f;

            for (int i = 0; i < Bones; i++)
            {
                int parent = Parent[i];
                float px = JointsPos[parent * 3];
                float py = JointsPos[parent * 3 + 1];
                float pz = JointsPos[parent * 3 + 2];
                float band = CreatureHands.SampleBand(features, BandT[i]);
                float scale = 0.62f + 0.95f * (0.65f * features.Mid + 0.35f * band);
                float len = RestLen[i] * XrDeviceBudget.BranchScale * scale;
                float dx = _restX[i];
                float dy = _restY[i];
                float dz = _restZ[i];
                CreatureHand hand = CreatureHands.Nearest(primary, secondary, px, py, pz);
                float bend = 0f;
                if (hand.Active)
                {
                    float hx = hand.X - px;
                    float hy = hand.Y - py;
                    float hz = hand.Z - pz;
                    float dist = (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
                    const float radius = XrDeviceBudget.BranchHandRadius;
                    if (dist < radius && dist > 1e-4f)
                    {
                        float fall = (1f - dist / radius);
                        fall *= fall * CreatureHands.Weight(hand);
                        float ix = hx / dist;
                        float iy = hy / dist;
                        float iz = hz / dist;
                        dx = dx * (1f - fall) + ix * fall;
                        dy = dy * (1f - fall) + iy * fall;
                        dz = dz * (1f - fall) + iz * fall;
                        CreatureHands.Normalize(ref dx, ref dy, ref dz);
                        float dot = _restX[i] * dx + _restY[i] * dy + _restZ[i] * dz;
                        bend = 1f - CoreMath.Clamp(dot, -1f, 1f);
                    }
                }

                if (bend > bendMax) bendMax = bend;
                int child = i + 1;
                JointsPos[child * 3] = px + dx * len;
                JointsPos[child * 3 + 1] = py + dy * len;
                JointsPos[child * 3 + 2] = pz + dz * len;
                int o = i * 6;
                BoneLines[o] = px;
                BoneLines[o + 1] = py;
                BoneLines[o + 2] = pz;
                BoneLines[o + 3] = JointsPos[child * 3];
                BoneLines[o + 4] = JointsPos[child * 3 + 1];
                BoneLines[o + 5] = JointsPos[child * 3 + 2];
                lengthSum += len;
            }

            RingRadius = XrDeviceBudget.BranchRing * (1f + features.Pulse * 0.28f + (features.Beat ? 0.12f : 0f));
            float ringY = XrDeviceBudget.BranchRootY;
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i / (float)RingPoints * (float)(Math.PI * 2.0);
                int o = i * 3;
                Ring[o] = (float)Math.Cos(a) * RingRadius;
                Ring[o + 1] = ringY;
                Ring[o + 2] = (float)Math.Sin(a) * RingRadius;
            }

            SeedSpin = _phase;
            float orbit = 1.05f + 0.55f * features.Treble;
            for (int i = 0; i < Seeds; i++)
            {
                float a = _phase * 0.7f + i * 1.57f;
                SeedPos[i * 3] = (float)Math.Cos(a) * orbit;
                SeedPos[i * 3 + 1] = XrDeviceBudget.BranchRootY + 0.95f + (float)Math.Sin(_phase + i) * 0.12f + features.Treble * 0.2f;
                SeedPos[i * 3 + 2] = (float)Math.Sin(a) * orbit * 0.72f;
            }

            for (int i = 0; i < Nodes; i++)
            {
                int joint = NodeJoint[i];
                NodePos[i * 3] = JointsPos[joint * 3];
                NodePos[i * 3 + 1] = JointsPos[joint * 3 + 1];
                NodePos[i * 3 + 2] = JointsPos[joint * 3 + 2];
                NodeLevel[i] = CreatureHands.SampleBand(features, BandT[Math.Min(Bones - 1, joint)]);
            }

            SpectrumResponse = lengthSum / Bones;
            HandResponse = bendMax;
        }
    }

    /// <summary>Four radial organisms, each driven by a quarter of the log bands.</summary>
    public sealed class TendrilQuartetSim
    {
        public const int Creatures = 4;
        public const int Tendrils = XrDeviceBudget.QuartetTendrils;
        public const int Segments = 3;

        public readonly float[] Points = new float[Creatures * Tendrils * Segments * 3];
        public readonly float[] Core = new float[Creatures * 3];
        public readonly float[] GroupEnergy = new float[Creatures];
        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }

        public static readonly float[] CenterX = { -XrDeviceBudget.QuartetSpreadX, XrDeviceBudget.QuartetSpreadX, -XrDeviceBudget.QuartetSpreadX, XrDeviceBudget.QuartetSpreadX };
        public static readonly float[] CenterY = { -0.2f, -0.2f, -0.2f, -0.2f };
        public static readonly float[] CenterZ = { XrDeviceBudget.QuartetSpreadZ, XrDeviceBudget.QuartetSpreadZ, -XrDeviceBudget.QuartetSpreadZ, -XrDeviceBudget.QuartetSpreadZ };

        float _phase;

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _phase += dt * (0.5f + features.Loudness);
            float lengthSum = 0f;
            int lengthCount = 0;
            float bestAlign = 0f;

            for (int c = 0; c < Creatures; c++)
            {
                float energy = CreatureHands.BandGroup(features, c, Creatures);
                float shaped = c switch
                {
                    0 => energy * 0.7f + features.Bass * 0.3f,
                    1 => energy * 0.75f + features.Mid * 0.25f,
                    2 => energy * 0.75f + features.Mid * 0.25f,
                    _ => energy * 0.7f + features.Treble * 0.3f
                };
                GroupEnergy[c] = shaped;
                float length = 0.22f + XrDeviceBudget.QuartetReach * shaped;
                float cx = CenterX[c];
                float cy = CenterY[c];
                float cz = CenterZ[c];
                Core[c * 3] = cx;
                Core[c * 3 + 1] = cy;
                Core[c * 3 + 2] = cz;

                CreatureHand hand = CreatureHands.Nearest(primary, secondary, cx, cy, cz);
                float align = 0f;
                int influenced = 0;
                for (int t = 0; t < Tendrils; t++)
                {
                    float u = Tendrils <= 1 ? 0f : t / (float)(Tendrils - 1);
                    Direction(c, t, u, out float dx, out float dy, out float dz);
                    if (hand.Active)
                    {
                        float hx = hand.X - cx;
                        float hy = hand.Y - cy;
                        float hz = hand.Z - cz;
                        float dist = (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
                        const float radius = XrDeviceBudget.QuartetHandRadius;
                        if (dist < radius && dist > 1e-4f)
                        {
                            float fall = (1f - dist / radius);
                            fall *= fall * 0.85f * CreatureHands.Weight(hand);
                            float ix = hx / dist;
                            float iy = hy / dist;
                            float iz = hz / dist;
                            dx = dx * (1f - fall) + ix * fall;
                            dy = dy * (1f - fall) + iy * fall;
                            dz = dz * (1f - fall) + iz * fall;
                            CreatureHands.Normalize(ref dx, ref dy, ref dz);
                            align += dx * ix + dy * iy + dz * iz;
                            influenced++;
                        }
                    }

                    float curl = (float)Math.Sin(_phase * 2f + t * 0.8f + c) * (0.04f + 0.08f * features.Mid);
                    for (int s = 0; s < Segments; s++)
                    {
                        float w = s / (float)(Segments - 1);
                        float reach = length * w;
                        int o = ((c * Tendrils + t) * Segments + s) * 3;
                        Points[o] = cx + dx * reach + (c == 1 ? curl * w : 0f);
                        Points[o + 1] = cy + dy * reach;
                        Points[o + 2] = cz + dz * reach + (c == 1 ? curl * 0.5f * w : 0f);
                    }

                    lengthSum += length;
                    lengthCount++;
                }

                if (influenced > 0)
                {
                    float mean = align / influenced;
                    if (mean > bestAlign) bestAlign = mean;
                }
            }

            SpectrumResponse = lengthCount == 0 ? 0f : lengthSum / lengthCount;
            HandResponse = bestAlign;
        }

        static void Direction(int creature, int tendril, float u, out float x, out float y, out float z)
        {
            float ang;
            switch (creature)
            {
                case 0:
                    ang = tendril / (float)Tendrils * (float)(Math.PI * 2.0);
                    x = (float)Math.Cos(ang);
                    y = 0.18f;
                    z = (float)Math.Sin(ang);
                    break;
                case 1:
                    ang = tendril / (float)Tendrils * (float)(Math.PI * 2.0) + 0.2f;
                    x = (float)Math.Cos(ang);
                    y = 0.35f * (float)Math.Sin(tendril * 1.7f);
                    z = (float)Math.Sin(ang);
                    break;
                case 2:
                    ang = tendril / (float)Tendrils * (float)(Math.PI * 2.0);
                    x = (float)Math.Cos(ang) * 0.55f;
                    y = -0.85f;
                    z = (float)Math.Sin(ang) * 0.55f;
                    break;
                default:
                    ang = -0.9f + u * 1.8f;
                    x = (float)Math.Cos(ang);
                    y = -0.15f + u * 0.2f;
                    z = (float)Math.Sin(ang);
                    break;
            }

            CreatureHands.Normalize(ref x, ref y, ref z);
        }
    }

    /// <summary>Stroke left by a hand, controller pinch, or mouse button. Audio thickens and sparks it.</summary>
    public sealed class LumenTrailSim
    {
        public const int Capacity = XrDeviceBudget.TrailCapacity;
        public const int WispPoints = 12;

        public readonly float[] Stroke = new float[Capacity * 3];
        public readonly float[] Wisp = new float[WispPoints * 3];
        public int Count { get; private set; }
        public float Width { get; private set; }
        public float SparkRate { get; private set; }
        public float ColorT { get; private set; }
        public float HeadX { get; private set; }
        public float HeadY { get; private set; }
        public float HeadZ { get; private set; }
        public float SpectrumResponse => Width;
        public float HandResponse => Count;
        float _phase;
        bool _hasLast;
        float _lastX, _lastY, _lastZ;

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _phase += dt * (0.8f + 2f * features.Loudness);
            Width = 0.01f + 0.07f * features.Rms + 0.02f * features.Loudness + (features.Beat ? 0.012f * features.BeatStrength : 0f);
            ColorT = CoreMath.Clamp01(features.Centroid);
            SparkRate = 6f + 80f * features.Treble + (features.Beat ? 48f : 0f) + features.Flux * 20f;
            CreatureHand pen = CreatureHands.DrawingPen(primary, secondary);
            if (pen.Active)
            {
                bool far = !_hasLast || Dist2(pen.X, pen.Y, pen.Z, _lastX, _lastY, _lastZ) > 0.0004f;
                if (far) Push(pen.X, pen.Y, pen.Z);
                HeadX = pen.X;
                HeadY = pen.Y;
                HeadZ = pen.Z;
                if (pen.Pinching) SparkRate += 36f;
            }
            else if (Count > 0)
            {
                int o = (Count - 1) * 3;
                HeadX = Stroke[o];
                HeadY = Stroke[o + 1];
                HeadZ = Stroke[o + 2];
            }
            else
            {
                HeadX = Wisp[0];
                HeadY = Wisp[1];
                HeadZ = Wisp[2];
            }

            for (int i = 0; i < WispPoints; i++)
            {
                float u = i / (float)(WispPoints - 1);
                float a = _phase + u * 4.2f;
                int wave = (i * 9) % features.Waveform.Length;
                float wobble = features.Waveform[wave] * 0.08f;
                int o = i * 3;
                Wisp[o] = (float)Math.Sin(a) * (0.28f + features.Mid * 0.12f);
                Wisp[o + 1] = -0.28f + (float)Math.Sin(a * 2f) * 0.08f + wobble;
                Wisp[o + 2] = (float)Math.Cos(a * 0.8f) * (0.18f + features.Bass * 0.08f);
            }

            if (!pen.Active && Count == 0)
            {
                HeadX = Wisp[(WispPoints - 1) * 3];
                HeadY = Wisp[(WispPoints - 1) * 3 + 1];
                HeadZ = Wisp[(WispPoints - 1) * 3 + 2];
            }
        }

        void Push(float x, float y, float z)
        {
            if (Count == Capacity)
            {
                Array.Copy(Stroke, 3, Stroke, 0, (Capacity - 1) * 3);
                Count = Capacity - 1;
            }

            int o = Count * 3;
            Stroke[o] = x;
            Stroke[o + 1] = y;
            Stroke[o + 2] = z;
            Count++;
            _hasLast = true;
            _lastX = x;
            _lastY = y;
            _lastZ = z;
        }

        static float Dist2(float ax, float ay, float az, float bx, float by, float bz)
        {
            float dx = ax - bx;
            float dy = ay - by;
            float dz = az - bz;
            return dx * dx + dy * dy + dz * dz;
        }
    }

    /// <summary>Triangulated wire sheet. Spectrum raises it; a pointer pushes, a pinch pulls higher.</summary>
    public sealed class WireTerrainSim
    {
        public const int Width = XrDeviceBudget.WireWidth;
        public const int Height = XrDeviceBudget.WireHeight;
        public const int Vertices = Width * Height;

        public readonly float[] Positions = new float[Vertices * 3];
        public readonly float[] AudioHeight = new float[Vertices];
        public readonly int[] LineIndices;
        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public float SparkRate { get; private set; }
        float _phase;

        public WireTerrainSim()
        {
            int horiz = (Width - 1) * Height;
            int vert = Width * (Height - 1);
            int diag = (Width - 1) * (Height - 1);
            LineIndices = new int[(horiz + vert + diag) * 2];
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

                    if (x < Width - 1 && z < Height - 1)
                    {
                        LineIndices[w++] = id;
                        LineIndices[w++] = id + Width + 1;
                    }
                }
            }
        }

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _phase += dt * (0.7f + 1.5f * features.Loudness);
            float sum = 0f;
            float maxExtra = 0f;
            const float extentX = XrDeviceBudget.WireExtentX;
            const float extentZ = XrDeviceBudget.WireExtentZ;
            for (int z = 0; z < Height; z++)
            {
                float v = z / (float)(Height - 1);
                for (int x = 0; x < Width; x++)
                {
                    float u = x / (float)(Width - 1);
                    float px = (u - 0.5f) * extentX;
                    float pz = (v - 0.5f) * extentZ;
                    float band = CreatureHands.SampleBand(features, u);
                    int wave = ((x * 3 + z * 5) % features.Waveform.Length);
                    float ripple = (float)Math.Sin(_phase * 2f + x * 0.45f + z * 0.35f) * features.Mid * 0.05f;
                    ripple += features.Waveform[wave] * 0.03f * features.Bass;
                    float audio = 0.02f + band * 0.5f + features.Bass * 0.06f + ripple;
                    if (audio < 0f) audio = 0f;
                    float extra = Lift(px, pz, primary) + Lift(px, pz, secondary);
                    int id = z * Width + x;
                    AudioHeight[id] = audio;
                    if (extra > maxExtra) maxExtra = extra;
                    int o = id * 3;
                    Positions[o] = px;
                    Positions[o + 1] = -0.55f + audio + extra;
                    Positions[o + 2] = pz;
                    sum += audio;
                }
            }

            SpectrumResponse = sum / Vertices;
            HandResponse = maxExtra;
            SparkRate = 4f + 40f * features.Flux + (features.Beat ? 30f : 0f) + features.Treble * 20f;
        }

        static float Lift(float x, float z, CreatureHand hand)
        {
            if (!hand.Active) return 0f;
            float dx = x - hand.X;
            float dz = z - hand.Z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            const float radius = XrDeviceBudget.WireHandRadius;
            if (d >= radius) return 0f;
            float fall = 1f - d / radius;
            fall *= fall;
            float amount = hand.Pinching ? 0.85f : 0.28f;
            return fall * amount * CreatureHands.Weight(hand);
        }
    }

    /// <summary>Hovering membrane with internal filaments. Treble feeds the filaments; a hand draws it closer.</summary>
    public sealed class NeuralVeilSim
    {
        public const int Blobs = 6;
        public const int Filaments = XrDeviceBudget.VeilFilaments;

        public readonly float[] BlobPos = new float[Blobs * 3];
        public readonly float[] BlobScale = new float[Blobs];
        public readonly float[] FilamentLines = new float[Filaments * 2 * 3];
        public readonly float[] RestOffsetX = { 0f, 0.22f, -0.2f, 0.16f, -0.12f, 0.02f };
        public readonly float[] RestOffsetY = { 0f, 0.06f, 0.04f, -0.05f, -0.02f, 0.08f };
        public readonly float[] RestOffsetZ = { 0f, 0.08f, 0.12f, -0.16f, 0.18f, -0.1f };
        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public float CenterX { get; private set; }
        public float CenterY { get; private set; }
        public float CenterZ { get; private set; }
        public float MoteRate { get; private set; }
        float _phase;

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _phase += dt * (0.45f + 0.8f * features.Loudness);
            float bob = (float)Math.Sin(_phase) * 0.045f;
            float restX = 0f;
            float restY = -0.18f + bob;
            float restZ = 0f;
            CreatureHand hand = CreatureHands.Nearest(primary, secondary, restX, restY, restZ);
            float pull = 0f;
            float ox = 0f;
            float oy = 0f;
            float oz = 0f;
            if (hand.Active)
            {
                float hx = hand.X - restX;
                float hy = hand.Y - restY;
                float hz = hand.Z - restZ;
                float dist = (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
                const float radius = XrDeviceBudget.VeilHandRadius;
                if (dist < radius && dist > 1e-4f)
                {
                    float fall = 1f - dist / radius;
                    pull = fall * 0.85f * CreatureHands.Weight(hand) * (hand.Pinching ? 1.15f : 1f);
                    ox = hx / dist * pull;
                    oy = hy / dist * pull;
                    oz = hz / dist * pull;
                }
            }

            CenterX = restX + ox;
            CenterY = restY + oy;
            CenterZ = restZ + oz;
            float body = 0.85f + 0.35f * features.Bass + 0.15f * features.Loudness;
            for (int i = 0; i < Blobs; i++)
            {
                float spread = XrDeviceBudget.VeilBody;
                BlobPos[i * 3] = CenterX + RestOffsetX[i] * body * spread;
                BlobPos[i * 3 + 1] = CenterY + RestOffsetY[i] * body * spread;
                BlobPos[i * 3 + 2] = CenterZ + RestOffsetZ[i] * body * spread;
                BlobScale[i] = (i == 0 ? 0.55f : 0.38f) * body * 1.4f;
            }

            float lengthSum = 0f;
            for (int i = 0; i < Filaments; i++)
            {
                float ang = i / (float)Filaments * (float)(Math.PI * 2.0);
                float elev = -0.25f + (i % 5) * 0.12f;
                float dx = (float)Math.Cos(ang);
                float dy = elev;
                float dz = (float)Math.Sin(ang);
                CreatureHands.Normalize(ref dx, ref dy, ref dz);
                int wave = (i * 7) % features.Waveform.Length;
                float flutter = features.Waveform[wave] * 0.06f;
                float length = 0.32f + XrDeviceBudget.VeilLength * features.Treble + flutter;
                if (length < 0.05f) length = 0.05f;
                int o = i * 6;
                FilamentLines[o] = CenterX;
                FilamentLines[o + 1] = CenterY;
                FilamentLines[o + 2] = CenterZ;
                FilamentLines[o + 3] = CenterX + dx * length;
                FilamentLines[o + 4] = CenterY + dy * length;
                FilamentLines[o + 5] = CenterZ + dz * length;
                lengthSum += length;
            }

            SpectrumResponse = lengthSum / Filaments;
            HandResponse = pull;
            MoteRate = 10f + 70f * features.Treble + features.Flux * 24f + (features.TrebleBeat ? 30f : 0f);
        }
    }
}
