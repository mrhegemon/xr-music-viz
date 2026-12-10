using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A round meadow of light on its own floor, looked down on. Bass lives in the middle and treble at the rim,
    /// so the spectrum reads as rings of growth. Each kick rolls a wave outward that bows the grass, lights the
    /// tips and tosses pollen; mids flutter the blades and swell the lattice seed pods; treble hits spark single
    /// buds; a hand parts the grass. One draw call: <see cref="FilamentMeadowSim"/> holds the state and
    /// XrFilamentMeadow poses it.
    /// </summary>
    public sealed class FilamentMeadowVisual : VisualBase
    {
        // Tónandi Grove grows a wider, lower lawn with a clearing for the viewer to stand in.
        internal float Radius = 1.35f;
        internal float Clearing;
        internal float HeightScale = 1f;
        internal float WaveSpeed = 1.9f;
        internal bool ScreenPointerDepth = true;

        FilamentMeadowSim _sim;
        TonandiDraw _draw;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.FilamentMeadow);
        public override VisualFraming Framing =>
            new VisualFraming(1.42f, FilamentMeadowSim.CentreY, -26f, StagePlacement.Ground);
        public float SpectrumResponse => _sim?.SpectrumResponse ?? 0f;
        public float HandResponse => _sim?.HandResponse ?? 0f;
        public int RibbonVertices => _draw != null && _draw.Mesh != null ? _draw.Mesh.vertexCount : 0;

        public Vector3 BladeTip(int index)
        {
            if (_sim == null) return Vector3.zero;
            _sim.BladePoint(index, 1f, out float x, out float y, out float z);
            return new Vector3(x, y, z);
        }

        protected override void OnBuild()
        {
            _sim = new FilamentMeadowSim(Radius, Clearing, HeightScale)
            {
                WaveSpeed = WaveSpeed,
                ScreenPointerDepth = ScreenPointerDepth,
                FillPoints = false
            };
            var bounds = new Bounds(new Vector3(0f, FilamentMeadowSim.Floor + 0.7f, 0f),
                new Vector3(2f * Radius + 1f, 1.6f, 2f * Radius + 1f));
            _draw = new TonandiDraw(Root, "Meadow", "XrMusicViz/FilamentMeadow", TonandiGeometry.Meadow(_sim),
                _sim.Uniforms, bounds, Context.BarMaterial);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, Aimed(PrimaryHand), Aimed(SecondaryHand), dt);
            _draw.Apply(palette);
        }

        /// <summary>
        /// A mouse or finger on a screen as the spot of floor under it, so the grass parts where it is pointed
        /// whatever the angle of the view. Pointing past the lawn or at the sky touches nothing.
        /// </summary>
        CreatureHand Aimed(VisualHandPoint hand)
        {
            Camera cam = TonandiAim.SightOf(hand);
            if (cam == null) return hand.ToCreatureHand();
            float reach = Radius + 0.4f;
            if (!TonandiAim.OnFloor(cam, Root, hand.LocalPosition, FilamentMeadowSim.Floor, out Vector3 at)
                || at.x * at.x + at.z * at.z > reach * reach)
            {
                return default;
            }

            hand.LocalPosition = at;
            hand.Direct = true;
            return hand.ToCreatureHand();
        }

        protected override void OnTeardown()
        {
            _draw?.Release();
            _draw = null;
            _sim = null;
        }
    }

    /// <summary>Wire seed pod: latitude and longitude bands as thin quads lying on a slightly elongated sphere.</summary>
    public static class LatticePod
    {
        public static Mesh Build(int rings, int meridians, float radius)
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var cols = new System.Collections.Generic.List<Color>();
            var tris = new System.Collections.Generic.List<int>();
            const int steps = 18;
            float w = radius * 0.06f;
            for (int r = 1; r < rings; r++)
            {
                float lat = Mathf.PI * r / rings;
                Band(verts, cols, tris, steps, w, t => Surface(lat, t * Mathf.PI * 2f, radius), true);
            }

            for (int m = 0; m < meridians; m++)
            {
                float lon = Mathf.PI * 2f * m / meridians + 0.2f;
                Band(verts, cols, tris, steps, w, t => Surface(t * Mathf.PI, lon + Mathf.Sin(t * Mathf.PI) * 0.5f, radius), false);
            }

            var mesh = new Mesh { name = "Lattice Pod" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Vector3 Surface(float lat, float lon, float radius)
        {
            float y = Mathf.Cos(lat) * 1.25f; // pods hang slightly long
            float s = Mathf.Sin(lat);
            return new Vector3(Mathf.Cos(lon) * s, y, Mathf.Sin(lon) * s) * radius;
        }

        static void Band(System.Collections.Generic.List<Vector3> verts, System.Collections.Generic.List<Color> cols,
            System.Collections.Generic.List<int> tris, int steps, float width, System.Func<float, Vector3> at, bool closed)
        {
            int start = verts.Count;
            int n = closed ? steps + 1 : steps + 1;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)steps;
                Vector3 p = at(t);
                Vector3 tangent = (at(Mathf.Min(1f, t + 0.01f)) - at(Mathf.Max(0f, t - 0.01f))).normalized;
                Vector3 side = Vector3.Cross(tangent, p.sqrMagnitude > 1e-8f ? p.normalized : Vector3.up).normalized * width;
                verts.Add(p + side);
                verts.Add(p - side);
                // Brighter toward the pod's lower lip, like light pooling in the cage.
                float glow = 0.55f + 0.45f * Mathf.Clamp01(-p.y / 0.08f);
                cols.Add(new Color(glow, glow, glow, 1f));
                cols.Add(new Color(glow, glow, glow, 1f));
            }

            for (int i = 0; i < n - 1; i++)
            {
                int a = start + i * 2;
                tris.Add(a); tris.Add(a + 1); tris.Add(a + 2);
                tris.Add(a + 2); tris.Add(a + 1); tris.Add(a + 3);
            }
        }
    }
}
