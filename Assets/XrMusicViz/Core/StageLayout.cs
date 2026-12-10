using System;

namespace XrMusicViz.Core
{
    /// <summary>Where a visual's centre goes relative to the viewer's eyes in phone AR.</summary>
    public readonly struct StagePose
    {
        /// <summary>Metres ahead, measured level.</summary>
        public readonly float Distance;

        /// <summary>Metres above (positive) or below (negative) eye height.</summary>
        public readonly float Height;

        /// <summary>Degrees the front of the visual tips toward the floor. Negative tips it up.</summary>
        public readonly float Tilt;

        public StagePose(float distance, float height, float tilt)
        {
            Distance = distance;
            Height = height;
            Tilt = tilt;
        }
    }

    /// <summary>
    /// Placement rules. In phone AR each visual hangs in front of the camera at a distance that suits its
    /// size, tipped so it is seen the way its author framed it; on a flat screen the camera backs off until the
    /// visual fits the narrower side. Room-sized scenery (<see cref="Room"/>) gets a fixed pose just ahead of and
    /// above the viewer instead. A headset hangs the whole stage overhead (MusicVizApp.PlaceOverhead), which does
    /// not use these poses. Engine-free so the checks can cover it.
    /// </summary>
    public static class StageLayout
    {
        /// <summary>A sculpture hung a little above eye level.</summary>
        public static StagePose Floating(float radius, float lookUp)
        {
            float distance = Clamp(radius * 1.7f, 2.1f, 3.4f);
            float height = Clamp(0.2f + radius * 0.25f, 0.4f, 0.75f);
            // The viewer sees the centre at Elevation; turning the visual by (Elevation - lookUp) leaves it seen from lookUp.
            return new StagePose(distance, height, Clamp(Elevation(height, distance) - lookUp, -30f, 35f));
        }

        /// <summary>A flat picture turned to face the viewer.</summary>
        public static StagePose Panel(float radius)
        {
            float distance = Clamp(radius * 1.9f, 2f, 3.4f);
            const float height = 0.2f;
            return new StagePose(distance, height, Elevation(height, distance));
        }

        /// <summary>Something with a floor of its own, below eye level and looked down on.</summary>
        public static StagePose Ground(float radius, float lookUp)
        {
            float distance = Clamp(radius * 1.7f, 2f, 3.2f);
            const float height = -0.6f;
            return new StagePose(distance, height, Clamp(Elevation(height, distance) - lookUp, -35f, 35f));
        }

        /// <summary>Room-sized scenery: overhead and around.</summary>
        public static StagePose Room() => new StagePose(0.35f, 0.9f, 0f);

        /// <summary>
        /// Camera distance that fits a sphere of <paramref name="radius"/> into a view with this vertical field
        /// of view and width-to-height ratio.
        /// </summary>
        public static float FitDistance(float radius, float verticalFovDegrees, float aspect)
        {
            float halfV = Clamp(verticalFovDegrees, 10f, 150f) * 0.5f * (float)Math.PI / 180f;
            float halfH = (float)Math.Atan(Math.Tan(halfV) * Math.Max(0.1f, aspect));
            float half = Math.Min(halfV, halfH);
            return Math.Max(0.2f, radius) / (float)Math.Sin(half);
        }

        /// <summary>
        /// The sphere radius that <see cref="FitDistance"/> turns into the camera distance a box of these half
        /// sizes needs: wide pieces are fitted by their width and flat ones by their height, instead of by the
        /// sphere around them. Never larger than <paramref name="sphereRadius"/>, so a box can only bring the
        /// camera closer. The half depth is added on top of the fitted distance.
        /// </summary>
        public static float BoxFitRadius(float halfWidth, float halfHeight, float halfDepth, float sphereRadius,
            float verticalFovDegrees, float aspect)
        {
            if (halfWidth <= 0f || halfHeight <= 0f) return sphereRadius;
            double halfV = Clamp(verticalFovDegrees, 10f, 150f) * 0.5 * Math.PI / 180.0;
            double tanV = Math.Tan(halfV);
            double tanH = tanV * Math.Max(0.1f, aspect);
            double half = Math.Min(halfV, Math.Atan(tanH));
            double distance = Math.Max(halfWidth / tanH, halfHeight / tanV) + Math.Max(0f, halfDepth);
            return Math.Min(sphereRadius, Math.Max(0.2f, (float)(distance * Math.Sin(half))));
        }

        static float Elevation(float height, float distance) => (float)(Math.Atan2(height, distance) * 180.0 / Math.PI);

        static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}
