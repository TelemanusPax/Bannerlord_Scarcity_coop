namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>
    /// The exact versions both players need. Coop refuses a player whose module list or versions differ from the
    /// host's, so the setup pins everything. Moving to new releases means changing these values and
    /// Payload\coop-*.sha256 together (docs/DEV_GUIDE.md says how).
    /// </summary>
    public static class Pins
    {
        public const string SteamAppId = "261550";

        /// <summary>The game version this build of the mod and Coop v0.1.9 are made for (bin\Win64_Shipping_Client\Version.xml).</summary>
        public const string GameVersion = "v1.5.7";

        public const string ModId = "ScarcityAndSteel";
        public const string ModName = "Scarcity & Steel";

        public const string CoopId = "Coop";
        /// <summary>The name Coop's SubModule.xml gives, which the launcher shows.</summary>
        public const string CoopName = "Bannerlord Co-op";
        public const string CoopVersion = "v0.1.9";
        public const string CoopZipName = "BannerlordCoop-v0.1.9.zip";
        public const string CoopZipUrl =
            "https://github.com/Bannerlord-Coop-Team/BannerlordCoop/releases/download/v0.1.9/BannerlordCoop-v0.1.9.zip";
        public const string CoopReleasePage = "https://github.com/Bannerlord-Coop-Team/BannerlordCoop/releases/tag/v0.1.9";
        public const string CoopZipSha256 = "73bf6cd30ab31bd175f1cd0e3204dceb29e74e58102d008a7d8865a8163e8cde";
        public const long CoopZipSize = 13512914;

        /// <summary>The folder inside the release zip that becomes Modules\Coop.</summary>
        public const string CoopZipFolder = "Coop";

        /// <summary>Coop's Steam Workshop item. Steam can serve it as another version than the pinned one.</summary>
        public const string CoopWorkshopItem = "3770450698";

        /// <summary>The official modules every co-op player loads, in load order.</summary>
        public static readonly string[] OfficialModules = { "Native", "SandBoxCore", "Sandbox", "StoryMode", "CustomBattle" };

        /// <summary>The whole load order the setup starts the game with: the official modules, Coop, then this mod.</summary>
        public static readonly string[] LoadOrder =
            { "Native", "SandBoxCore", "Sandbox", "StoryMode", "CustomBattle", CoopId, ModId };

        /// <summary>Files the setup and tools\deploy.ps1 leave in a module folder to mark who installed it.</summary>
        public static readonly string[] MarkerFiles = { ".sns-setup", ".sns-dev-deploy" };
    }
}
