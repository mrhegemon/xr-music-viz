using UnityEngine;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Gives the glow mesh of the Lantern School and the Kite Swarm the shading of XrMusicViz/FlockShapes: a copy of
    /// the shared flock glow shader with a lantern lit in its own colour, lanterns that swing about their top and a
    /// kite sail that glows where its spars cross. The mesh itself is still the one <see cref="FlockGlow"/> builds.
    /// </summary>
    static class FlockShapes
    {
        /// <summary>
        /// Puts the shapes shader on the glow mesh under <paramref name="root"/>. Returns the new material, which the
        /// caller destroys on teardown, or null when the shader is missing and the shared glow shader stays.
        /// </summary>
        public static Material Apply(Transform root, string label)
        {
            if (root == null) return null;
            Shader shader = Shader.Find("XrMusicViz/FlockShapes");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/FlockShapes is missing.");
                return null;
            }

            var renderer = root.GetComponentInChildren<MeshRenderer>(true);
            if (renderer == null) return null;
            var material = new Material(shader) { name = label + " Shapes" };
            renderer.sharedMaterial = material;
            return material;
        }
    }
}
