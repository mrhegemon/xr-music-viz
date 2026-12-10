using UnityEngine;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Soft additive halos drawn as one particle system (one draw call). Callers push
    /// world-space points each frame between Begin and End. Gives bright tips and orbs the
    /// blurred bloom of the Tónandi references without a post-process pass, which passthrough
    /// devices cannot afford.
    /// </summary>
    public sealed class GlowHalos
    {
        readonly ParticleSystem _ps;
        readonly ParticleSystem.Particle[] _buf;
        readonly Material _mat;
        int _count;

        public int Capacity => _buf.Length;
        public int Count => _count;
        public Material Material => _mat;

        /// <summary>Additive soft-dot material (procedural, no texture). Caller owns it.</summary>
        public static Material SoftMaterial(Material fallback)
        {
            Shader s = Shader.Find("XrMusicViz/SoftGlow");
            if (s == null) return VisualUtil.AdditiveMaterial(fallback);
            return new Material(s) { name = "Soft Glow" };
        }

        public GlowHalos(Transform parent, string name, Material fallback, int capacity)
        {
            _mat = SoftMaterial(fallback);
            _buf = new ParticleSystem.Particle[capacity];
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = capacity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            var em = _ps.emission;
            em.enabled = false;
            var shape = _ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.applyActiveColorSpace = true;
            r.sortingFudge = -10f; // draw after the wires so the bloom sits over them
        }

        public void Begin() => _count = 0;

        /// <summary>Queue a halo. Alpha scales its strength; colour is hushed like the wires.</summary>
        public void Add(Vector3 worldPos, float size, Color color)
        {
            if (_count >= _buf.Length || size <= 0f) return;
            Color c = CreatureDraw.Hush(color);
            c.a = Mathf.Clamp01(color.a);
            ref var p = ref _buf[_count++];
            p.position = worldPos;
            p.velocity = Vector3.zero;
            p.startSize = size;
            p.startColor = c;
            p.startLifetime = 10f;
            p.remainingLifetime = 10f;
            p.rotation = 0f;
        }

        public void End()
        {
            _ps.SetParticles(_buf, _count);
            if (!_ps.isPlaying) _ps.Play();
        }

        public void Teardown() => Release(_mat);

        /// <summary>Destroy a material from SoftMaterial, never the shared fallback.</summary>
        public static void Release(Material m)
        {
            if (m != null && m.name == "Soft Glow") CreatureDraw.DestroyOwned(m);
        }
    }
}
