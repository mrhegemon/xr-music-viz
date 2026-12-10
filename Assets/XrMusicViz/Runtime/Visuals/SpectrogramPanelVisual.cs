using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A curved waterfall wall. Every analysis band is one crisp column of cells: the live spectrum stands under
    /// it as a row of bars in the same columns (with a faint reflection) and pours up the wall into the last four
    /// seconds of history, coloured by how loud each band was against its own recent peak, so quiet treble is as
    /// readable as the bass. The cells glow and are lit like soft relief, older rows recede, a hi-hat paints a
    /// streak across the high bands, and every kick sends a wave of light up the wall. Quiet history is
    /// see-through. One mesh and one draw call; the GPU reads the history from a texture.
    /// </summary>
    public sealed class SpectrogramPanelVisual : VisualBase
    {
        const int Bands = 48;                // texture columns: one per analysis band, so a band is one cell wide
        const int Rows = 100;
        const float RowsPerSecond = 26f;     // about four seconds of history
        const int WallSlices = 32;           // pieces of wall along the arc: the cells themselves are cut by the shader
        const int RailSteps = 32;
        const float ArcHalf = 0.456f;        // radians each side: about 2.3 m of wall
        const float ArcRadius = 2.6f;
        const float WallFoot = -0.4f;
        const float WallTop = 0.82f;
        const float StripFoot = -0.78f;
        const float StripHeight = 0.33f;
        const float Scale = 1.25f;           // the whole piece is bigger than life, so it holds a headset view
        const float PeakSeconds = 5f;        // how long a band's loudest moment is remembered
        const float GainLimit = 7f;          // the most a quiet band is turned up
        const float GainCurve = 0.9f;        // how much of the turn-up a band gets: 1 evens every band out
        const float FloorShare = 0.1f;       // a band quieter than this share of the loudest is not turned up further
        const float Afterglow = 0.1f;        // seconds a cell takes to let go, so a note ends in a short tail
        const int Kicks = 3;                 // waves running up the wall at once
        const float KickGap = 0.36f;         // seconds between waves: under three a second
        const float ClockWrap = 400f * Mathf.PI;   // every slow swing completes whole cycles, so nothing jumps

        static readonly int HistoryId = Shader.PropertyToID("_History");
        static readonly int LiveId = Shader.PropertyToID("_Live");
        static readonly int WallId = Shader.PropertyToID("_Wall");
        static readonly int StripId = Shader.PropertyToID("_Strip");
        static readonly int ClockId = Shader.PropertyToID("_Clock");
        static readonly int ToneId = Shader.PropertyToID("_Tone");
        static readonly int KickAId = Shader.PropertyToID("_KickA");
        static readonly int KickSId = Shader.PropertyToID("_KickS");
        static readonly int Heat0Id = Shader.PropertyToID("_Heat0");
        static readonly int Heat1Id = Shader.PropertyToID("_Heat1");
        static readonly int Heat2Id = Shader.PropertyToID("_Heat2");
        static readonly int Heat3Id = Shader.PropertyToID("_Heat3");

        readonly float[] _level = new float[Bands];
        readonly float[] _peak = new float[Bands];
        readonly float[] _run = new float[Bands];        // each band's recent peak, falling slowly
        readonly float[] _held = new float[Bands];       // each cell's heat as it lets go
        readonly Color32[] _liveBars = new Color32[Bands];

        SpectrogramHistory _history;
        Texture2D _live;
        Material _material;
        Mesh _mesh;
        Palette _palette;
        float _time, _idle, _bass, _energy;
        float _lastBass, _lastHat, _sinceKick = 9f;
        int _hatSeed, _kickNext;
        Vector4 _kickAges = new Vector4(9f, 9f, 9f, 9f);
        Vector4 _kickPowers = Vector4.zero;

        public override string Name => "Spectrogram Panel";

        // The wall is 2.3 m wide and 1.6 m tall with the bars, and the light around its frame reaches a little
        // further: a landscape window is fitted to that box.
        public override VisualFraming Framing =>
            new VisualFraming(1.22f * Scale, 0.02f * Scale, 4f, StagePlacement.Panel, 1.2f * Scale, 0.98f * Scale, 0.2f * Scale);

        protected override void OnBuild()
        {
            _time = _idle = _bass = _energy = 0f;
            _lastBass = _lastHat = 0f;
            _sinceKick = 9f;
            _hatSeed = _kickNext = 0;
            _kickAges = new Vector4(9f, 9f, 9f, 9f);
            _kickPowers = Vector4.zero;
            _palette = null;
            System.Array.Clear(_run, 0, Bands);
            System.Array.Clear(_held, 0, Bands);
            System.Array.Clear(_liveBars, 0, Bands);
            Shader shader = Shader.Find("XrMusicViz/SpectrogramPanel");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/SpectrogramPanel is missing.");
                return;
            }

            _history = new SpectrogramHistory("Spectrogram Panel", Bands, Rows, RowsPerSecond);
            // The bars are read at the middle of their texel, so no filtering is wanted.
            _live = new Texture2D(Bands, 1, TextureFormat.RGBA32, false, true)
            {
                name = "Spectrogram Panel Live",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };
            _live.SetPixels32(_liveBars);
            _live.Apply(false);

            _material = new Material(shader) { name = "Spectrogram Panel" };
            _material.SetTexture(HistoryId, _history.Texture);
            _material.SetTexture(LiveId, _live);
            _material.SetVector(WallId, new Vector4(ArcHalf, ArcRadius, WallFoot, WallTop));
            _material.SetVector(StripId, new Vector4(StripFoot, StripHeight, Rows, Bands));
            _material.SetVector(ClockId, new Vector4(0f, Bands, 0f, 0f));
            _material.SetVector(ToneId, Vector4.zero);
            _material.SetVector(KickAId, _kickAges);
            _material.SetVector(KickSId, _kickPowers);
            _mesh = BuildMesh();
            GameObject wall = SpectrogramHistory.Attach(Root, "Waterfall", _mesh, _material);
            wall.transform.localScale = Vector3.one * Scale;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time = Mathf.Repeat(_time + dt, ClockWrap);
            bool silent = features.Silent;
            _idle += ((silent ? 1f : 0f) - _idle) * (1f - Mathf.Exp(-dt * 1.5f));
            float bassHit = silent ? 0f : features.BassHit;
            _bass = silent ? _bass * Mathf.Exp(-dt * 8f) : bassHit;
            _energy += ((silent ? 0f : features.Energy) - _energy) * (1f - Mathf.Exp(-dt * 2f));
            TickKicks(bassHit, dt);

            if (!ReferenceEquals(palette, _palette)) Recolor(palette);
            WriteFrame(features, silent, dt);
            _history.Advance(dt);
            _live.SetPixels32(_liveBars);
            _live.Apply(false);

            _material.SetVector(ClockId, new Vector4(_history.Phase, Bands, _bass, _time));
            _material.SetVector(ToneId, new Vector4(_energy, _idle, 0f, 0f));
            _material.SetVector(KickAId, _kickAges);
            _material.SetVector(KickSId, _kickPowers);
        }

        protected override void OnTeardown()
        {
            _history?.Destroy();
            CreatureDraw.DestroyOwned(_live);
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _history = null;
            _live = null;
            _mesh = null;
            _material = null;
            _palette = null;
        }

        // A kick is the rise of the bass-hit envelope. It starts a wave that runs up the wall; at most three at a time.
        void TickKicks(float bassHit, float dt)
        {
            _sinceKick += dt;
            for (int k = 0; k < Kicks; k++) _kickAges[k] = Mathf.Min(9f, _kickAges[k] + dt);
            if (bassHit > _lastBass + 0.1f && _sinceKick >= KickGap)
            {
                _sinceKick = 0f;
                _kickAges[_kickNext] = 0f;
                _kickPowers[_kickNext] = 0.55f + 0.45f * Mathf.Clamp01(bassHit);
                _kickNext = (_kickNext + 1) % Kicks;
            }

            _lastBass = bassHit;
        }

        // History, red: heat. Live bars, red: bar height, green: peak hold, blue: the level that colours the bar.
        void WriteFrame(AudioFeatures features, bool silent, float dt)
        {
            int count = features.BandCount;
            float decay = Mathf.Exp(-dt / PeakSeconds);
            float keep = Mathf.Exp(-dt / Afterglow);
            float reference = 0.001f;
            for (int b = 0; b < Bands; b++)
            {
                // The analyzer has 48 bands; if it ever has another number they are spread over these columns.
                float at = Mathf.Clamp(b * (count - 1f) / (Bands - 1f), 0f, count - 1f);
                int low = (int)at;
                int high = Mathf.Min(low + 1, count - 1);
                float blend = at - low;
                _level[b] = silent ? 0f : Mathf.Lerp(features.Bands[low], features.Bands[high], blend);
                _peak[b] = silent ? 0f : Mathf.Lerp(features.Peaks[low], features.Peaks[high], blend);
                _run[b] = Mathf.Max(_level[b], _run[b] * decay);
                if (_run[b] > reference) reference = _run[b];
            }

            // A hi-hat is broadband: the analyzer's top bands can read zero on it, so each treble onset also paints a
            // streak across the high columns, in a pattern that is new for every hit.
            float hit = silent ? 0f : features.TrebleHit;
            if (hit > _lastHat + 0.1f) _hatSeed = (_hatSeed + 1) & 1023;
            _lastHat = hit;

            // Every band is scaled so that its own recent peak reaches (most of the way to) the loudest band's: treble
            // that the analyzer leaves at a quarter of the bass still fills its column. Bands with nothing in them stay
            // dark (a floor on the peak stops a whisper being turned up), and a quiet passage is not turned up.
            float target = 0.95f * Mathf.Min(reference, 1f);
            float floorRun = FloorShare * reference;
            // How much of the level range is shown: a quiet or calm reading still gets cells, a loud one gets contrast.
            float low0 = Mathf.Lerp(0.22f, 0.4f, Mathf.Clamp01((reference - 0.4f) / 0.6f));
            for (int b = 0; b < Bands; b++)
            {
                float u = b / (Bands - 1f);
                float gain = Mathf.Clamp(Mathf.Pow(target / Mathf.Max(_run[b], floorRun), GainCurve), 1f, GainLimit);
                float level = Mathf.Clamp01(_level[b] * gain);
                // A column that had to be turned up shows from a lower level, so a weak treble band reads as a
                // texture and not only as the odd bright cell.
                float low = Mathf.Lerp(low0, Mathf.Min(low0, 0.22f), Mathf.Clamp01((gain - 1f) * 0.4f));
                // A flatter curve toward the treble: the high columns carry more cells, the bass keeps its contrast.
                float curveUp = Mathf.Lerp(1.4f, 1.15f, Smooth(0.25f, 0.9f, u));
                float heat = Mathf.Pow(Mathf.Clamp01((level - low) / (1f - low)), curveUp);
                // The bars keep most of the music's own tilt: only the square root of the gain.
                float soft = Mathf.Sqrt(gain);
                float curve = Mathf.Clamp01((_level[b] * soft - 0.06f) / 0.94f);
                float held = Mathf.Clamp01((_peak[b] * soft - 0.06f) / 0.94f);
                float hue = level;

                if (hit > 0.001f)
                {
                    float wing = Smooth(0.55f, 0.75f, u);
                    float fall = 1f - 0.55f * Smooth(0.55f, 1f, u);
                    float grain = 0.45f + 0.55f * Frac(Mathf.Sin(b * 7.13f + _hatSeed * 3.7f) * 43758.5453f);
                    float streak = hit * grain * fall * wing * 1.15f;
                    heat = Mathf.Max(heat, streak);
                    curve = Mathf.Max(curve, streak * 0.9f);
                    held = Mathf.Max(held, curve);
                    hue = Mathf.Max(hue, streak);
                }

                if (_idle > 0.001f)
                {
                    // Slow swells that drift up the wall as faint ribbons.
                    float swell = 0.5f + 0.5f * Mathf.Sin(u * 17f - _time * 1.5f + 2.2f * Mathf.Sin(u * 5.3f + _time * 0.45f));
                    swell = swell * swell * swell;
                    heat = Mathf.Max(heat, _idle * (0.1f + 0.32f * swell));
                    curve = Mathf.Max(curve, _idle * (0.16f + 0.42f * swell));
                    held = Mathf.Max(held, curve);
                    hue = Mathf.Max(hue, _idle * (0.35f + 0.5f * swell));
                }

                _held[b] = Mathf.Max(heat, _held[b] * keep);
                _history.Frame[b] = new Color32(SpectrogramHistory.Byte(_held[b]), 0, 0, 255);
                _liveBars[b] = new Color32(SpectrogramHistory.Byte(curve), SpectrogramHistory.Byte(held), SpectrogramHistory.Byte(hue), 255);
            }
        }

        static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        static float Frac(float x) => x - Mathf.Floor(x);

        void Recolor(Palette palette)
        {
            _palette = palette;
            // Four stops from quiet to loud, chosen so that heat always reads as getting brighter and warmer.
            Color quiet, warm, hot, peak;
            switch (palette.Name)
            {
                case "Synthwave":
                    quiet = palette.Sample(0.667f);
                    warm = palette.Sample(0.333f);
                    hot = palette.Sample(0f);
                    peak = new Color(1f, 0.93f, 0.72f);
                    break;
                case "Aurora":
                    quiet = palette.Sample(0.667f);
                    warm = palette.Sample(0.333f);
                    hot = palette.Sample(0f);
                    peak = new Color(0.9f, 1f, 0.92f);
                    break;
                case "Okabe-Ito":
                    quiet = palette.Sample(0.667f);   // blue
                    warm = palette.Sample(0.833f);    // vermillion
                    hot = palette.Sample(0f);         // orange
                    peak = palette.Sample(0.5f);      // yellow
                    break;
                case "Mono":
                    quiet = palette.Sample(0.25f);
                    warm = palette.Sample(0.5f);
                    hot = palette.Sample(0.8f);
                    peak = Color.white;
                    break;
                default:
                    quiet = palette.Sample(0f);
                    warm = palette.Sample(0.333f);
                    hot = palette.Sample(0.667f);
                    peak = Color.Lerp(palette.Sample(1f), Color.white, 0.4f);
                    break;
            }

            _material.SetVector(Heat0Id, CreatureDraw.ToVertex(quiet));
            _material.SetVector(Heat1Id, CreatureDraw.ToVertex(warm));
            _material.SetVector(Heat2Id, CreatureDraw.ToVertex(hot));
            _material.SetVector(Heat3Id, CreatureDraw.ToVertex(peak));
        }

        static Mesh BuildMesh()
        {
            // The wall, a bar, a peak mark and a reflection per band, three rails, two posts and the light round the frame.
            var mesh = new SpectrogramMesh(WallSlices + Bands * 3 + RailSteps * 6 + 4);

            // The wall: the shader cuts the cells, so these are only pieces of an arc.
            for (int col = 0; col < WallSlices; col++)
            {
                float x0 = col / (float)WallSlices;
                float x1 = (col + 1) / (float)WallSlices;
                mesh.Quad(new Vector3(x0, 0f, 0f), Vector4.zero, new Vector3(x1, 0f, 0f), Vector4.zero,
                    new Vector3(x0, 1f, 0f), Vector4.zero, new Vector3(x1, 1f, 0f), Vector4.zero);
            }

            // One live bar and one peak mark per band. Their x is the band; the shader places them in its column.
            for (int b = 0; b < Bands; b++)
            {
                mesh.Quad(new Vector3(b, 0f, 1f), new Vector4(0f, 0f, 0f, 0f), new Vector3(b, 0f, 1f), new Vector4(1f, 0f, 0f, 0f),
                    new Vector3(b, 1f, 1f), new Vector4(0f, 1f, 0f, 0f), new Vector3(b, 1f, 1f), new Vector4(1f, 1f, 0f, 0f));
            }

            for (int b = 0; b < Bands; b++)
            {
                mesh.Quad(new Vector3(b, 0f, 2f), new Vector4(0f, 0f, 0f, 0f), new Vector3(b, 0f, 2f), new Vector4(1f, 0f, 0f, 0f),
                    new Vector3(b, 0f, 2f), new Vector4(0f, 1f, 0f, 0f), new Vector3(b, 0f, 2f), new Vector4(1f, 1f, 0f, 0f));
            }

            AddRail(mesh, 3f, new Vector4(WallFoot - 0.012f, 0.0062f, 0.62f, 0.38f));  // the "now" line
            AddRail(mesh, 3f, new Vector4(StripFoot - 0.008f, 0.0046f, 0.4f, 0.25f));
            AddRail(mesh, 3f, new Vector4(WallTop + 0.007f, 0.0046f, 0.3f, 0.1f));

            // Two faint posts close the frame at the ends of the wall, fading toward the top.
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? 0.006f : 0.994f;
                mesh.Quad(new Vector3(x - 0.002f, -1f, 3f), new Vector4(StripFoot, 0f, 0.3f, 0.15f),
                    new Vector3(x + 0.002f, 1f, 3f), new Vector4(StripFoot, 0f, 0.3f, 0.15f),
                    new Vector3(x - 0.002f, -1f, 3f), new Vector4(WallTop, 0f, 0.12f, 0.05f),
                    new Vector3(x + 0.002f, 1f, 3f), new Vector4(WallTop, 0f, 0.12f, 0.05f));
            }

            // The reflection of each bar in the floor it stands on.
            for (int b = 0; b < Bands; b++)
            {
                mesh.Quad(new Vector3(b, 0f, 4f), new Vector4(0f, 0f, 0f, 0f), new Vector3(b, 0f, 4f), new Vector4(1f, 0f, 0f, 0f),
                    new Vector3(b, 1f, 4f), new Vector4(0f, 1f, 0f, 0f), new Vector3(b, 1f, 4f), new Vector4(1f, 1f, 0f, 0f));
            }

            // Soft light around the frame: above the wall, under the bars, along the "now" line and up both ends.
            AddRail(mesh, 5f, new Vector4(WallTop + 0.016f, 0.07f, 0.2f, 0.1f));
            AddRail(mesh, 5f, new Vector4(StripFoot - 0.026f, 0.07f, 0.26f, 0.15f));
            AddRail(mesh, 5f, new Vector4(WallFoot - 0.012f, 0.05f, 0.14f, 0.42f));
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? 0f : 1f;
                mesh.Quad(new Vector3(x - 0.018f, -1f, 5f), new Vector4(StripFoot - 0.026f, 0f, 0.22f, 0.12f),
                    new Vector3(x + 0.018f, 1f, 5f), new Vector4(StripFoot - 0.026f, 0f, 0.22f, 0.12f),
                    new Vector3(x - 0.018f, -1f, 5f), new Vector4(WallTop + 0.016f, 0f, 0.08f, 0.04f),
                    new Vector3(x + 0.018f, 1f, 5f), new Vector4(WallTop + 0.016f, 0f, 0.08f, 0.04f));
            }

            return mesh.Build("Spectrogram Panel",
                new Bounds(new Vector3(0f, 0.02f, -0.2f), new Vector3(2.5f, 1.9f, 0.5f)));
        }

        // A thin strip of light along the whole arc: x = height, y = half thickness, z = brightness, w = bass.
        static void AddRail(SpectrogramMesh mesh, float layer, Vector4 rail)
        {
            for (int i = 0; i < RailSteps; i++)
            {
                float x0 = i / (float)RailSteps;
                float x1 = (i + 1) / (float)RailSteps;
                mesh.Quad(new Vector3(x0, -1f, layer), rail, new Vector3(x1, -1f, layer), rail,
                    new Vector3(x0, 1f, layer), rail, new Vector3(x1, 1f, layer), rail);
            }
        }
    }
}
