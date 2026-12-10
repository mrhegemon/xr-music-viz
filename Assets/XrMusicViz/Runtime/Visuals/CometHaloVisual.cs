using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A small sun with twelve comets on three tilted orbits, drawn as light: each orbit is a luminous band in its own
    /// plane, each comet a bright head in a coma of its own colour, trailing a long curved dust tail that cools from
    /// white-hot to the colour of the tail (with fine streaks of gas drifting down it) and a soft gas tail that points
    /// straight away from the sun. The inner orbit listens to the highs, the middle one to the mids and the wide outer
    /// one to the bass, and each orbit flares, swells and glints with its own band's onsets. A kick throws a shock
    /// front from the sun, a saturated ring with a bright leading edge and a glow trailing inside it, that lights each
    /// orbit as it passes; a mid hit sends beads of light down the middle tails; highs shed sparks and dust glints.
    /// Far pieces are dimmer than near ones, so the three planes read as depth. The whole piece is one mesh placed
    /// by its shader (see XrCometHalo.shader), so the CPU only writes about seventy vectors a frame.
    /// </summary>
    public sealed class CometHaloVisual : VisualBase
    {
        const int Rings = CometHaloMesh.Rings;
        const int PerRing = CometHaloMesh.PerRing;
        const int Comets = CometHaloMesh.Comets;
        const int Shocks = CometHaloMesh.Shocks;
        const int SunLayers = CometHaloMesh.SunLayers;
        const int Beads = 3;
        const float ShockLife = 0.78f;
        const float BeadLife = 0.6f;
        const float ShockGap = 0.34f; // at most 2.9 shock rings a second, under the three-flashes limit
        const float Turn = Mathf.PI * 2f;
        const float LookUp = -15f; // the halo is seen from a little above

        // Inner orbit for the highs, middle for the mids, the wide outer one for the bass. The long axes lie at
        // different angles (outer wide, middle steep, inner diagonal), so together they fill a round frame.
        static readonly float[] Radius = { 0.52f, 0.86f, 1.2f };
        static readonly float[] Speed = { 74f, -56f, 40f };   // degrees a second
        static readonly float[] Roll = { -36f, 62f, 6f };     // where the long axis of the orbit points
        static readonly float[] Lean = { 42f, 50f, 56f };     // how far the orbit leans away from face on
        static readonly float[] ArcScale = { 0.95f, 1.05f, 1f }; // how far a tail sweeps round its orbit
        static readonly float[] ArcMul = { 1f, 0.62f, 0.86f, 0.5f }; // the four tails of an orbit differ, so they do not join up
        static readonly float[] TailWidth = { 2.5f, 1.3f, 1f };      // the small orbits need fatter, brighter tails to read as comets
        static readonly float[] TailGain = { 1.5f, 1.15f, 1f };
        static readonly float[] ArcBase = { 1.15f, 0.85f, 0.8f }; // the inner orbit's tails are long even when the highs are quiet
        static readonly float[] HeadScale = { 1.3f, 1.1f, 1f };
        static readonly float[] BandWidth = { 0.03f, 0.04f, 0.05f };
        static readonly float[] BandFrom = { 0.62f, 0.28f, 0f };
        static readonly float[] BandTo = { 1f, 0.62f, 0.28f };
        static readonly float[] Hue = { 0.97f, 0.45f, 0.06f };
        static readonly float[] TailHue = { 0.72f, 0.70f, 0.30f };
        static readonly float[] GasHue = { 0.90f, 0.78f, 0.66f };

        static readonly int ParamsId = Shader.PropertyToID("_Params");
        static readonly int BeadsId = Shader.PropertyToID("_Beads");
        static readonly int CueId = Shader.PropertyToID("_Cue");
        static readonly int ShockInkId = Shader.PropertyToID("_ShockInk");
        static readonly int OrbitUId = Shader.PropertyToID("_OrbitU");
        static readonly int OrbitWId = Shader.PropertyToID("_OrbitW");
        static readonly int OrbitNId = Shader.PropertyToID("_OrbitN");
        static readonly int OrbitSId = Shader.PropertyToID("_OrbitS");
        static readonly int InkHeadId = Shader.PropertyToID("_InkHead");
        static readonly int InkTailId = Shader.PropertyToID("_InkTail");
        static readonly int InkGasId = Shader.PropertyToID("_InkGas");
        static readonly int InkCoreId = Shader.PropertyToID("_InkCore");
        static readonly int CometAId = Shader.PropertyToID("_CometA");
        static readonly int CometBId = Shader.PropertyToID("_CometB");
        static readonly int ShockId = Shader.PropertyToID("_Shock");
        static readonly int SunAId = Shader.PropertyToID("_SunA");
        static readonly int SunCId = Shader.PropertyToID("_SunC");

        // What the shader reads (see XrCometHalo.shader for the meaning of every component).
        readonly Vector4[] _orbitU = new Vector4[Rings];
        readonly Vector4[] _orbitW = new Vector4[Rings];
        readonly Vector4[] _orbitN = new Vector4[Rings];
        readonly Vector4[] _orbitS = new Vector4[Rings];
        readonly Vector4[] _inkHead = new Vector4[Rings];
        readonly Vector4[] _inkTail = new Vector4[Rings];
        readonly Vector4[] _inkGas = new Vector4[Rings];
        readonly Vector4[] _inkCore = new Vector4[Rings];
        readonly Vector4[] _cometA = new Vector4[Comets];
        readonly Vector4[] _cometB = new Vector4[Comets];
        readonly Vector4[] _shock = new Vector4[Shocks];
        readonly Vector4[] _shockInk = new Vector4[Shocks];
        readonly Vector4[] _sunA = new Vector4[SunLayers];
        readonly Vector4[] _sunC = new Vector4[SunLayers];

        readonly float[] _phase = new float[Rings];
        readonly float[] _radius = new float[Rings];
        readonly float[] _ringLevel = new float[Rings];
        readonly float[] _ringHit = new float[Rings];
        readonly float[] _flare = new float[Rings];
        readonly Vector3[] _u = new Vector3[Rings];
        readonly Vector3[] _w = new Vector3[Rings];
        readonly Vector3[] _n = new Vector3[Rings];
        readonly Color[] _ink = new Color[Rings];

        readonly float[] _level = new float[Comets];
        readonly float[] _jitter = new float[Comets];
        readonly float[] _offset = new float[Comets];
        readonly float[] _lift = new float[Comets];
        readonly Vector3[] _head = new Vector3[Comets];

        readonly float[] _shockAge = new float[Shocks];
        readonly float[] _shockPower = new float[Shocks];
        readonly float[] _beadAge = new float[Beads];

        CometHaloMesh _mesh;
        FlockRandom _random;
        int _nextShock, _nextBead;
        float _time, _bass, _loud, _energy, _quiet, _shed, _sinceShock;

        public override string Name => "Comet Halo";

        // The figure is about 2.9 m wide, 1.7 m tall and 1.4 m deep, wider than a sphere would suggest: the box lets a
        // landscape screen back the camera off by the width and height instead of by the sphere round it.
        public override VisualFraming Framing => new VisualFraming(1.5f, 0f, LookUp, StagePlacement.Floating, 1.4f, 0.9f, 0.7f);

        protected override void OnBuild()
        {
            _random = new FlockRandom(34);
            _time = _bass = _loud = _energy = _quiet = _shed = 0f;
            _sinceShock = 1f;
            _nextShock = _nextBead = 0;
            for (int r = 0; r < Rings; r++)
            {
                _phase[r] = r * 1.9f;
                _ringLevel[r] = 0f;
                _ringHit[r] = 0f;
                _radius[r] = Radius[r];
            }

            for (int i = 0; i < Comets; i++)
            {
                _level[i] = 0f;
                _jitter[i] = _random.Range(-0.2f, 0.2f);
                _offset[i] = _random.Range(-0.028f, 0.028f);
                _lift[i] = _random.Range(-0.06f, 0.06f);
                _head[i] = Vector3.zero;
            }

            for (int s = 0; s < Shocks; s++)
            {
                _shockAge[s] = 10f;
                _shockPower[s] = 0f;
                _shock[s] = Vector4.zero;
                _shockInk[s] = Vector4.zero;
            }

            for (int b = 0; b < Beads; b++) _beadAge[b] = 10f;

            _mesh = new CometHaloMesh("Comet Halo", Root, Context.BarMaterial,
                new Bounds(Vector3.zero, new Vector3(2.7f, 1.6f, 1.9f)), 34u);
            _mesh.Material.SetVector(CueId, new Vector4(0.62f, 1.18f, 0f, 0f));
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_mesh == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _time += dt;

            bool silent = features.Silent;
            float bassHit = silent ? 0f : features.BassHit;
            float midHit = silent ? 0f : features.MidHit;
            float trebleHit = silent ? 0f : features.TrebleHit;
            _bass = FlockGlow.Follow(_bass, silent ? 0f : features.Bass, dt, 0.06f, 0.3f);
            _loud = FlockGlow.Follow(_loud, silent ? 0f : features.Loudness, dt, 0.4f, 0.4f);
            _energy = FlockGlow.Follow(_energy, silent ? 0f : features.Energy, dt, 0.7f, 0.9f);
            _quiet = FlockGlow.Follow(_quiet, silent ? 1f : 0f, dt, 1.2f, 0.3f);

            // Each orbit answers its own band: the inner one the highs, the middle one the mids, the outer one the kick.
            _ringHit[0] = trebleHit;
            _ringHit[1] = midHit;
            _ringHit[2] = bassHit;

            _sinceShock += dt;
            if (!silent && features.Beat && _sinceShock >= ShockGap)
            {
                _sinceShock = 0f;
                _shockAge[_nextShock] = 0f;
                _shockPower[_nextShock] = 0.65f + 0.35f * Mathf.Clamp01(features.BeatStrength);
                _nextShock = (_nextShock + 1) % Shocks;
            }

            if (!silent && features.MidBeat)
            {
                _beadAge[_nextBead] = 0f;
                _nextBead = (_nextBead + 1) % Beads;
            }

            UpdateOrbits(palette, bassHit, dt);
            UpdateShocks(palette, dt);
            UpdateComets(features, silent, bassHit, dt);
            UpdateSun(bassHit, trebleHit);
            UpdateSparks(features, silent, trebleHit, dt);
            Upload(trebleHit, midHit, bassHit);
        }

        protected override void OnTeardown()
        {
            _mesh?.Destroy();
            _mesh = null;
        }

        // Each orbit is an ellipse laid out in the viewer's own axes, so all three stay readable.
        void UpdateOrbits(Palette palette, float bassHit, float dt)
        {
            float tip = -LookUp * Mathf.Deg2Rad;
            Vector3 right = Vector3.right;
            var up = new Vector3(0f, Mathf.Cos(tip), Mathf.Sin(tip));
            var forward = new Vector3(0f, -Mathf.Sin(tip), Mathf.Cos(tip));
            float pace = (1f + 0.7f * _energy + 0.9f * bassHit) * Mathf.Lerp(1f, 0.45f, _quiet);

            for (int r = 0; r < Rings; r++)
            {
                _phase[r] = Mathf.Repeat(_phase[r] + Speed[r] * Mathf.Deg2Rad * pace * dt, Turn);
                float roll = (Roll[r] + 9f * Mathf.Sin(_time * 0.11f + r * 2.1f)) * Mathf.Deg2Rad;
                float lean = (Lean[r] + 5f * Mathf.Sin(_time * 0.083f + r)) * Mathf.Deg2Rad;
                Vector3 u = right * Mathf.Cos(roll) + up * Mathf.Sin(roll);
                Vector3 across = up * Mathf.Cos(roll) - right * Mathf.Sin(roll);
                Vector3 w = across * Mathf.Cos(lean) + forward * Mathf.Sin(lean);
                _u[r] = u;
                _w[r] = w;
                _n[r] = Vector3.Cross(u, w);
                _radius[r] = Radius[r] * (0.95f + 0.09f * _loud);

                Color ink = FlockGlow.Ink(palette, Hue[r]);
                _ink[r] = ink;
                _inkHead[r] = ToVector(FlockGlow.Whiten(ink, 0.12f));
                _inkTail[r] = ToVector(FlockGlow.Ink(palette, TailHue[r]));
                _inkGas[r] = ToVector(FlockGlow.Whiten(FlockGlow.Ink(palette, GasHue[r]), 0.15f));
                _inkCore[r] = ToVector(FlockGlow.Whiten(ink, 0.8f));
            }
        }

        // The shock front grows from the sun; an orbit flares as it crosses it. It starts white-hot, goes orange and ends
        // magenta, so it stays a saturated ring while it fades instead of turning into a pale ghost.
        void UpdateShocks(Palette palette, float dt)
        {
            for (int r = 0; r < Rings; r++) _flare[r] = 0f;
            Color hot = FlockGlow.Ink(palette, 0.04f);
            Color late = FlockGlow.Ink(palette, 0.42f);

            for (int s = 0; s < Shocks; s++)
            {
                _shockAge[s] += dt;
                float tau = _shockAge[s] / ShockLife;
                if (tau >= 1f)
                {
                    _shock[s] = Vector4.zero;
                    continue;
                }

                float front = 0.12f + 1.2f * (1f - (1f - tau) * (1f - tau));
                for (int r = 0; r < Rings; r++)
                {
                    float d = (front - _radius[r]) / 0.13f;
                    _flare[r] = Mathf.Max(_flare[r], _shockPower[s] * Mathf.Exp(-d * d));
                }

                float strength = _shockPower[s] * Mathf.Clamp01(Mathf.Pow(1f - tau, 0.85f) * 1.15f) * Mathf.Clamp01(tau / 0.04f);
                _shock[s] = new Vector4(front, 0.03f + 0.025f * tau, strength, 0.14f + 0.3f * tau);
                Color color = FlockGlow.Light(Color.Lerp(FlockGlow.Whiten(hot, 0.35f * (1f - tau)), late, tau * tau), 1.4f, 1f);
                _shockInk[s] = ToVector(color);
            }
        }

        void UpdateComets(AudioFeatures features, bool silent, float bassHit, float dt)
        {
            // A bead of light running down the tails of the middle orbit (the shader reads where each one is).
            for (int b = 0; b < Beads; b++) _beadAge[b] += dt;

            for (int r = 0; r < Rings; r++)
            {
                float slice = (BandTo[r] - BandFrom[r]) / (PerRing / 2);
                float hit = _ringHit[r];
                float sum = 0f;
                for (int k = 0; k < PerRing; k++)
                {
                    int i = r * PerRing + k;
                    int mirrored = k < PerRing / 2 ? k : PerRing - 1 - k; // the same on both sides
                    float from = BandFrom[r] + mirrored * slice;
                    float target = silent ? 0.2f : VisualUtil.BandRange(features, from, from + slice);
                    _level[i] = FlockGlow.Follow(_level[i], target, dt, 0.04f, 0.28f);
                    float level = _level[i];
                    sum += level;

                    float angle = _phase[r] + k * (Turn / PerRing) + _jitter[i];
                    float own = _radius[r] + _offset[i];
                    float arc = Mathf.Lerp(ArcBase[r] + 0.7f * level + 0.2f * _energy + 0.25f * hit, 1.1f, _quiet) * ArcScale[r] * ArcMul[k];
                    float width = (0.03f + 0.042f * level) * (1f + 0.6f * hit) * (1f + 0.3f * _flare[r]) * TailWidth[r];
                    float strength = Mathf.Lerp(0.62f + 0.38f * level + 0.2f * _flare[r] + 0.15f * hit, 0.72f, _quiet) * TailGain[r];
                    float swell = Mathf.Min(1.5f, 1f + 0.55f * hit + 0.35f * _flare[r] + 0.25f * bassHit) * HeadScale[r];
                    _cometA[i] = new Vector4(angle, arc, width, strength);
                    _cometB[i] = new Vector4(own, _lift[i], level, swell);
                    _head[i] = (_u[r] * Mathf.Cos(angle) + _w[r] * Mathf.Sin(angle)) * own;
                }

                _ringLevel[r] = sum / PerRing;
            }
        }

        void UpdateSun(float bassHit, float trebleHit)
        {
            Color sun = _ink[2];
            float breathe = 1f + 0.07f * Mathf.Sin(_time * 1.2f) * (0.3f + _quiet);
            _sunA[0] = new Vector4(0.72f * breathe * (1f + 0.12f * _bass + 0.1f * bassHit), 4f, 0f, 0f);
            _sunC[0] = ToVector(FlockGlow.Light(FlockGlow.Whiten(sun, 0.42f), 1.15f, 0.2f + 0.18f * _bass + 0.15f * bassHit));
            _sunA[1] = new Vector4(0.3f * breathe * (1f + 0.2f * _bass + 0.15f * bassHit), 0f, 0f, 0f);
            _sunC[1] = ToVector(FlockGlow.Light(FlockGlow.Whiten(sun, 0.4f), 1.2f, 0.6f));
            _sunA[2] = new Vector4(0.15f * breathe * (1f + 0.3f * _bass + 0.55f * bassHit), 0f, 0f, 0f);
            _sunC[2] = ToVector(FlockGlow.Light(FlockGlow.Whiten(sun, 0.75f), 1.5f, 0.95f));
            _sunA[3] = new Vector4(0.24f * breathe * (1f + 0.6f * bassHit), 1f, 0f, 0f);
            _sunC[3] = ToVector(FlockGlow.Light(FlockGlow.Whiten(sun, 0.88f), 1.7f, 1f));
            // Two slow four-point flares, one for the highs and one for the kick.
            _sunA[4] = new Vector4(0.5f * (1f + 0.4f * trebleHit), 2f, _time * 0.22f, 0f);
            _sunC[4] = ToVector(FlockGlow.Light(FlockGlow.Whiten(_ink[0], 0.5f), 1.2f, 0.16f + 0.55f * trebleHit));
            _sunA[5] = new Vector4(0.34f * (1f + 0.3f * bassHit), 2f, -_time * 0.31f + 0.785f, 0f);
            _sunC[5] = ToVector(FlockGlow.Light(FlockGlow.Whiten(sun, 0.5f), 1.1f, 0.1f + 0.35f * bassHit));
        }

        void UpdateSparks(AudioFeatures features, bool silent, float trebleHit, float dt)
        {
            if (!silent && features.TrebleBeat)
            {
                for (int k = 0; k < PerRing; k++)
                {
                    for (int n = 0; n < 7; n++) Shed(k); // the inner orbit is the treble one
                }

                for (int n = 0; n < 12; n++) Shed(_random.Index(Comets));
            }

            _shed += dt * (silent ? 3f : 6f + 34f * features.Treble + 30f * trebleHit);
            while (_shed >= 1f)
            {
                _shed -= 1f;
                Shed(_random.Next() < 0.55f ? _random.Index(PerRing) : _random.Index(Comets));
            }

            _mesh.Flush();
        }

        // Dust leaves a comet's head, drifting back along the orbit and outward from the sun.
        void Shed(int comet)
        {
            int r = comet / PerRing;
            Vector3 head = _head[comet];
            Vector3 away = head.normalized;
            Vector3 travel = Vector3.Cross(_n[r], away) * (Speed[r] >= 0f ? 1f : -1f);
            var scatter = new Vector3(_random.Range(-1f, 1f), _random.Range(-1f, 1f), _random.Range(-1f, 1f));
            Vector3 velocity = away * _random.Range(0.05f, 0.38f) - travel * _random.Range(0.05f, 0.35f) + scatter * 0.13f;
            Color light = FlockGlow.Light(FlockGlow.Whiten(_ink[r], 0.4f), 1.7f, 1f);
            _mesh.Spark(head, velocity, light, _random.Range(0.02f, 0.036f), _time, _random.Range(0.6f, 1.3f), 1.7f);
        }

        // Everything the shader needs this frame.
        void Upload(float trebleHit, float midHit, float bassHit)
        {
            for (int r = 0; r < Rings; r++)
            {
                _orbitU[r] = new Vector4(_u[r].x, _u[r].y, _u[r].z, _radius[r]);
                _orbitW[r] = new Vector4(_w[r].x, _w[r].y, _w[r].z, Speed[r] >= 0f ? 1f : -1f);
                _orbitN[r] = new Vector4(_n[r].x, _n[r].y, _n[r].z, _phase[r]);
                _orbitS[r] = new Vector4(_flare[r], _ringLevel[r], BandWidth[r] * (1f + 0.45f * _flare[r] + 0.3f * _ringHit[r]), _ringHit[r]);
            }

            Material m = _mesh.Material;
            m.SetVector(ParamsId, new Vector4(_time, bassHit, trebleHit, midHit));
            m.SetVector(BeadsId, new Vector4(BeadAt(0), BeadAt(1), BeadAt(2), 0f));
            m.SetVectorArray(OrbitUId, _orbitU);
            m.SetVectorArray(OrbitWId, _orbitW);
            m.SetVectorArray(OrbitNId, _orbitN);
            m.SetVectorArray(OrbitSId, _orbitS);
            m.SetVectorArray(InkHeadId, _inkHead);
            m.SetVectorArray(InkTailId, _inkTail);
            m.SetVectorArray(InkGasId, _inkGas);
            m.SetVectorArray(InkCoreId, _inkCore);
            m.SetVectorArray(CometAId, _cometA);
            m.SetVectorArray(CometBId, _cometB);
            m.SetVectorArray(ShockId, _shock);
            m.SetVectorArray(ShockInkId, _shockInk);
            m.SetVectorArray(SunAId, _sunA);
            m.SetVectorArray(SunCId, _sunC);
        }

        // Where bead b is along a tail (0 at the head, 1 at the end), or far away when it is not running.
        float BeadAt(int b) => _beadAge[b] > BeadLife * 1.3f ? -10f : _beadAge[b] / BeadLife;

        static Vector4 ToVector(Color c) => new Vector4(c.r, c.g, c.b, c.a);
    }
}
