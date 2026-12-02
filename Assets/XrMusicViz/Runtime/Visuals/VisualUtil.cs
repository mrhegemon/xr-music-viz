using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Shared builders for chandelier visuals (primitives, lines, particles, color).</summary>
    public static class VisualUtil
    {
        public static readonly int ColorId = Shader.PropertyToID("_Color");
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static void StripCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);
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

        static Material _lineMaterial;

        public static Material LineMaterial(Material fallback)
        {
            if (_lineMaterial != null) return _lineMaterial;
            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Legacy Shaders/Particles/Alpha Blended Premultiply");
            if (s == null) return fallback;
            _lineMaterial = new Material(s) { name = "Chandelier Line" };
            return _lineMaterial;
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

        public static Material ParticleMaterial(Material fallback)
        {
            Shader s = Shader.Find("Particles/Standard Unlit");
            if (s == null) s = Shader.Find("Legacy Shaders/Particles/Additive");
            if (s == null) return fallback;
            var m = new Material(s) { name = "Chandelier Particles" };
            if (m.HasProperty("_Mode")) { /* ignore */ }
            return m;
        }
    }
}
