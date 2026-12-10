using System;
using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// The six creatures planted around the viewer as one place: the meadow underfoot with a clearing to stand in,
    /// the coral ahead to the left and the veil to the right, the jellyfish ahead over a far wire landscape, lumens
    /// writing overhead and lanterns around the edge. Every kick starts as a ring of light at the viewer's feet and
    /// rolls outward, and each creature takes the beat when the ring reaches it. A headset or phone AR stands the
    /// grove on the real floor around the viewer; a flat screen looks into it from outside.
    /// </summary>
    public sealed class TonandiGroveVisual : VisualBase
    {
        const float GroveFloor = -1f;      // the floor in the grove's own space; the viewer stands at its origin
        const float OutsideBack = -1.3f;   // where the viewer's spot sits behind the root on a flat screen
        const float RingSpeed = 4f;
        const float RingReach = 4.6f;
        const int Rings = 4;
        const int Lanterns = 16;
        const int Children = TonandiGroveLayout.Count;
        const int Memory = 256;            // frames of onsets kept for the creatures the beat has not reached

        static readonly int GlowId = Shader.PropertyToID("_Glow");

        // Indexed by TonandiGroveLayout: meadow, coral, jellyfish, lumens, landscape, veil.
        static readonly Vector3[] Spot =
        {
            new Vector3(0f, GroveFloor - FilamentMeadowSim.Floor, 0f),
            new Vector3(-1.75f, GroveFloor - CrimsonBranchSim.Floor * 0.9f, 1.57f),
            new Vector3(0f, 0.95f, 3f),
            new Vector3(0f, 1.4f, 1.7f),
            new Vector3(0f, GroveFloor - WireTerrainSim.Floor * 1.2f, 4.3f),
            new Vector3(1.86f, 0.3f, 1.67f)
        };
        static readonly float[] Turn = { 0f, -48f, 0f, 0f, 0f, 48f };
        static readonly Vector3[] Size =
        {
            Vector3.one, Vector3.one * 0.9f, Vector3.one * 0.9f,
            Vector3.one * 1.2f, new Vector3(1.8f, 1.2f, 1.3f), Vector3.one * 0.85f
        };

        /// <summary>Seconds a kick takes to reach each creature.</summary>
        static readonly float[] Delay =
        {
            0f, 2.35f / RingSpeed, 3f / RingSpeed, 1.7f / RingSpeed, 2.5f / RingSpeed, 2.5f / RingSpeed
        };

        struct Moment
        {
            public float At;
            public float Strength;
            public bool Beat;
            public bool Mid;
            public bool Treble;
            public ulong Bands;
        }

        readonly FilamentMeadowVisual _meadow = new FilamentMeadowVisual
        {
            Radius = 2.3f, Clearing = 0.45f, HeightScale = 0.6f, WaveSpeed = RingSpeed, ScreenPointerDepth = false
        };
        readonly CrimsonBranchVisual _branch = new CrimsonBranchVisual();
        readonly TendrilQuartetVisual _quartet = new TendrilQuartetVisual();
        readonly LumenTrailVisual _trail = new LumenTrailVisual();
        readonly WireTerrainVisual _wire = new WireTerrainVisual { Brightness = 0.4f };
        readonly NeuralVeilVisual _veil = new NeuralVeilVisual();

        readonly VisualBase[] _children;
        readonly Transform[] _holders = new Transform[Children];
        readonly AudioFeatures[] _heard = new AudioFeatures[Children];
        readonly int[] _read = new int[Children];
        readonly float[] _hit = new float[Children];
        readonly float[] _pulse = new float[Children];
        readonly Moment[] _memory = new Moment[Memory];
        readonly TonandiUniform _ring = new TonandiUniform("_Ring", Rings);
        readonly Vector3[] _lanternAt = new Vector3[Lanterns];
        readonly Renderer[] _lanterns = new Renderer[Lanterns];
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        TonandiEvents _kicks;
        TonandiDraw _conductor;
        Mesh _lanternMesh;
        Transform _content;
        Camera _camera;
        bool _ar;
        bool _inside;
        Vector3 _rootAt;
        Quaternion _rootTurn;
        float _time;
        int _written;

        public TonandiGroveVisual()
        {
            _children = new VisualBase[] { _meadow, _branch, _quartet, _trail, _wire, _veil };
        }

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.TonandiGrove);
        public override VisualFraming Framing => new VisualFraming(2.7f, -0.18f, -15f, StagePlacement.Room);
        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public FilamentMeadowVisual Meadow => _meadow;

        protected override void OnBuild()
        {
            _content = new GameObject("Grove").transform;
            _content.SetParent(Root, false);
            _content.localPosition = new Vector3(0f, 0f, OutsideBack);
            _camera = null;
            _ar = false;
            _inside = false;
            _time = 0f;
            _written = 0;
            _kicks = new TonandiEvents(Rings);
            Array.Clear(_read, 0, Children);
            Array.Clear(_hit, 0, Children);
            Array.Clear(_pulse, 0, Children);

            for (int c = 0; c < Children; c++)
            {
                Transform holder = new GameObject(_children[c].Name).transform;
                holder.SetParent(_content, false);
                holder.localPosition = Spot[c];
                holder.localRotation = Quaternion.Euler(0f, Turn[c], 0f);
                holder.localScale = Size[c];
                _holders[c] = holder;
                _children[c].Build(holder, Context);
            }

            Transform floor = new GameObject("Conductor").transform;
            floor.SetParent(_content, false);
            floor.localPosition = new Vector3(0f, GroveFloor + 0.02f, 0f);
            var bounds = new Bounds(Vector3.zero, new Vector3(2f * RingReach + 0.5f, 0.3f, 2f * RingReach + 0.5f));
            _conductor = new TonandiDraw(floor, "Ring", "XrMusicViz/TonandiGrove", TonandiGeometry.GroveRing(),
                new[] { _ring }, bounds, Context.BarMaterial);
            if (_conductor.Material != null)
            {
                // The lanterns share this material and draw as one instanced batch.
                _conductor.Material.enableInstancing = true;
                _conductor.Material.renderQueue = 2995;
            }

            _lanternMesh = TonandiDraw.BuildMesh("Lantern", TonandiGeometry.Lantern(), new Bounds(Vector3.zero, Vector3.one * 0.3f));
            for (int i = 0; i < Lanterns; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 2f / Lanterns;
                float radius = 2.45f + 0.55f * TonandiMath.Hash(i * 5 + 3);
                float height = GroveFloor + 0.35f + 1.75f * TonandiMath.Hash(i * 5 + 4);
                _lanternAt[i] = new Vector3(Mathf.Sin(angle) * radius, height, Mathf.Cos(angle) * radius);
                MeshRenderer lantern = TonandiDraw.AddRenderer(_content, "Lantern", _lanternMesh, _conductor.Material);
                lantern.transform.localPosition = _lanternAt[i];
                _lanterns[i] = lantern;
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            Stand();
            Remember(features, dt);
            for (int c = 0; c < Children; c++)
            {
                VisualBase child = _children[c];
                child.SetHandPoints(Aim(PrimaryHand, c), Aim(SecondaryHand, c));
                child.Tick(Delay[c] <= 0f ? features : Hear(c, features, dt), palette, dt);
            }

            SpectrumResponse = (_meadow.SpectrumResponse + _branch.SpectrumResponse + _quartet.SpectrumResponse
                + _trail.SpectrumResponse + _wire.SpectrumResponse + _veil.SpectrumResponse) / Children;
            HandResponse = Mathf.Max(_meadow.HandResponse, Mathf.Max(_branch.HandResponse,
                Mathf.Max(_quartet.HandResponse, Mathf.Max(_wire.HandResponse, _veil.HandResponse))));
            Conduct(features, dt);
            _conductor.Apply(palette);
        }

        /// <summary>
        /// Around a headset or phone viewer the grove stands on the floor under them. It is planted once and again
        /// when the stage jumps (a recentre), so a smooth grab still carries it.
        /// </summary>
        void Stand()
        {
            Camera cam = Camera.main;
            if (cam != _camera)
            {
                _camera = cam;
                _ar = cam != null && cam.GetComponent("ARCameraBackground") != null;
            }

            if (cam == null || !(cam.stereoEnabled || _ar))
            {
                if (!_inside) return;
                _inside = false;
                _content.localPosition = new Vector3(0f, 0f, OutsideBack);
                _content.localRotation = Quaternion.identity;
                return;
            }

            bool jumped = (Root.position - _rootAt).sqrMagnitude > 0.09f || Quaternion.Angle(Root.rotation, _rootTurn) > 15f;
            _rootAt = Root.position;
            _rootTurn = Root.rotation;
            Vector3 eye = cam.transform.position;
            if ((_inside && !jumped) || eye == Vector3.zero) return; // zero: not tracking yet
            _inside = true;
            // A headset tracks from the floor; a phone's origin is wherever its session began.
            float floor = cam.stereoEnabled && eye.y > 0.9f && eye.y < 2.3f ? 0f : eye.y - 1.45f;
            _content.SetPositionAndRotation(new Vector3(eye.x, floor - GroveFloor, eye.z),
                Quaternion.Euler(0f, Root.eulerAngles.y, 0f));
        }

        VisualHandPoint Local(VisualHandPoint hand, Transform holder)
        {
            if (!hand.Active) return default;
            hand.LocalPosition = holder.InverseTransformPoint(Root.TransformPoint(hand.LocalPosition));
            return hand;
        }

        /// <summary>
        /// The hand as creature <paramref name="c"/> feels it. A fingertip is where it is. A mouse or a finger on a
        /// screen is a point on the plane through the stage that faces the camera, which lies a metre or more from
        /// most of the grove, so it is carried along the line of sight to the creature's own depth: pointing at a
        /// creature touches it. The two that stand on a floor aim for themselves (see their visuals).
        /// </summary>
        VisualHandPoint Aim(VisualHandPoint hand, int c)
        {
            if (!hand.Active) return default;
            Transform holder = _holders[c];
            Camera cam = c == TonandiGroveLayout.Meadow || c == TonandiGroveLayout.Wire ? null : TonandiAim.SightOf(hand);
            if (cam == null) return Local(hand, holder);

            Transform eyes = cam.transform;
            Vector3 eye = eyes.position;
            Vector3 forward = eyes.forward;
            Vector3 sight = Root.TransformPoint(hand.LocalPosition) - eye;
            Vector3 heart = holder.TransformPoint(new Vector3(0f, _children[c].Framing.CenterY, 0f));
            float along = Vector3.Dot(sight, forward);
            float depth = Vector3.Dot(heart - eye, forward);
            if (along < 0.01f || depth < 0.05f) return default; // the creature is behind the viewer
            hand.LocalPosition = holder.InverseTransformPoint(eye + sight * (depth / along));
            return hand;
        }

        void Remember(AudioFeatures features, float dt)
        {
            _time += dt;
            ulong bands = 0UL;
            for (int i = 0; i < features.BandCount && i < 64; i++)
            {
                if (features.BandBeats[i]) bands |= 1UL << i;
            }

            _memory[_written % Memory] = new Moment
            {
                At = _time,
                Strength = features.BeatStrength,
                Beat = features.Beat,
                Mid = features.MidBeat,
                Treble = features.TrebleBeat,
                Bands = bands
            };
            _written++;
        }

        /// <summary>The music as creature <paramref name="c"/> hears it: levels now, onsets when the ring arrives.</summary>
        AudioFeatures Hear(int c, AudioFeatures now, float dt)
        {
            AudioFeatures heard = _heard[c];
            if (heard == null || heard.BandCount != now.BandCount || heard.Waveform.Length != now.Waveform.Length)
            {
                heard = new AudioFeatures(now.BandCount, now.Waveform.Length);
                _heard[c] = heard;
            }

            Array.Copy(now.Bands, heard.Bands, now.BandCount);
            Array.Copy(now.Peaks, heard.Peaks, now.BandCount);
            Array.Copy(now.Waveform, heard.Waveform, now.Waveform.Length);
            heard.Loudness = now.Loudness;
            heard.Rms = now.Rms;
            heard.Bass = now.Bass;
            heard.Mid = now.Mid;
            heard.Treble = now.Treble;
            heard.Flux = now.Flux;
            heard.Centroid = now.Centroid;
            heard.MidHit = now.MidHit;
            heard.TrebleHit = now.TrebleHit;
            heard.Energy = now.Energy;
            heard.Silent = now.Silent;
            heard.Time = now.Time;

            bool beat = false, mid = false, treble = false;
            float strength = 0f;
            ulong bands = 0UL;
            int read = Math.Max(_read[c], _written - Memory);
            while (read < _written && _memory[read % Memory].At <= _time - Delay[c])
            {
                Moment moment = _memory[read % Memory];
                if (moment.Beat) strength = Mathf.Max(strength, moment.Strength);
                beat |= moment.Beat;
                mid |= moment.Mid;
                treble |= moment.Treble;
                bands |= moment.Bands;
                read++;
            }

            _read[c] = read;
            _hit[c] = beat ? Mathf.Max(_hit[c], 0.55f + 0.45f * strength) : _hit[c] * Mathf.Exp(-dt / 0.18f);
            _pulse[c] = beat ? 1f : Mathf.Max(0f, _pulse[c] - dt * 3f);
            heard.Beat = beat;
            heard.BeatStrength = strength;
            heard.MidBeat = mid;
            heard.TrebleBeat = treble;
            heard.BassHit = _hit[c];
            heard.Pulse = _pulse[c];
            for (int i = 0; i < heard.BandCount; i++) heard.BandBeats[i] = i < 64 && (bands & (1UL << i)) != 0UL;
            return heard;
        }

        /// <summary>The ring of each kick, and the lanterns it lights as it passes.</summary>
        void Conduct(AudioFeatures features, float dt)
        {
            _kicks.Advance(dt);
            if (features.Beat) _kicks.Add(0.55f + 0.45f * Mathf.Clamp01(features.BeatStrength));
            for (int k = 0; k < Rings; k++)
            {
                float radius = _kicks.Age[k] * RingSpeed;
                float light = _kicks.Strength[k] * Mathf.Clamp01(1f - radius / RingReach);
                _ring.Set(k, Mathf.Min(radius, RingReach), light, 0f, 0f);
            }

            for (int i = 0; i < Lanterns; i++)
            {
                // Mirrored left to right, so no side of the grove is the quiet one.
                int voice = i < Lanterns / 2 ? i : Lanterns - 1 - i;
                float level = CreatureHands.Range(features, voice * 2f / Lanterns, (voice + 1) * 2f / Lanterns);
                float distance = new Vector2(_lanternAt[i].x, _lanternAt[i].z).magnitude;
                float flash = 0f;
                for (int k = 0; k < Rings; k++)
                {
                    float d = (distance - _kicks.Age[k] * RingSpeed) / 0.35f;
                    flash = Mathf.Max(flash, Mathf.Exp(-d * d) * _kicks.Strength[k]);
                }

                float breathe = 0.5f + 0.5f * Mathf.Sin(_time * 0.8f + i * 2.4f);
                float glow = 0.2f + 0.14f * breathe + 0.55f * level + 1.4f * flash;
                float size = 0.035f + 0.02f * level + 0.035f * flash;
                _block.SetVector(GlowId, new Vector4(0.05f + 0.9f * voice / (Lanterns / 2f - 1f), glow, size, 0f));
                _lanterns[i].SetPropertyBlock(_block);
            }
        }

        protected override void OnTeardown()
        {
            for (int c = 0; c < Children; c++) _children[c].Teardown();
            _conductor?.Release();
            _conductor = null;
            CreatureDraw.DestroyOwned(_lanternMesh);
            _lanternMesh = null;
            _content = null;
        }
    }
}
