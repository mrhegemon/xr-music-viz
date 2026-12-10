using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Helpers shared by the hanging sculptures and flowers: Crystal Drops, Helix Lanterns, Pendulum Crown,
    /// Lotus Canopy and Chroma Flower. Nothing here allocates once a visual has been built.
    /// </summary>
    static class MobileKit
    {
        public const float Turn = Mathf.PI * 2f;

        /// <summary>
        /// A palette colour for something that has to stay visible: dark stops (Mono's grey, a deep blue)
        /// are lifted until their brightest channel reaches <paramref name="floor"/>.
        /// </summary>
        public static Color Tone(Palette palette, float t, float floor = 0.65f)
        {
            Color c = palette.Sample(Mathf.Clamp01(t));
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (peak < floor)
            {
                float lift = floor / Mathf.Max(peak, 0.05f);
                c.r *= lift;
                c.g *= lift;
                c.b *= lift;
            }

            c.a = 1f;
            return c;
        }

        /// <summary>Brightness without touching alpha.</summary>
        public static Color Lit(Color c, float level) => new Color(c.r * level, c.g * level, c.b * level, c.a);

        /// <summary>Toward white, for the hottest light.</summary>
        public static Color Pale(Color c, float amount) => Color.Lerp(c, Color.white, amount);

        /// <summary>A colour for a shader array, which Unity does not convert: linear, with a value in w.</summary>
        public static Vector4 Linear(Color c, float w)
        {
            Color l = CreatureDraw.ToVertex(c);
            return new Vector4(l.r, l.g, l.b, w);
        }

        /// <summary>0 at the start of a circle and 1 half way round, so a spectrum laid on it has no seam.</summary>
        public static float Mirror(float turn)
        {
            turn = Mathf.Repeat(turn, 1f);
            return turn < 0.5f ? turn * 2f : 2f - turn * 2f;
        }

        public static float Follow(float value, float target, float dt, float attack, float release)
        {
            float tau = target > value ? attack : release;
            return value + (target - value) * (1f - Mathf.Exp(-dt / tau));
        }

        /// <summary>
        /// The level of a slice of the spectrum, lifted toward the top, where there is always less of it, so the
        /// parts of a sculpture that listen to the highs still move.
        /// </summary>
        public static float Heard(AudioFeatures features, float from, float to) =>
            Mathf.Clamp01(VisualUtil.BandRange(features, from, to) * (1f + 0.3f * from + 1.5f * from * from));

        public static float Bell(float distance, float width)
        {
            float x = distance / width;
            return Mathf.Exp(-x * x);
        }

        /// <summary>A damped spring pulled to zero, sub-stepped so a long frame cannot blow it up.</summary>
        public static void Spring(ref float x, ref float speed, float hz, float damping, float dt)
        {
            float w = Turn * hz;
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt * w * 4f));
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                speed += (-w * w * x - 2f * damping * w * speed) * h;
                x += speed * h;
            }
        }

        /// <summary>One point in the float triplet buffer a <see cref="RibbonMesh"/> reads.</summary>
        public static void Put(float[] buffer, int point, Vector3 p)
        {
            int o = point * 3;
            buffer[o] = p.x;
            buffer[o + 1] = p.y;
            buffer[o + 2] = p.z;
        }

        /// <summary>Recolours one point of a strand already written into a <see cref="RibbonMesh"/>.</summary>
        public static void Tint(RibbonMesh ribbon, int pointsPerLine, int polyline, int point, Color color)
        {
            int i = (polyline * pointsPerLine + point) * 2;
            Color c = CreatureDraw.ToVertex(color);
            ribbon.Colors[i] = c;
            ribbon.Colors[i + 1] = c;
        }

        /// <summary>A material for one of this batch's shaders, or null (and an error) if it is missing.</summary>
        public static Material ShaderMaterial(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader != null) return new Material(shader) { name = shaderName };
            Debug.LogError("XrMusicViz: shader " + shaderName + " is missing.");
            return null;
        }

        public static MeshRenderer AddMesh(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }
    }

    /// <summary>A small repeatable random stream that allocates nothing.</summary>
    struct MobileRandom
    {
        uint _state;

        public MobileRandom(uint seed) => _state = seed == 0u ? 1u : seed;

        /// <summary>0 up to, but not including, 1.</summary>
        public float Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (_state & 0xFFFFFF) / 16777216f;
        }

        public float Range(float from, float to) => from + (to - from) * Next();

        public int Index(int count) => Mathf.Min(count - 1, (int)(Next() * count));
    }

    /// <summary>A fixed pool of drifting sparks, drawn through a visual's halos.</summary>
    sealed class MoteField
    {
        struct Mote
        {
            public Vector3 At, Velocity;
            public Color Color;
            public float Age, Life, Size;
        }

        readonly Mote[] _motes;
        int _next;

        public MoteField(int capacity) => _motes = new Mote[capacity];

        public void Spawn(Vector3 at, Vector3 velocity, Color color, float size, float life)
        {
            _motes[_next] = new Mote { At = at, Velocity = velocity, Color = color, Size = size, Life = life };
            _next = (_next + 1) % _motes.Length;
        }

        /// <summary>Moves every live mote (positions are in <paramref name="space"/>) and queues its halo.</summary>
        public void Step(float dt, float drag, Vector3 pull, Transform space, GlowHalos halos, float strength)
        {
            float keep = Mathf.Exp(-drag * dt);
            for (int i = 0; i < _motes.Length; i++)
            {
                ref Mote mote = ref _motes[i];
                if (mote.Age >= mote.Life) continue;
                mote.Age += dt;
                mote.Velocity = mote.Velocity * keep + pull * dt;
                mote.At += mote.Velocity * dt;
                float k = Mathf.Clamp01(mote.Age / mote.Life);
                Color c = mote.Color;
                c.a = strength * Mathf.Min(1f, k * 8f) * (1f - k * k);
                halos.Add(space.TransformPoint(mote.At), mote.Size * (1f - 0.35f * k), c);
            }
        }
    }

    /// <summary>
    /// How far a flower should be open: the energy of the last few seconds against what has been usual over
    /// about eight, with some regard to how loud that is, so it opens into a chorus and draws in for a breakdown.
    /// </summary>
    struct BloomMeter
    {
        float _usual, _spread;
        bool _started;

        public float Read(AudioFeatures features, float dt)
        {
            float energy = features.Energy;
            if (!_started)
            {
                _usual = energy;
                _spread = 0.04f;
                _started = true;
            }

            float k = 1f - Mathf.Exp(-dt / 8f);
            _usual += (energy - _usual) * k;
            _spread += (Mathf.Abs(energy - _usual) - _spread) * k;
            if (features.Silent) return 0.4f;
            float relative = Mathf.Clamp01(0.5f + (energy - _usual) / Mathf.Max(0.16f, 3.5f * _spread));
            float absolute = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.75f, energy));
            return Mathf.Clamp01(0.08f + 0.92f * (0.6f * relative + 0.4f * absolute));
        }
    }
}
