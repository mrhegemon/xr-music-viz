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

    /// <summary>
    /// One visualization. Build creates GameObjects under the given root; Tick runs every frame with the latest
    /// features; Teardown releases anything the visual created outside the root (textures, materials).
    /// </summary>
    public abstract class VisualBase
    {
        public abstract string Name { get; }

        protected Transform Root { get; private set; }
        protected VisualContext Context { get; private set; }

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
