using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// All six organisms at once, spread through a walkable volume above the chandelier anchor.
    /// Ribbon meshes keep the combined draw count inside Quest 3, modern iPhone, and XREAL Aura budgets.
    /// </summary>
    public sealed class TonandiGroveVisual : VisualBase
    {
        readonly FilamentMeadowVisual _meadow = new FilamentMeadowVisual();
        readonly CrimsonBranchVisual _branch = new CrimsonBranchVisual();
        readonly TendrilQuartetVisual _quartet = new TendrilQuartetVisual();
        readonly LumenTrailVisual _trail = new LumenTrailVisual();
        readonly WireTerrainVisual _wire = new WireTerrainVisual();
        readonly NeuralVeilVisual _veil = new NeuralVeilVisual();

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.TonandiGrove);
        public float SpectrumResponse { get; private set; }
        public float HandResponse { get; private set; }
        public FilamentMeadowVisual Meadow => _meadow;

        protected override void OnBuild()
        {
            Place(TonandiGroveLayout.Meadow, _meadow);
            Place(TonandiGroveLayout.Branch, _branch);
            Place(TonandiGroveLayout.Quartet, _quartet);
            Place(TonandiGroveLayout.Trail, _trail);
            Place(TonandiGroveLayout.Wire, _wire);
            Place(TonandiGroveLayout.Veil, _veil);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            TickChild(TonandiGroveLayout.Meadow, _meadow, features, palette, dt);
            TickChild(TonandiGroveLayout.Branch, _branch, features, palette, dt);
            TickChild(TonandiGroveLayout.Quartet, _quartet, features, palette, dt);
            TickChild(TonandiGroveLayout.Trail, _trail, features, palette, dt);
            TickChild(TonandiGroveLayout.Wire, _wire, features, palette, dt);
            TickChild(TonandiGroveLayout.Veil, _veil, features, palette, dt);
            SpectrumResponse = (_meadow.SpectrumResponse + _branch.SpectrumResponse + _quartet.SpectrumResponse
                + _trail.SpectrumResponse + _wire.SpectrumResponse + _veil.SpectrumResponse) / 6f;
            HandResponse = Mathf.Max(_meadow.HandResponse, Mathf.Max(_branch.HandResponse,
                Mathf.Max(_quartet.HandResponse, Mathf.Max(_wire.HandResponse, _veil.HandResponse))));
        }

        protected override void OnTeardown()
        {
            _meadow.Teardown();
            _branch.Teardown();
            _quartet.Teardown();
            _trail.Teardown();
            _wire.Teardown();
            _veil.Teardown();
        }

        void Place(int slot, VisualBase visual)
        {
            var go = new GameObject(visual.Name);
            go.transform.SetParent(Root, false);
            go.transform.localPosition = new Vector3(
                TonandiGroveLayout.X[slot],
                TonandiGroveLayout.Y[slot],
                TonandiGroveLayout.Z[slot]);
            visual.Build(go.transform, Context);
        }

        void TickChild(int slot, VisualBase visual, AudioFeatures features, Palette palette, float dt)
        {
            visual.SetHandPoints(Shift(PrimaryHand, slot), Shift(SecondaryHand, slot));
            visual.Tick(features, palette, dt);
        }

        static VisualHandPoint Shift(VisualHandPoint hand, int slot)
        {
            if (!hand.Active) return default;
            hand.LocalPosition -= new Vector3(
                TonandiGroveLayout.X[slot],
                TonandiGroveLayout.Y[slot],
                TonandiGroveLayout.Z[slot]);
            return hand;
        }
    }
}
