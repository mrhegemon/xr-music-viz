using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Shared resources handed to every visual.</summary>
    public sealed class VisualContext
    {
        /// <summary>Unlit, single-colour material (Unlit/Color). Colour is set per object with a property block.</summary>
        public Material BarMaterial;

        /// <summary>Unlit material that samples a texture (Unlit/Texture).</summary>
        public Material TexturedMaterial;

        /// <summary>Number of analysis bands visuals should expect.</summary>
        public int BandCount;
    }

    /// <summary>Pointer sample in the chandelier's local space. Hands, controllers, and the desktop mouse fill this.</summary>
    public struct VisualHandPoint
    {
        public bool Active;
        public Vector3 LocalPosition;
        public bool Pinching;
        public float Strength;
        /// <summary>Tracked XR hand. Presence draws; mouse and controllers draw while pinching.</summary>
        public bool Direct;

        public CreatureHand ToCreatureHand()
        {
            return new CreatureHand
            {
                Active = Active,
                X = LocalPosition.x,
                Y = LocalPosition.y,
                Z = LocalPosition.z,
                Pinching = Pinching,
                Strength = Strength,
                Direct = Direct
            };
        }
    }

    /// <summary>Where a visual wants to sit relative to the viewer.</summary>
    public enum StagePlacement
    {
        /// <summary>A sculpture hung in front of the viewer, a little above eye level, tipped toward them.</summary>
        Floating,

        /// <summary>A flat picture that should face the viewer squarely.</summary>
        Panel,

        /// <summary>Room-scale scenery that surrounds the viewer overhead.</summary>
        Room,

        /// <summary>Something with a floor of its own: hung below eye level and looked down on.</summary>
        Ground
    }

    /// <summary>How to frame a visual: a sphere around it, and how a flat screen should look at it.</summary>
    public readonly struct VisualFraming
    {
        /// <summary>Radius in metres of a sphere that holds the visual's interesting parts.</summary>
        public readonly float Radius;

        /// <summary>Height of that sphere's centre above the visual's root.</summary>
        public readonly float CenterY;

        /// <summary>Degrees a flat-screen camera looks up at it. Negative looks down on it.</summary>
        public readonly float LookUp;

        public readonly StagePlacement Placement;

        /// <summary>
        /// Half width, half height and half depth in metres of the box that really holds the visual, seen from the
        /// front. The flat-screen camera fits this box when it is given (width and height above zero), so a wide
        /// strip fills a landscape screen instead of being fitted by the sphere around it. Zero means "use the
        /// radius". It changes only how far the flat camera backs off, never the headset or phone-AR placement.
        /// </summary>
        public readonly float HalfWidth;
        public readonly float HalfHeight;
        public readonly float HalfDepth;

        public VisualFraming(float radius, float centerY = 0f, float lookUp = 18f, StagePlacement placement = StagePlacement.Floating,
            float halfWidth = 0f, float halfHeight = 0f, float halfDepth = 0f)
        {
            Radius = radius;
            CenterY = centerY;
            LookUp = lookUp;
            Placement = placement;
            HalfWidth = halfWidth;
            HalfHeight = halfHeight;
            HalfDepth = halfDepth;
        }

        /// <summary>The sphere radius the flat camera should fit for a screen with this shape.</summary>
        public float FitRadius(float verticalFovDegrees, float aspect) =>
            StageLayout.BoxFitRadius(HalfWidth, HalfHeight, HalfDepth, Radius, verticalFovDegrees, aspect);
    }

    /// <summary>
    /// One visualization. Build creates GameObjects under the given root; Tick runs every frame with the latest
    /// features; Teardown releases anything the visual created outside the root (textures, materials).
    /// </summary>
    public abstract class VisualBase
    {
        public abstract string Name { get; }

        /// <summary>How the app should place and frame this visual.</summary>
        public virtual VisualFraming Framing => VisualFramings.For(Name);

        protected Transform Root { get; private set; }
        protected VisualContext Context { get; private set; }
        protected VisualHandPoint PrimaryHand { get; private set; }
        protected VisualHandPoint SecondaryHand { get; private set; }

        /// <summary>Latest pointer samples. Safe to call before <see cref="Tick"/>.</summary>
        public void SetHandPoints(VisualHandPoint primary, VisualHandPoint secondary)
        {
            PrimaryHand = primary;
            SecondaryHand = secondary;
        }

        protected CreatureHand PrimaryCreature => PrimaryHand.ToCreatureHand();
        protected CreatureHand SecondaryCreature => SecondaryHand.ToCreatureHand();

        public void Build(Transform root, VisualContext context)
        {
            Root = root;
            Context = context;
            OnBuild();
        }

        public void Teardown()
        {
            OnTeardown();
            Root = null;
            Context = null;
        }

        public abstract void Tick(AudioFeatures features, Palette palette, float dt);

        protected abstract void OnBuild();

        protected virtual void OnTeardown()
        {
        }
    }
}
