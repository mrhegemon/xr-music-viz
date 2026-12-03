using System;
using System.Globalization;
using System.IO;
using XrMusicViz.Core;

namespace XrMusicViz.SimGallery
{
    /// <summary>
    /// Renders the engine-free creature sims to PPM frames. These are the same
    /// positions the Unity visuals copy onto ribbons — not a headset capture.
    /// </summary>
    static class Program
    {
        const int W = 960;
        const int H = 540;
        const int Frames = 48;
        const float Fps = 12f;

        static int Main(string[] args)
        {
            string root = args.Length > 0 ? args[0] : "gallery-frames";
            Directory.CreateDirectory(root);
            Render("filament-meadow", root, DrawMeadow);
            Render("crimson-branch", root, DrawBranch);
            Render("tendril-quartet", root, DrawQuartet);
            Render("lumen-trail", root, DrawTrail);
            Render("wire-terrain", root, DrawWire);
            Render("neural-veil", root, DrawVeil);
            Render("tonandi-grove", root, DrawGrove);
            Console.WriteLine("gallery frames written: " + root);
            return 0;
        }

        static void Render(string name, string root, Action<Raster, int, StreamWriter> draw)
        {
            string dir = Path.Combine(root, name);
            Directory.CreateDirectory(dir);
            var raster = new Raster(W, H);
            using (var log = new StreamWriter(Path.Combine(dir, "frames.csv")))
            {
                log.WriteLine("frame,time,bass,mid,treble,beat,spectrum,hand,hx,hy,hz,pinch");
                for (int i = 0; i < Frames; i++)
                {
                    raster.Clear();
                    draw(raster, i, log);
                    raster.WritePpm(Path.Combine(dir, "frame_" + i.ToString("000") + ".ppm"));
                }
            }

            Console.WriteLine(name);
        }

        static float TimeOf(int frame) { return frame / Fps; }

        static AudioFeatures Drive(int frame, out bool beat)
        {
            float time = TimeOf(frame);
            float phase = time % 0.55f;
            beat = phase < 0.09f;
            float env = beat ? 1f : (float)Math.Exp(-phase * 5.5);
            float bass = 0.18f + 0.78f * env;
            float mid = 0.22f + 0.62f * (0.5f + 0.5f * (float)Math.Sin(time * 2.4));
            float treble = 0.16f + 0.72f * (0.5f + 0.5f * (float)Math.Sin(time * 5.1 + 0.8f));
            var features = new AudioFeatures(48, 128);
            for (int i = 0; i < features.BandCount; i++)
            {
                float t = i / (float)(features.BandCount - 1);
                float level = t < 0.34f ? bass : t < 0.67f ? mid : treble;
                features.Bands[i] = level;
                features.Peaks[i] = level;
            }

            for (int i = 0; i < features.Waveform.Length; i++)
            {
                features.Waveform[i] = (float)Math.Sin(i * 0.21 + time * 8.0) * (0.25f + bass);
            }

            features.Bass = bass;
            features.Mid = mid;
            features.Treble = treble;
            features.Loudness = (bass + mid + treble) / 3f;
            features.Rms = features.Loudness;
            features.Centroid = treble;
            features.Flux = beat ? 0.85f : 0.12f;
            features.Beat = beat;
            features.MidBeat = beat;
            features.TrebleBeat = beat;
            features.BeatStrength = beat ? 1f : 0f;
            features.Pulse = env;
            features.Time = time;
            return features;
        }

        static void Log(StreamWriter log, int frame, AudioFeatures features, bool beat, float spectrum, float hand, CreatureHand pointer)
        {
            log.WriteLine(string.Join(",",
                frame.ToString(CultureInfo.InvariantCulture),
                TimeOf(frame).ToString("0.000", CultureInfo.InvariantCulture),
                features.Bass.ToString("0.00", CultureInfo.InvariantCulture),
                features.Mid.ToString("0.00", CultureInfo.InvariantCulture),
                features.Treble.ToString("0.00", CultureInfo.InvariantCulture),
                beat ? "1" : "0",
                spectrum.ToString("0.00", CultureInfo.InvariantCulture),
                hand.ToString("0.00", CultureInfo.InvariantCulture),
                pointer.X.ToString("0.00", CultureInfo.InvariantCulture),
                pointer.Y.ToString("0.00", CultureInfo.InvariantCulture),
                pointer.Z.ToString("0.00", CultureInfo.InvariantCulture),
                pointer.Pinching ? "1" : "0"));
        }

        static CreatureHand Sweep(int frame, float y, float z, bool pinch)
        {
            float time = TimeOf(frame);
            if (time < 1.1f) return default(CreatureHand);
            float u = (time - 1.1f) / 2.6f;
            if (u > 1f) u = 1f;
            float x = -1.6f + u * 3.2f;
            return CreatureHand.At(x, y, z, pinch, pinch ? 1f : 0.4f, true);
        }

        static void DrawMeadow(Raster raster, int frame, StreamWriter log)
        {
            var sim = Cache.Meadow;
            AudioFeatures features = Drive(frame, out bool beat);
            CreatureHand hand = Sweep(frame, -0.4f, 0f, false);
            sim.Tick(features, hand, default(CreatureHand), 1f / Fps);
            var cam = new Camera(0.5f, 0.35f, 105f, W * 0.5f, H * 0.42f);
            raster.Floor(cam, 4f);
            DrawRun(raster, cam, sim.Points, FilamentMeadowSim.Filaments, FilamentMeadowSim.Segments, 0.15f, 0.85f, 0.95f, 1.4f);
            DrawRun(raster, cam, sim.StalkPoints, FilamentMeadowSim.Stalks, FilamentMeadowSim.Segments, 0.55f, 1f, 0.75f, 2.2f);
            Mark(raster, cam, hand, 0.6f, 1f, 0.9f);
            Log(log, frame, features, beat, sim.SpectrumResponse, sim.HandResponse, hand);
        }

        static void DrawBranch(Raster raster, int frame, StreamWriter log)
        {
            var sim = Cache.Branch;
            AudioFeatures features = Drive(frame, out bool beat);
            float time = TimeOf(frame);
            CreatureHand hand = default(CreatureHand);
            if (time > 1.1f)
            {
                float a = time * 1.3f;
                hand = CreatureHand.At((float)Math.Cos(a) * 0.9f, XrDeviceBudget.BranchRootY + 1.1f, (float)Math.Sin(a) * 0.9f, true, 1f, true);
            }

            sim.Tick(features, hand, default(CreatureHand), 1f / Fps);
            var cam = new Camera(0.6f, 0.25f, 140f, W * 0.5f, H * 0.58f);
            raster.Floor(cam, 2.2f);
            DrawSegments(raster, cam, sim.BoneLines, CrimsonBranchSim.Bones, 1f, 0.25f, 0.28f, 2.4f);
            DrawLoop(raster, cam, sim.Ring, CrimsonBranchSim.RingPoints, 1f, 0.35f, 0.38f, 2f);
            for (int i = 0; i < CrimsonBranchSim.Seeds; i++)
            {
                raster.Dot(cam, sim.SeedPos[i * 3], sim.SeedPos[i * 3 + 1], sim.SeedPos[i * 3 + 2], 5, 1f, 0.6f, 0.55f);
            }

            Mark(raster, cam, hand, 1f, 0.7f, 0.6f);
            Log(log, frame, features, beat, sim.SpectrumResponse, sim.HandResponse, hand);
        }

        static void DrawQuartet(Raster raster, int frame, StreamWriter log)
        {
            var sim = Cache.Quartet;
            AudioFeatures features = Drive(frame, out bool beat);
            float time = TimeOf(frame);
            CreatureHand hand = default(CreatureHand);
            if (time > 1.1f)
            {
                hand = CreatureHand.At(
                    TendrilQuartetSim.CenterX[0] + 0.45f,
                    TendrilQuartetSim.CenterY[0],
                    TendrilQuartetSim.CenterZ[0],
                    true, 1f, true);
            }

            sim.Tick(features, hand, default(CreatureHand), 1f / Fps);
            var cam = new Camera(0.7f, 0.4f, 120f, W * 0.5f, H * 0.55f);
            float[] cr = { 0.75f, 0.25f, 0.2f, 0.9f };
            float[] cg = { 0.9f, 0.85f, 0.75f, 0.75f };
            float[] cb = { 0.25f, 0.85f, 0.7f, 0.3f };
            int per = TendrilQuartetSim.Tendrils * TendrilQuartetSim.Segments;
            for (int c = 0; c < 4; c++)
            {
                DrawRun(raster, cam, sim.Points, TendrilQuartetSim.Tendrils, TendrilQuartetSim.Segments, cr[c], cg[c], cb[c], 1.6f, c * per);
                raster.Dot(cam, sim.Core[c * 3], sim.Core[c * 3 + 1], sim.Core[c * 3 + 2], 6, cr[c], cg[c], cb[c]);
            }

            Mark(raster, cam, hand, 1f, 1f, 0.8f);
            Log(log, frame, features, beat, sim.SpectrumResponse, sim.HandResponse, hand);
        }

        static void DrawTrail(Raster raster, int frame, StreamWriter log)
        {
            var sim = Cache.Trail;
            AudioFeatures features = Drive(frame, out bool beat);
            float time = TimeOf(frame);
            CreatureHand hand = default(CreatureHand);
            if (time > 0.25f)
            {
                float u = (time - 0.25f) / 3.4f;
                float x = -1.3f + u * 2.8f;
                float y = -0.35f + (float)Math.Sin(u * 6.2) * 0.35f;
                float z = (float)Math.Sin(u * 3.1) * 0.45f;
                hand = CreatureHand.At(x, y, z, true, 1f, false);
            }

            sim.Tick(features, hand, default(CreatureHand), 1f / Fps);
            var cam = new Camera(0.4f, 0.2f, 220f, W * 0.5f, H * 0.55f);
            if (sim.Count >= 2)
            {
                DrawRun(raster, cam, sim.Stroke, 1, sim.Count, 1f, 0.62f, 0.2f, 2.8f);
            }
            else
            {
                DrawRun(raster, cam, sim.Wisp, 1, LumenTrailSim.WispPoints, 1f, 0.75f, 0.35f, 1f);
            }
            raster.Dot(cam, sim.HeadX, sim.HeadY, sim.HeadZ, 7, 1f, 0.9f, 0.5f);
            Mark(raster, cam, hand, 1f, 0.85f, 0.4f);
            Log(log, frame, features, beat, sim.SpectrumResponse, sim.HandResponse, hand);
        }

        static void DrawWire(Raster raster, int frame, StreamWriter log)
        {
            var sim = Cache.Wire;
            AudioFeatures features = Drive(frame, out bool beat);
            float time = TimeOf(frame);
            CreatureHand hand = default(CreatureHand);
            if (time > 1.1f)
            {
                bool pinch = time > 2.4f;
                float u = (time - 1.1f) / 2.6f;
                hand = CreatureHand.At(-0.8f + u * 1.6f, -0.2f, (float)Math.Sin(time * 2f) * 0.4f, pinch, pinch ? 1f : 0.4f, true);
            }

            sim.Tick(features, hand, default(CreatureHand), 1f / Fps);
            var cam = new Camera(0.85f, 0.55f, 100f, W * 0.5f, H * 0.58f);
            int edges = sim.LineIndices.Length / 2;
            for (int e = 0; e < edges; e++)
            {
                int a = sim.LineIndices[e * 2];
                int b = sim.LineIndices[e * 2 + 1];
                float h = sim.AudioHeight[a];
                raster.Line(
                    cam,
                    sim.Positions[a * 3], sim.Positions[a * 3 + 1], sim.Positions[a * 3 + 2],
                    sim.Positions[b * 3], sim.Positions[b * 3 + 1], sim.Positions[b * 3 + 2],
                    1f, 0.35f + h, 0.12f, 1.1f);
            }

            Mark(raster, cam, hand, 1f, 0.8f, 0.4f);
            Log(log, frame, features, beat, sim.SpectrumResponse, sim.HandResponse, hand);
        }

        static void DrawVeil(Raster raster, int frame, StreamWriter log)
        {
            var sim = Cache.Veil;
            AudioFeatures features = Drive(frame, out bool beat);
            float time = TimeOf(frame);
            CreatureHand hand = default(CreatureHand);
            if (time > 1.1f)
            {
                float u = (time - 1.1f) / 2.6f;
                hand = CreatureHand.At(0.2f + u * 1.1f, -0.05f, 0.1f, u > 0.55f, 1f, true);
            }

            sim.Tick(features, hand, default(CreatureHand), 1f / Fps);
            var cam = new Camera(0.5f, 0.3f, 160f, W * 0.5f, H * 0.5f);
            for (int i = 0; i < NeuralVeilSim.Blobs; i++)
            {
                raster.Dot(cam, sim.BlobPos[i * 3], sim.BlobPos[i * 3 + 1], sim.BlobPos[i * 3 + 2], i == 0 ? 18 : 12, 0.75f, 0.55f, 0.25f);
            }

            DrawSegments(raster, cam, sim.FilamentLines, NeuralVeilSim.Filaments, 0.3f, 0.9f, 1f, 1.8f);
            Mark(raster, cam, hand, 0.7f, 1f, 0.95f);
            Log(log, frame, features, beat, sim.SpectrumResponse, sim.HandResponse, hand);
        }

        static void DrawGrove(Raster raster, int frame, StreamWriter log)
        {
            AudioFeatures features = Drive(frame, out bool beat);
            CreatureHand world = Sweep(frame, -0.5f, 0.1f, frame > 28);
            var cam = new Camera(0.9f, 0.42f, 62f, W * 0.52f, H * 0.62f);
            raster.Floor(cam, 5f);
            DrawMeadowAt(raster, cam, features, world, TonandiGroveLayout.Meadow);
            DrawBranchAt(raster, cam, features, world, TonandiGroveLayout.Branch);
            DrawQuartetAt(raster, cam, features, world, TonandiGroveLayout.Quartet);
            DrawWireAt(raster, cam, features, world, TonandiGroveLayout.Wire);
            DrawVeilAt(raster, cam, features, world, TonandiGroveLayout.Veil);
            Mark(raster, cam, world, 1f, 1f, 1f);
            Log(log, frame, features, beat, 0f, 0f, world);
        }

        static CreatureHand Local(CreatureHand world, int slot)
        {
            if (!world.Active) return default(CreatureHand);
            world.X -= TonandiGroveLayout.X[slot];
            world.Y -= TonandiGroveLayout.Y[slot];
            world.Z -= TonandiGroveLayout.Z[slot];
            return world;
        }

        static void DrawMeadowAt(Raster raster, Camera cam, AudioFeatures features, CreatureHand world, int slot)
        {
            var sim = Cache.GroveMeadow;
            sim.Tick(features, Local(world, slot), default(CreatureHand), 1f / Fps);
            DrawRunOffset(raster, cam, sim.Points, FilamentMeadowSim.Filaments, FilamentMeadowSim.Segments, slot, 0.15f, 0.85f, 0.95f, 1.1f);
        }

        static void DrawBranchAt(Raster raster, Camera cam, AudioFeatures features, CreatureHand world, int slot)
        {
            var sim = Cache.GroveBranch;
            sim.Tick(features, Local(world, slot), default(CreatureHand), 1f / Fps);
            DrawSegmentsOffset(raster, cam, sim.BoneLines, CrimsonBranchSim.Bones, slot, 1f, 0.28f, 0.3f, 1.6f);
            DrawLoopOffset(raster, cam, sim.Ring, CrimsonBranchSim.RingPoints, slot, 1f, 0.4f, 0.4f, 1.4f);
        }

        static void DrawQuartetAt(Raster raster, Camera cam, AudioFeatures features, CreatureHand world, int slot)
        {
            var sim = Cache.GroveQuartet;
            sim.Tick(features, Local(world, slot), default(CreatureHand), 1f / Fps);
            DrawRunOffset(raster, cam, sim.Points, 4 * TendrilQuartetSim.Tendrils, TendrilQuartetSim.Segments, slot, 0.7f, 0.9f, 0.4f, 1.2f);
        }

        static void DrawWireAt(Raster raster, Camera cam, AudioFeatures features, CreatureHand world, int slot)
        {
            var sim = Cache.GroveWire;
            sim.Tick(features, Local(world, slot), default(CreatureHand), 1f / Fps);
            float ox = TonandiGroveLayout.X[slot];
            float oy = TonandiGroveLayout.Y[slot];
            float oz = TonandiGroveLayout.Z[slot];
            int edges = sim.LineIndices.Length / 2;
            for (int e = 0; e < edges; e += 2)
            {
                int a = sim.LineIndices[e * 2];
                int b = sim.LineIndices[e * 2 + 1];
                raster.Line(cam,
                    sim.Positions[a * 3] + ox, sim.Positions[a * 3 + 1] + oy, sim.Positions[a * 3 + 2] + oz,
                    sim.Positions[b * 3] + ox, sim.Positions[b * 3 + 1] + oy, sim.Positions[b * 3 + 2] + oz,
                    1f, 0.45f, 0.15f, 0.7f);
            }
        }

        static void DrawVeilAt(Raster raster, Camera cam, AudioFeatures features, CreatureHand world, int slot)
        {
            var sim = Cache.GroveVeil;
            sim.Tick(features, Local(world, slot), default(CreatureHand), 1f / Fps);
            DrawSegmentsOffset(raster, cam, sim.FilamentLines, NeuralVeilSim.Filaments, slot, 0.35f, 0.9f, 1f, 1.3f);
        }

        static void DrawRun(Raster raster, Camera cam, float[] src, int lines, int points, float r, float g, float b, float gain, int pointBase = 0)
        {
            for (int i = 0; i < lines; i++)
            {
                int first = pointBase + i * points;
                for (int s = 0; s < points - 1; s++)
                {
                    int a = (first + s) * 3;
                    int c = (first + s + 1) * 3;
                    raster.Line(cam, src[a], src[a + 1], src[a + 2], src[c], src[c + 1], src[c + 2], r, g, b, gain);
                }
            }
        }

        static void DrawRunOffset(Raster raster, Camera cam, float[] src, int lines, int points, int slot, float r, float g, float b, float gain)
        {
            float ox = TonandiGroveLayout.X[slot];
            float oy = TonandiGroveLayout.Y[slot];
            float oz = TonandiGroveLayout.Z[slot];
            for (int i = 0; i < lines; i++)
            {
                int first = i * points;
                for (int s = 0; s < points - 1; s++)
                {
                    int a = (first + s) * 3;
                    int c = (first + s + 1) * 3;
                    raster.Line(cam, src[a] + ox, src[a + 1] + oy, src[a + 2] + oz, src[c] + ox, src[c + 1] + oy, src[c + 2] + oz, r, g, b, gain);
                }
            }
        }

        static void DrawSegments(Raster raster, Camera cam, float[] src, int count, float r, float g, float b, float gain)
        {
            for (int i = 0; i < count; i++)
            {
                int o = i * 6;
                raster.Line(cam, src[o], src[o + 1], src[o + 2], src[o + 3], src[o + 4], src[o + 5], r, g, b, gain);
            }
        }

        static void DrawSegmentsOffset(Raster raster, Camera cam, float[] src, int count, int slot, float r, float g, float b, float gain)
        {
            float ox = TonandiGroveLayout.X[slot];
            float oy = TonandiGroveLayout.Y[slot];
            float oz = TonandiGroveLayout.Z[slot];
            for (int i = 0; i < count; i++)
            {
                int o = i * 6;
                raster.Line(cam, src[o] + ox, src[o + 1] + oy, src[o + 2] + oz, src[o + 3] + ox, src[o + 4] + oy, src[o + 5] + oz, r, g, b, gain);
            }
        }

        static void DrawLoop(Raster raster, Camera cam, float[] src, int count, float r, float g, float b, float gain)
        {
            for (int i = 0; i < count; i++)
            {
                int a = i * 3;
                int c = ((i + 1) % count) * 3;
                raster.Line(cam, src[a], src[a + 1], src[a + 2], src[c], src[c + 1], src[c + 2], r, g, b, gain);
            }
        }

        static void DrawLoopOffset(Raster raster, Camera cam, float[] src, int count, int slot, float r, float g, float b, float gain)
        {
            float ox = TonandiGroveLayout.X[slot];
            float oy = TonandiGroveLayout.Y[slot];
            float oz = TonandiGroveLayout.Z[slot];
            for (int i = 0; i < count; i++)
            {
                int a = i * 3;
                int c = ((i + 1) % count) * 3;
                raster.Line(cam, src[a] + ox, src[a + 1] + oy, src[a + 2] + oz, src[c] + ox, src[c + 1] + oy, src[c + 2] + oz, r, g, b, gain);
            }
        }

        static void Mark(Raster raster, Camera cam, CreatureHand hand, float r, float g, float b)
        {
            if (!hand.Active) return;
            raster.Dot(cam, hand.X, hand.Y, hand.Z, hand.Pinching ? 8 : 5, r, g, b);
        }

        static class Cache
        {
            public static readonly FilamentMeadowSim Meadow = new FilamentMeadowSim();
            public static readonly CrimsonBranchSim Branch = new CrimsonBranchSim();
            public static readonly TendrilQuartetSim Quartet = new TendrilQuartetSim();
            public static readonly LumenTrailSim Trail = new LumenTrailSim();
            public static readonly WireTerrainSim Wire = new WireTerrainSim();
            public static readonly NeuralVeilSim Veil = new NeuralVeilSim();
            public static readonly FilamentMeadowSim GroveMeadow = new FilamentMeadowSim();
            public static readonly CrimsonBranchSim GroveBranch = new CrimsonBranchSim();
            public static readonly TendrilQuartetSim GroveQuartet = new TendrilQuartetSim();
            public static readonly WireTerrainSim GroveWire = new WireTerrainSim();
            public static readonly NeuralVeilSim GroveVeil = new NeuralVeilSim();
        }
    }

    struct Camera
    {
        public readonly float Yaw;
        public readonly float Pitch;
        public readonly float Scale;
        public readonly float Cx;
        public readonly float Cy;

        public Camera(float yaw, float pitch, float scale, float cx, float cy)
        {
            Yaw = yaw;
            Pitch = pitch;
            Scale = scale;
            Cx = cx;
            Cy = cy;
        }

        public void Project(float x, float y, float z, out int sx, out int sy)
        {
            float cyaw = (float)Math.Cos(Yaw);
            float syaw = (float)Math.Sin(Yaw);
            float xr = x * cyaw + z * syaw;
            float zr = -x * syaw + z * cyaw;
            float cp = (float)Math.Cos(Pitch);
            float sp = (float)Math.Sin(Pitch);
            float yr = y * cp - zr * sp;
            sx = (int)(Cx + xr * Scale);
            sy = (int)(Cy - yr * Scale);
        }
    }

    sealed class Raster
    {
        readonly int _w;
        readonly int _h;
        readonly float[] _rgb;

        public Raster(int w, int h)
        {
            _w = w;
            _h = h;
            _rgb = new float[w * h * 3];
        }

        public void Clear()
        {
            Array.Clear(_rgb, 0, _rgb.Length);
        }

        public void Floor(Camera cam, float extent)
        {
            for (float z = -extent; z <= extent; z += extent / 4f)
            {
                Line(cam, -extent, -0.02f, z, extent, -0.02f, z, 0.08f, 0.12f, 0.16f, 0.35f);
            }

            for (float x = -extent; x <= extent; x += extent / 4f)
            {
                Line(cam, x, -0.02f, -extent, x, -0.02f, extent, 0.08f, 0.12f, 0.16f, 0.35f);
            }
        }

        public void Dot(Camera cam, float x, float y, float z, int radius, float r, float g, float b)
        {
            cam.Project(x, y, z, out int sx, out int sy);
            int r2 = radius * radius;
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    Add(sx + dx, sy + dy, r, g, b, 0.85f);
                }
            }
        }

        public void Line(Camera cam, float x0, float y0, float z0, float x1, float y1, float z1, float r, float g, float b, float gain)
        {
            cam.Project(x0, y0, z0, out int sx0, out int sy0);
            cam.Project(x1, y1, z1, out int sx1, out int sy1);
            int dx = Math.Abs(sx1 - sx0);
            int dy = Math.Abs(sy1 - sy0);
            int steps = Math.Max(dx, dy);
            if (steps < 1) steps = 1;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = (int)(sx0 + (sx1 - sx0) * t);
                int y = (int)(sy0 + (sy1 - sy0) * t);
                Add(x, y, r, g, b, gain);
                Add(x + 1, y, r, g, b, gain * 0.45f);
                Add(x, y + 1, r, g, b, gain * 0.45f);
            }
        }

        void Add(int x, int y, float r, float g, float b, float gain)
        {
            if ((uint)x >= (uint)_w || (uint)y >= (uint)_h) return;
            int i = (y * _w + x) * 3;
            _rgb[i] += r * gain;
            _rgb[i + 1] += g * gain;
            _rgb[i + 2] += b * gain;
        }

        public void WritePpm(string path)
        {
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var writer = new BinaryWriter(stream))
            {
                byte[] header = System.Text.Encoding.ASCII.GetBytes("P6\n" + _w + " " + _h + "\n255\n");
                writer.Write(header);
                for (int i = 0; i < _rgb.Length; i++)
                {
                    float v = 1f - (float)Math.Exp(-_rgb[i] * 0.85f);
                    if (v < 0f) v = 0f;
                    if (v > 1f) v = 1f;
                    writer.Write((byte)(v * 255f));
                }
            }
        }
    }
}
