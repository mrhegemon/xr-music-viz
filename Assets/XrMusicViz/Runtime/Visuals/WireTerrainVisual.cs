using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A landscape of the music flowing away along the floor: across is frequency (bass in the middle, mirrored),
    /// distance is time. A new ridge of light is laid every 45 ms and each kick's ridge stays lit, so beats march
    /// to the horizon; treble hits glint on the flanks. A hand raises a hill and a pinch pulls it higher.
    /// <see cref="WireTerrainSim"/> keeps the history; XrWireTerrain raises the wires from it as a texture.
    /// </summary>
    public sealed class WireTerrainVisual : VisualBase
    {
        static readonly int HeightsId = Shader.PropertyToID("_Heights");
        static readonly int LevelId = Shader.PropertyToID("_Level");

        // Tónandi Grove sets this lower to make the landscape a distant backdrop.
        internal float Brightness = 1f;

        WireTerrainSim _sim;
        TonandiDraw _draw;
        Texture2D _heights;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.WireTerrain);
        public override VisualFraming Framing =>
            new VisualFraming(1.65f, WireTerrainSim.CentreY, -26f, StagePlacement.Ground);
        public float SpectrumResponse => _sim?.SpectrumResponse ?? 0f;
        public float HandResponse => _sim?.HandResponse ?? 0f;
        public float VertexHeight(int x, int z) => _sim?.VertexHeight(x, z) ?? 0f;

        protected override void OnBuild()
        {
            _sim = new WireTerrainSim { FillPoints = false };
            _heights = new Texture2D(WireTerrainSim.Width, WireTerrainSim.Height, TextureFormat.RFloat, false, true)
            {
                name = "Wire Heights",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var bounds = new Bounds(new Vector3(0f, -0.1f, 0f), new Vector3(3f, 2.2f, 3.2f));
            _draw = new TonandiDraw(Root, "Terrain", "XrMusicViz/WireTerrain", TonandiGeometry.Wire(),
                _sim.Uniforms, bounds, Context.BarMaterial);
            if (_draw.Material == null) return;
            _draw.Material.SetTexture(HeightsId, _heights);
            _draw.Material.SetFloat(LevelId, Brightness);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, Aimed(PrimaryHand), Aimed(SecondaryHand), dt);
            // Straight into the texture's own memory: SetPixelData(float[]) allocates on every call.
            _heights.GetRawTextureData<float>().CopyFrom(_sim.History);
            _heights.Apply(false);
            _draw.Apply(palette);
        }

        /// <summary>
        /// A mouse or finger on a screen as the spot of landscape under it, so the hill rises where it is pointed
        /// whatever the angle of the view. Pointing past the landscape or at the sky touches nothing.
        /// </summary>
        CreatureHand Aimed(VisualHandPoint hand)
        {
            Camera cam = TonandiAim.SightOf(hand);
            if (cam == null) return hand.ToCreatureHand();
            if (!TonandiAim.OnFloor(cam, Root, hand.LocalPosition, WireTerrainSim.Floor, out Vector3 at)
                || Mathf.Abs(at.x) > WireTerrainSim.SpanX * 0.5f + 0.5f
                || Mathf.Abs(at.z) > WireTerrainSim.SpanZ * 0.5f + 0.5f)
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
            CreatureDraw.DestroyOwned(_heights);
            _heights = null;
            _sim = null;
        }
    }
}
