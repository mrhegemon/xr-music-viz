using System;

namespace XrMusicViz.Core
{
    /// <summary>
    /// A starling-style murmuration: each mote chases a point on a wandering leader path, delayed by
    /// its place in the flock, plus a slow swirl field. The delay stretches the flock into the
    /// curling ribbon seen in Tónandi rather than a uniform cloud. Bass speeds the leader,
    /// beats breathe the flock wider, and a hand pulls the leader toward it.
    /// </summary>
    public sealed class MurmurationSim
    {
        public const int Count = XrDeviceBudget.MurmurationMotes;
        public readonly float[] Pos = new float[Count * 3];
        public readonly float[] Vel = new float[Count * 3];
        readonly float[] _seed = new float[Count * 4];
        float _clock;
        float _breath;
        public float Spread { get; private set; }

        public MurmurationSim()
        {
            for (int i = 0; i < Count; i++)
            {
                for (int k = 0; k < 4; k++) _seed[i * 4 + k] = Hash(i * 4 + k + 7);
                Pos[i * 3] = (_seed[i * 4] - 0.5f) * 2f;
                Pos[i * 3 + 1] = -1.2f + _seed[i * 4 + 1];
                Pos[i * 3 + 2] = (_seed[i * 4 + 2] - 0.5f) * 2f;
            }
        }

        public void Tick(AudioFeatures f, CreatureHand primary, CreatureHand secondary, float dt)
        {
            _clock += dt * (0.35f + 0.9f * f.Bass + 0.3f * f.Mid);
            _breath = Lerp(_breath, f.Beat ? 1f : 0f, f.Beat ? 0.6f : dt * 1.5f);
            CreatureHand hand = primary.Active ? primary : secondary;
            float pull = hand.Active ? CreatureHands.Weight(hand) : 0f;
            float width = 0.18f + 0.35f * f.Treble + 0.4f * _breath;
            float spreadSum = 0f;

            for (int i = 0; i < Count; i++)
            {
                int o = i * 3, s = i * 4;
                // Place in the flock is a delay along the leader's path: the flock becomes a ribbon.
                float lag = _seed[s] * 1.6f;
                Leader(_clock - lag, out float lx, out float ly, out float lz);
                if (pull > 0f)
                {
                    lx = Lerp(lx, hand.X, pull * 0.6f);
                    ly = Lerp(ly, hand.Y, pull * 0.6f);
                    lz = Lerp(lz, hand.Z, pull * 0.6f);
                }

                // Offset in a twisting cross-section so the ribbon has thickness and folds.
                float twist = _clock * 1.7f + lag * 3.1f;
                float r = width * (0.3f + 0.7f * _seed[s + 1]);
                float a = _seed[s + 2] * 6.2832f + twist;
                float tx = lx + (float)Math.Cos(a) * r;
                float ty = ly + (float)Math.Sin(a) * r * 0.6f;
                float tz = lz + (float)Math.Sin(a + 1.1f) * r;

                // Swirl so individuals eddy instead of sliding rigidly.
                float px = Pos[o], py = Pos[o + 1], pz = Pos[o + 2];
                float sx = (float)Math.Sin(py * 2.3f + _clock) - (float)Math.Cos(pz * 1.9f);
                float sy = (float)Math.Sin(pz * 2.1f - _clock * 0.7f) * 0.5f;
                float sz = (float)Math.Cos(px * 2.2f + _clock * 0.8f) - (float)Math.Sin(py * 1.7f);

                float k = 3.2f + 2.5f * _seed[s + 3];
                float ax = (tx - px) * k + sx * 0.6f;
                float ay = (ty - py) * k + sy * 0.6f;
                float az = (tz - pz) * k + sz * 0.6f;
                float damp = (float)Math.Exp(-dt * 2.2f);
                Vel[o] = Vel[o] * damp + ax * dt;
                Vel[o + 1] = Vel[o + 1] * damp + ay * dt;
                Vel[o + 2] = Vel[o + 2] * damp + az * dt;
                Pos[o] += Vel[o] * dt;
                Pos[o + 1] += Vel[o + 1] * dt;
                Pos[o + 2] += Vel[o + 2] * dt;
                float dx = Pos[o] - lx, dy = Pos[o + 1] - ly, dz = Pos[o + 2] - lz;
                spreadSum += (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            }

            Spread = spreadSum / Count;
        }

        /// <summary>Leader wanders a looping, never-repeating knot through the upper grove.</summary>
        static void Leader(float t, out float x, out float y, out float z)
        {
            x = 2.2f * (float)Math.Sin(t * 0.53f) + 0.7f * (float)Math.Sin(t * 1.31f + 1f);
            y = -1.0f + 0.45f * (float)Math.Sin(t * 0.77f + 2f) + 0.2f * (float)Math.Sin(t * 1.9f);
            z = 1.4f * (float)Math.Sin(t * 0.41f + 0.5f) + 0.5f * (float)Math.Cos(t * 1.13f);
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * (t < 0f ? 0f : (t > 1f ? 1f : t));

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
    }
}
