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

    /// <summary>
    /// One visualization. Build creates GameObjects under the given root; Tick runs every frame with the latest
    /// features; Teardown releases anything the visual created outside the root (textures, materials).
    /// </summary>
    public abstract class VisualBase
    {
        public abstract string Name { get; }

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
