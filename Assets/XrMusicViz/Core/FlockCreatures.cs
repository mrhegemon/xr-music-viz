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
    /// A school of small organisms. Each step mixes separation, alignment, and cohesion,
    /// then the music changes the speed and how tightly they hold together.
    /// A nearby hand scatters them. A pinch draws them in.
    /// </summary>
    public sealed class CreatureFlockSim
    {
        public readonly FlockStyle Style;
        public readonly int Count;
        public readonly int Tail;
        public readonly float Bound;
        public readonly float[] Points;
        public readonly float[] Level;
        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public float Spread { get; private set; }
        public float Alignment { get; private set; }

        readonly float[] _px;
        readonly float[] _py;
        readonly float[] _pz;
        readonly float[] _vx;
        readonly float[] _vy;
        readonly float[] _vz;
        readonly float[] _sx;
        readonly float[] _sy;
        readonly float[] _sz;
        float _time;

        public CreatureFlockSim(FlockStyle style)
        {
            Style = style;
            switch (style)
            {
                case FlockStyle.School:
                    Count = 36;
                    Tail = 6;
                    Bound = 2.15f;
                    break;
                case FlockStyle.Kite:
                    Count = 24;
                    Tail = 5;
                    Bound = 2.6f;
                    break;
                case FlockStyle.Firefly:
                    Count = 40;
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
            _px = new float[Count];
            _py = new float[Count];
            _pz = new float[Count];
            _vx = new float[Count];
            _vy = new float[Count];
            _vz = new float[Count];
            _sx = new float[Count];
            _sy = new float[Count];
            _sz = new float[Count];
            for (int i = 0; i < Count; i++)
            {
                float u = Hash(i * 3 + 1);
                float v = Hash(i * 3 + 2);
                float w = Hash(i * 3 + 3);
                float ang = u * 6.28318f;
                float elev = (v - 0.5f) * (style == FlockStyle.Kite ? 0.4f : 1.4f);
                float rad = 0.25f + w * (Bound * 0.45f);
                _px[i] = (float)Math.Cos(ang) * rad;
                _py[i] = elev * 0.35f;
                _pz[i] = (float)Math.Sin(ang) * rad;
                _vx[i] = (Hash(i + 11) - 0.5f) * 0.4f;
                _vy[i] = (Hash(i + 17) - 0.5f) * 0.15f;
                _vz[i] = (Hash(i + 23) - 0.5f) * 0.4f;
            }
        }

        public void Tick(AudioFeatures features, CreatureHand primary, CreatureHand secondary, float dt)
        {
            if (dt < 0.001f) dt = 0.001f;
            if (dt > 0.05f) dt = 0.05f;
            _time += dt;

            float bass = features != null ? features.Bass : 0f;
            float mid = features != null ? features.Mid : 0f;
            float treble = features != null ? features.Treble : 0f;
            float pulse = features != null ? features.Pulse : 0f;
            bool beat = features != null && features.Beat;
            float maxSpeed = 0.55f + bass * 1.7f + pulse * 0.35f;
            float alignWeight = 0.8f + mid * 1.6f;
            float cohereWeight = 0.55f + mid * 0.8f + bass * 0.45f;
            float separateWeight = 0.9f + treble * 1.5f;
            float neighbor = 0.7f;
            float separateDistance = 0.22f;
            float tailLength = 0.18f;
            if (Style == FlockStyle.School)
            {
                alignWeight *= 1.45f;
                neighbor = 0.95f;
                tailLength = 0.42f;
                maxSpeed *= 1.15f;
            }
            else if (Style == FlockStyle.Kite)
            {
                neighbor = 1.15f;
                separateDistance = 0.38f;
                tailLength = 0.55f;
                maxSpeed *= 0.9f;
            }
            else if (Style == FlockStyle.Firefly)
            {
                maxSpeed *= 0.42f;
                alignWeight *= 0.65f;
                separateDistance = 0.16f;
                tailLength = 0.08f;
            }
            else
            {
                neighbor = 0.58f;
                separateDistance = 0.16f;
                cohereWeight *= 1.25f;
            }

            float neighbor2 = neighbor * neighbor;
            float handPush = 0f;
            for (int i = 0; i < Count; i++)
            {
                float ax = 0f;
                float ay = 0f;
                float az = 0f;
                float cx = 0f;
                float cy = 0f;
                float cz = 0f;
                float sx = 0f;
                float sy = 0f;
                float sz = 0f;
                int neighbors = 0;
                for (int j = 0; j < Count; j++)
                {
                    if (j == i) continue;
                    float dx = _px[j] - _px[i];
                    float dy = _py[j] - _py[i];
                    float dz = _pz[j] - _pz[i];
                    float d2 = dx * dx + dy * dy + dz * dz;
                    if (d2 > neighbor2 || d2 < 1e-8f) continue;
                    float dist = (float)Math.Sqrt(d2);
                    neighbors++;
                    ax += _vx[j];
                    ay += _vy[j];
                    az += _vz[j];
                    cx += _px[j];
                    cy += _py[j];
                    cz += _pz[j];
                    if (dist < separateDistance)
                    {
                        float push = (separateDistance - dist) / separateDistance;
                        sx -= dx / dist * push;
                        sy -= dy / dist * push;
                        sz -= dz / dist * push;
                    }
                }

                float steerX = 0f;
                float steerY = 0f;
                float steerZ = 0f;
                if (neighbors > 0)
                {
                    ax /= neighbors;
                    ay /= neighbors;
                    az /= neighbors;
                    Normalize(ref ax, ref ay, ref az);
                    cx = cx / neighbors - _px[i];
                    cy = cy / neighbors - _py[i];
                    cz = cz / neighbors - _pz[i];
                    Normalize(ref cx, ref cy, ref cz);
                    steerX += ax * alignWeight + cx * cohereWeight + sx * separateWeight;
                    steerY += ay * alignWeight + cy * cohereWeight + sy * separateWeight;
                    steerZ += az * alignWeight + cz * cohereWeight + sz * separateWeight;
                }

                float origin = (float)Math.Sqrt(_px[i] * _px[i] + _py[i] * _py[i] + _pz[i] * _pz[i]);
                if (origin > Bound)
                {
                    float excess = origin - Bound;
                    steerX -= _px[i] / origin * excess * 3.5f;
                    steerY -= _py[i] / origin * excess * 3.5f;
                    steerZ -= _pz[i] / origin * excess * 3.5f;
                }

                if (Style == FlockStyle.Kite)
                {
                    steerY += -_py[i] * 1.4f;
                }
                else if (Style == FlockStyle.Firefly)
                {
                    steerY += (float)Math.Sin(_time * (1.2f + treble * 3f) + i * 0.7f) * 0.8f;
                }
                else if (Style == FlockStyle.School)
                {
                    steerX += 0.15f;
                }

                if (beat)
                {
                    float bx = _vx[i];
                    float by = _vy[i];
                    float bz = _vz[i];
                    Normalize(ref bx, ref by, ref bz);
                    steerX += bx * 1.4f;
                    steerY += by * 1.4f;
                    steerZ += bz * 1.4f;
                }

                CreatureHand hand = CreatureHands.Nearest(primary, secondary, _px[i], _py[i], _pz[i]);
                if (hand.Active)
                {
                    float hx = _px[i] - hand.X;
                    float hy = _py[i] - hand.Y;
                    float hz = _pz[i] - hand.Z;
                    float hd = (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
                    const float reach = 1.25f;
                    if (hd < reach && hd > 1e-4f)
                    {
                        float fall = 1f - hd / reach;
                        fall *= fall * CreatureHands.Weight(hand);
                        float nx = hx / hd;
                        float ny = hy / hd;
                        float nz = hz / hd;
                        float sign = hand.Pinching ? -1.6f : 2.4f;
                        steerX += nx * sign * fall * 3f;
                        steerY += ny * sign * fall * 3f;
                        steerZ += nz * sign * fall * 3f;
                        if (fall > handPush) handPush = fall;
                    }
                }

                _sx[i] = steerX;
                _sy[i] = steerY;
                _sz[i] = steerZ;
            }

            float speedSum = 0f;
            float alignSum = 0f;
            int alignCount = 0;
            for (int i = 0; i < Count; i++)
            {
                _vx[i] += _sx[i] * dt;
                _vy[i] += _sy[i] * dt;
                _vz[i] += _sz[i] * dt;
                float sp = (float)Math.Sqrt(_vx[i] * _vx[i] + _vy[i] * _vy[i] + _vz[i] * _vz[i]);
                if (sp > maxSpeed && sp > 1e-5f)
                {
                    float scale = maxSpeed / sp;
                    _vx[i] *= scale;
                    _vy[i] *= scale;
                    _vz[i] *= scale;
                    sp = maxSpeed;
                }
                else if (sp < maxSpeed * 0.25f)
                {
                    _vx[i] += 0.02f;
                    sp = maxSpeed * 0.25f;
                }

                _px[i] += _vx[i] * dt;
                _py[i] += _vy[i] * dt;
                _pz[i] += _vz[i] * dt;
                speedSum += sp;

                if (Style == FlockStyle.Firefly)
                {
                    float blink = 0.25f + 0.75f * Math.Abs((float)Math.Sin(_time * (2f + treble * 6f) + i));
                    Level[i] = blink * (0.4f + treble);
                }
                else
                {
                    Level[i] = 0.35f + bass * 0.4f + (i % 5) * 0.05f;
                }
            }

            float meanX = 0f;
            float meanY = 0f;
            float meanZ = 0f;
            for (int i = 0; i < Count; i++)
            {
                meanX += _px[i];
                meanY += _py[i];
                meanZ += _pz[i];
            }

            meanX /= Count;
            meanY /= Count;
            meanZ /= Count;
            float spread = 0f;
            for (int i = 0; i < Count; i++)
            {
                float dx = _px[i] - meanX;
                float dy = _py[i] - meanY;
                float dz = _pz[i] - meanZ;
                spread += (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);

                float nx = 0f;
                float ny = 0f;
                float nz = 0f;
                int near = 0;
                for (int j = 0; j < Count; j++)
                {
                    if (j == i) continue;
                    float ox = _px[j] - _px[i];
                    float oy = _py[j] - _py[i];
                    float oz = _pz[j] - _pz[i];
                    if (ox * ox + oy * oy + oz * oz > neighbor2) continue;
                    nx += _vx[j];
                    ny += _vy[j];
                    nz += _vz[j];
                    near++;
                }

                if (near > 0)
                {
                    Normalize(ref nx, ref ny, ref nz);
                    float ix = _vx[i];
                    float iy = _vy[i];
                    float iz = _vz[i];
                    Normalize(ref ix, ref iy, ref iz);
                    alignSum += ix * nx + iy * ny + iz * nz;
                    alignCount++;
                }

                float tx = -_vx[i];
                float ty = -_vy[i];
                float tz = -_vz[i];
                Normalize(ref tx, ref ty, ref tz);
                for (int s = 0; s < Tail; s++)
                {
                    float u = Tail <= 1 ? 0f : s / (float)(Tail - 1);
                    int o = (i * Tail + s) * 3;
                    Points[o] = _px[i] + tx * tailLength * u;
                    Points[o + 1] = _py[i] + ty * tailLength * u;
                    Points[o + 2] = _pz[i] + tz * tailLength * u;
                }
            }

            SpectrumResponse = speedSum / Count;
            HandResponse = handPush;
            Spread = spread / Count;
            Alignment = alignCount > 0 ? alignSum / alignCount : 0f;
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

        static float Hash(int n)
        {
            float x = (float)Math.Sin(n * 127.1f) * 43758.5453f;
            return x - (float)Math.Floor(x);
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
