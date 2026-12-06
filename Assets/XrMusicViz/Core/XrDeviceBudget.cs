namespace XrMusicViz.Core
{
    /// <summary>
    /// High rendering tier shared by the three headsets this scene is aimed at.
    /// Quest 3 (XR2 Gen 2, about 110°, 72 Hz floor, plan ceiling 150 draws / 200k tris),
    /// a modern iPhone (A-series, 60–120 fps, plan ceiling 100 draws / 150k tris),
    /// and XREAL Aura (Snapdragon Reality Elite puck, 1920×1200 per eye, 70° FOV,
    /// up to 120 Hz, optical see-through).
    /// Density lives in ribbon meshes so a full grove stays near fifty renderers.
    /// Aura's narrower view and see-through optics want bright thin ribbons, not opaque walls.
    /// </summary>
    public static class XrDeviceBudget
    {
        public const int MeadowColumns = 32;
        public const int MeadowRows = 20;
        public const int MeadowSegments = 9;
        public const int MeadowStalks = 12;
        public const int MeadowParticles = 640;
        public const int MurmurationMotes = 900;
        public const float MeadowExtentX = 6.5f;
        public const float MeadowExtentZ = 4.5f;

        public const float BranchScale = 2.05f;
        public const float BranchRootY = -1.2f;
        public const float BranchRing = 1.75f;
        public const float BranchHandRadius = 1.45f;

        public const int QuartetTendrils = 32;
        public const float QuartetReach = 1.35f;
        public const float QuartetSpreadX = 1.85f;
        public const float QuartetSpreadZ = 1.35f;
        public const float QuartetHandRadius = 1.15f;

        public const int TrailCapacity = 200;
        public const int TrailParticles = 360;

        public const int WireWidth = 45;
        public const int WireHeight = 29;
        public const float WireExtentX = 6.6f;
        public const float WireExtentZ = 4.4f;
        public const float WireHandRadius = 0.9f;
        public const int WireParticles = 280;

        public const int VeilFilaments = 36;
        public const float VeilLength = 1.45f;
        public const float VeilBody = 2.5f;
        public const float VeilHandRadius = 2.6f;
        public const int VeilParticles = 240;

        /// <summary>Combined grove renderer ceiling. Under both the Quest 150 and phone 100 draw budgets.</summary>
        public const int GroveRendererCeiling = 72;
    }

    /// <summary>Where each organism sits in the room-scale grove, metres in chandelier space.</summary>
    public static class TonandiGroveLayout
    {
        public const int Meadow = 0;
        public const int Branch = 1;
        public const int Quartet = 2;
        public const int Trail = 3;
        public const int Wire = 4;
        public const int Veil = 5;
        public const int Count = 6;

        public static readonly float[] X = { 0f, 2.8f, 0f, 0f, 0f, -2.2f };
        public static readonly float[] Y = { -0.35f, 0.1f, 0.7f, -0.15f, -1.15f, 1.05f };
        public static readonly float[] Z = { 0f, -0.55f, 0f, 0f, 0.35f, 0.45f };

        public static float SpanX()
        {
            float min = X[0];
            float max = X[0];
            for (int i = 1; i < Count; i++)
            {
                if (X[i] < min) min = X[i];
                if (X[i] > max) max = X[i];
            }

            return (max - min) + XrDeviceBudget.MeadowExtentX;
        }
    }
}
