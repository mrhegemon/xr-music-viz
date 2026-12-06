using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Shared builders for chandelier visuals (primitives, lines, particles, trails, bloom proxies).</summary>
    public static class VisualUtil
    {
        public static readonly int ColorId = Shader.PropertyToID("_Color");
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public static void StripCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c == null) return;
            if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c);
        }

        public static Renderer PrepRenderer(GameObject go, Material material)
        {
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        public static void SetColor(Renderer renderer, MaterialPropertyBlock block, Color color)
        {
            block.SetColor(ColorId, color);
            block.SetColor(BaseColorId, color);
            // Built-in Unlit ignores emission; still set for shaders that honour it.
            Color emission = color * 1.6f;
            emission.a = color.a;
            block.SetColor(EmissionColorId, emission);
            renderer.SetPropertyBlock(block);
        }

        public static Color Glow(Palette palette, float t, float level)
        {
            Color c = palette.Sample(Mathf.Clamp01(t));
            float gain = 0.2f + 0.8f * Mathf.Clamp01(level);
            c.r = Mathf.Min(1.5f, c.r * gain * 1.35f);
            c.g = Mathf.Min(1.5f, c.g * gain * 1.35f);
            c.b = Mathf.Min(1.5f, c.b * gain * 1.35f);
            c.a = 1f;
            return c;
        }

        /// <summary>
        /// SimpleSpectrum-style colouring: sample the palette by level (value), then boost brightness.
        /// </summary>
        public static Color GlowByLevel(Palette palette, float level)
        {
            float t = Mathf.Clamp01(level);
            return Glow(palette, t, 0.35f + 0.65f * t);
        }

        /// <summary>Picks a band for element i of count without allocating.</summary>
        public static float SampleBand(AudioFeatures features, int i, int count)
        {
            int n = features.BandCount;
            if (n <= 0 || count <= 0) return 0f;
            int idx = (i * n) / count;
            if (idx >= n) idx = n - 1;
            if (idx < 0) idx = 0;
            return features.Bands[idx];
        }

        /// <summary>
        /// Hot emissive colour for bloom-proxy shells / additive particles (HDR-ish values on Unlit).
        /// </summary>
        public static Color Emissive(Palette palette, float t, float level, float boost = 2.2f)
        {
            Color c = Glow(palette, t, level);
            c.r = Mathf.Min(3.5f, c.r * boost);
            c.g = Mathf.Min(3.5f, c.g * boost);
            c.b = Mathf.Min(3.5f, c.b * boost);
            c.a = Mathf.Clamp01(0.35f + level);
            return c;
        }

        static Material _lineMaterial;
        static Material _additiveMaterial;
        static Material _particleMaterial;

        public static Material LineMaterial(Material fallback)
        {
            if (_lineMaterial != null) return _lineMaterial;
            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Legacy Shaders/Particles/Alpha Blended Premultiply");
            if (s == null) return fallback;
            _lineMaterial = new Material(s) { name = "Chandelier Line" };
            return _lineMaterial;
        }

        /// <summary>Additive unlit material used as a bloom / emissive proxy (passthrough-safe).</summary>
        public static Material AdditiveMaterial(Material fallback)
        {
            if (_additiveMaterial != null) return _additiveMaterial;
            Shader s = Shader.Find("Particles/Standard Unlit");
            if (s == null) s = Shader.Find("Legacy Shaders/Particles/Additive");
            if (s == null) s = Shader.Find("Mobile/Particles/Additive");
            if (s == null) return fallback;
            _additiveMaterial = new Material(s) { name = "Chandelier Additive" };
            // Prefer additive colour mode when the particle shader exposes it (Unity Particles/Standard Unlit).
            if (_additiveMaterial.HasProperty("_ColorMode"))
                _additiveMaterial.SetFloat("_ColorMode", 1f);
            return _additiveMaterial;
        }

        public static LineRenderer MakeLine(Transform parent, string name, Material material, float width, int points)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = LineMaterial(material);
            lr.positionCount = points;
            lr.useWorldSpace = false;
            lr.loop = false;
            lr.widthMultiplier = width;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.textureMode = LineTextureMode.Stretch;
            lr.colorGradient = new Gradient();
            return lr;
        }

        /// <summary>Unity TrailRenderer for moving tips / beads (cheap motion trails).</summary>
        public static TrailRenderer MakeMotionTrail(Transform parent, string name, Material material, float width, float time)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            TrailRenderer tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = LineMaterial(material);
            tr.time = time;
            tr.widthMultiplier = width;
            tr.minVertexDistance = 0.02f;
            tr.autodestruct = false;
            tr.emitting = true;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.numCapVertices = 2;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            return tr;
        }

        public static ParticleSystem MakeGlowParticles(Transform parent, string name, Material material, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = 2.2f;
            main.startSize = 0.04f;
            main.startSpeed = 0.05f;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startColor = Color.white;

            var emission = ps.emission;
            emission.rateOverTime = max * 0.35f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = g;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        /// <summary>
        /// Richer particle FX: size fade, optional ribbon trails, upward drift — used as bloom sparkle / cascade.
        /// </summary>
        public static ParticleSystem MakeRichParticles(
            Transform parent,
            string name,
            Material material,
            int max,
            bool trails = true,
            float lifetime = 1.6f)
        {
            ParticleSystem ps = MakeGlowParticles(parent, name, material, max);
            var main = ps.main;
            main.startLifetime = lifetime;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.09f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.35f);
            main.gravityModifier = -0.02f;
            main.scalingMode = ParticleSystemScalingMode.Local;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.2f, 1f, 0f));

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            // All three axes must share a curve mode or Unity logs an error every frame.
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.15f, 0.05f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            if (trails)
            {
                var particleTrails = ps.trails;
                particleTrails.enabled = true;
                particleTrails.lifetime = 0.35f;
                particleTrails.ratio = 0.55f;
                particleTrails.widthOverTrail = 0.4f;
                particleTrails.dieWithParticles = true;
                particleTrails.minVertexDistance = 0.03f;
                particleTrails.mode = ParticleSystemTrailMode.PerParticle;
                particleTrails.textureMode = ParticleSystemTrailTextureMode.Stretch;

                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                renderer.trailMaterial = material;
            }

            return ps;
        }

        /// <summary>
        /// Soft additive sphere shells that read as bloom around a core (no URP post required).
        /// </summary>
        public static Renderer[] MakeBloomShells(Transform parent, Material material, int count, float baseScale)
        {
            var shells = new Renderer[count];
            for (int i = 0; i < count; i++)
            {
                GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                shell.name = $"Bloom Shell {i}";
                StripCollider(shell);
                Transform t = shell.transform;
                t.SetParent(parent, false);
                float s = baseScale * (1f + i * 0.55f);
                t.localScale = Vector3.one * s;
                shells[i] = PrepRenderer(shell, material);
            }
            return shells;
        }

        public static Material ParticleMaterial(Material fallback)
        {
            if (_particleMaterial != null) return _particleMaterial;
            Shader s = Shader.Find("Particles/Standard Unlit");
            if (s == null) s = Shader.Find("Legacy Shaders/Particles/Additive");
            if (s == null) return fallback;
            _particleMaterial = new Material(s) { name = "Chandelier Particles" };
            return _particleMaterial;
        }

        public static Material CreateOwnedParticleMaterial(Material fallback)
        {
            Material shared = ParticleMaterial(fallback);
            if (shared == fallback) return fallback;
            return new Material(shared) { name = "Chandelier Particles Owned" };
        }
    }

    /// <summary>
    /// Ring-buffer of past polylines used to draw fading feedback-style afterimage trails (MilkDrop-inspired, CPU).
    /// Affordable: few history frames × modest point counts.
    /// </summary>
    public sealed class FeedbackTrailField
    {
        readonly LineRenderer[] _layers;
        readonly Vector3[][] _history;
        readonly int _points;
        int _write;
        int _filled;

        public FeedbackTrailField(Transform parent, Material material, int history, int points, float width)
        {
            history = Mathf.Max(2, history);
            _points = Mathf.Max(2, points);
            _layers = new LineRenderer[history];
            _history = new Vector3[history][];
            for (int i = 0; i < history; i++)
            {
                _history[i] = new Vector3[_points];
                _layers[i] = VisualUtil.MakeLine(parent, $"Feedback {i}", material, width, _points);
                _layers[i].loop = true;
            }
        }

        public void Push(Vector3[] frame, Color headColor)
        {
            if (frame == null || frame.Length < _points) return;
            Vector3[] slot = _history[_write];
            for (int i = 0; i < _points; i++) slot[i] = frame[i];
            _write = (_write + 1) % _history.Length;
            if (_filled < _history.Length) _filled++;

            for (int age = 0; age < _filled; age++)
            {
                int idx = (_write - 1 - age + _history.Length * 4) % _history.Length;
                float fade = 1f - age / (float)_filled;
                LineRenderer lr = _layers[age];
                lr.SetPositions(_history[idx]);
                Color c = headColor;
                c.a = fade * fade;
                c.r *= 0.55f + 0.45f * fade;
                c.g *= 0.55f + 0.45f * fade;
                c.b *= 0.55f + 0.45f * fade;
                lr.startColor = c;
                lr.endColor = c;
                lr.widthMultiplier = 0.008f + 0.028f * fade;
            }

            for (int age = _filled; age < _layers.Length; age++)
            {
                Color clear = new Color(0f, 0f, 0f, 0f);
                _layers[age].startColor = clear;
                _layers[age].endColor = clear;
            }
        }
    }
}
