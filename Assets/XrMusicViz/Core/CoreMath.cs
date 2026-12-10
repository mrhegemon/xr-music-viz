namespace XrMusicViz.Core
{
    /// <summary>Small math helpers that do not depend on UnityEngine.</summary>
    public static class CoreMath
    {
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;

        public static float Clamp01(float value)
        {
            return value < 0f ? 0f : value > 1f ? 1f : value;
        }

        public static float Clamp(float value, float min, float max)
        {
            return value < min ? min : value > max ? max : value;
        }

        public static int Clamp(int value, int min, int max)
        {
            return value < min ? min : value > max ? max : value;
        }

        /// <summary>Exponential smoothing factor for a frame of length dt and time constant tau (seconds).</summary>
        public static float SmoothingFactor(float dt, float tau)
        {
            if (tau <= 1e-4f) return 1f;
            return 1f - (float)System.Math.Exp(-dt / tau);
        }
    }
}
