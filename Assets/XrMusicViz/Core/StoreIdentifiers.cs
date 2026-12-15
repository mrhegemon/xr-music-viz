namespace XrMusicViz.Core
{
    /// <summary>
    /// Application ids and Android target SDK levels for store builds.
    /// The Quest / Horizon binary keeps <see cref="QuestApplicationId"/>.
    /// Google Play bundles share the phone id. Android XR development APKs have a separate id.
    /// Apple team <see cref="AppleTeamId"/> is unchanged.
    /// </summary>
    public static class StoreIdentifiers
    {
        public const string QuestApplicationId = "com.mrhegemon.xrmusicviz";
        public const string PhoneArApplicationId = "com.mrhegemon.xrmusicviz.phone";
        public const string AndroidXrApplicationId = "com.mrhegemon.xrmusicviz.xr";
        public const string PicoApplicationId = "com.mrhegemon.xrmusicviz.pico";
        public const string AppleTeamId = "68U45V853Y";
        public const string PrivacyPolicyUrl = "https://github.com/mrhegemon/xr-music-viz/blob/main/docs/privacy.md";

        /// <summary>Quest accepts API 34 in this tree. Do not raise it with the phone Play target.</summary>
        public const int QuestTargetSdk = 34;

        /// <summary>New Play phone apps target API 36. This profile is not the Quest build.</summary>
        public const int PhoneArTargetSdk = 36;

        /// <summary>Android XR Play floor is API 34. Left there so the Quest target is not pulled up.</summary>
        public const int AndroidXrTargetSdk = 34;

        /// <summary>Pico 4 class headsets stay on API 34. This is not the phone Play target.</summary>
        public const int PicoTargetSdk = 34;

        public static string ApplicationId(AndroidLaunchProfile.Kind kind)
        {
            if (kind == AndroidLaunchProfile.Kind.PhoneAr) return PhoneArApplicationId;
            if (kind == AndroidLaunchProfile.Kind.AndroidXr) return AndroidXrApplicationId;
            if (kind == AndroidLaunchProfile.Kind.Pico) return PicoApplicationId;
            return QuestApplicationId;
        }

        public static int TargetSdk(AndroidLaunchProfile.Kind kind)
        {
            if (kind == AndroidLaunchProfile.Kind.PhoneAr) return PhoneArTargetSdk;
            if (kind == AndroidLaunchProfile.Kind.AndroidXr) return AndroidXrTargetSdk;
            if (kind == AndroidLaunchProfile.Kind.Pico) return PicoTargetSdk;
            return QuestTargetSdk;
        }
    }
}
