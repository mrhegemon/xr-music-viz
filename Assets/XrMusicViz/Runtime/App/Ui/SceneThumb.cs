using UnityEngine;

namespace XrMusicViz.App.Ui
{
    /// <summary>
    /// Fallback art for the scene browser when a captured thumbnail is missing. Each scene gets a
    /// stable colour and a simple motif so empty tiles never look like missing images.
    /// </summary>
    public static class SceneThumb
    {
        const int Width = 160;
        const int Height = 100;

        public static Texture2D Make(string name, string category)
        {
            int hash = StableHash(name);
            Color baseColor = CategoryColor(category);
            Color accent = Color.HSVToRGB(((hash >> 3) & 255) / 255f, 0.55f, 0.95f);
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                name = "Thumb " + name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color[Width * Height];
            int motif = hash & 3;
            for (int y = 0; y < Height; y++)
            {
                float v = y / (float)(Height - 1);
                for (int x = 0; x < Width; x++)
                {
                    float u = x / (float)(Width - 1);
                    Color c = Color.Lerp(baseColor * 0.35f, baseColor, v);
                    float ink = Motif(motif, u, v, hash);
                    pixels[y * Width + x] = Color.Lerp(c, accent, ink);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        static float Motif(int motif, float u, float v, int hash)
        {
            float cx = u - 0.5f;
            float cy = v - 0.5f;
            switch (motif)
            {
                case 0:
                    float bars = Mathf.Abs(Mathf.Sin((u * 9f + (hash & 7)) * Mathf.PI));
                    return v < 0.18f + bars * 0.7f ? 0.85f : 0.08f;
                case 1:
                    float r = Mathf.Sqrt(cx * cx * 1.6f + cy * cy);
                    float ring = Mathf.Abs(r - 0.28f);
                    return ring < 0.045f ? 0.9f : (r < 0.12f ? 0.7f : 0.06f);
                case 2:
                    float wave = 0.5f + 0.28f * Mathf.Sin(u * 14f + (hash & 15));
                    return Mathf.Abs(v - wave) < 0.045f ? 0.9f : 0.07f;
                default:
                    float fold = Mathf.Abs(Mathf.Sin(u * 8f) * Mathf.Cos(v * 7f));
                    return fold > 0.72f ? 0.88f : 0.1f;
            }
        }

        static Color CategoryColor(string category)
        {
            switch (category)
            {
                case "Spectrum": return new Color(0.18f, 0.42f, 0.55f);
                case "Waves": return new Color(0.16f, 0.38f, 0.48f);
                case "Light": return new Color(0.42f, 0.22f, 0.48f);
                case "Fractals": return new Color(0.28f, 0.18f, 0.52f);
                case "Creatures": return new Color(0.18f, 0.4f, 0.32f);
                case "Mobiles": return new Color(0.4f, 0.28f, 0.22f);
                default: return new Color(0.2f, 0.24f, 0.36f);
            }
        }

        static int StableHash(string value)
        {
            unchecked
            {
                int hash = 23;
                if (value == null) return hash;
                for (int i = 0; i < value.Length; i++) hash = hash * 31 + value[i];
                return hash;
            }
        }
    }
}
