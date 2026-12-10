using UnityEngine;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Soft additive halos for Feedback Trail Vortex and Particle Cascade Canopy: the same look and cost as
    /// <see cref="GlowHalos"/> (one particle system, one draw call), but the particles live in the visual's own
    /// space. A halo therefore stays on its tip or nozzle when the stage is dragged, scaled or re-posed after the
    /// last Tick, where world-space halos stay behind for a frame. Callers push root-local points between Begin and
    /// End; sizes are in the visual's own metres.
    /// </summary>
    sealed class VortexCascadeHalos
    {
        readonly ParticleSystem _ps;
        readonly ParticleSystem.Particle[] _buf;
        readonly Material _mat;
        int _count;

        public VortexCascadeHalos(Transform parent, string name, Material fallback, int capacity)
        {
            _mat = GlowHalos.SoftMaterial(fallback);
            _buf = new ParticleSystem.Particle[capacity];
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = capacity;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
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

        /// <summary>Queue a halo at a point in the visual's space. Alpha scales its strength.</summary>
        public void Add(Vector3 localPosition, float size, Color color)
        {
            if (_count >= _buf.Length || size <= 0f) return;
            Color c = CreatureDraw.Hush(color);
            c.a = Mathf.Clamp01(color.a);
            ref var p = ref _buf[_count++];
            p.position = localPosition;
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

        public void Teardown() => GlowHalos.Release(_mat);
    }
}
