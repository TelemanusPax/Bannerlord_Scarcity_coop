using System.Linq;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>
    /// Tales from the Age of Men (TAOM), the Middle-earth overhaul by Haterade and Team TAOM, as the Middle-earth setup
    /// needs it. TAOM's makers don't allow copies of its files anywhere else, so nothing of it is in this setup or its
    /// repository: setup gets the public build from their own server, as their launcher does, and changes nothing in it
    /// (DECISIONS ME3, ME12). When that doesn't work, it offers their launcher.
    /// </summary>
    public static class TaomPins
    {
        public const string Name = "Tales from the Age of Men";
        public const string ShortName = "TAOM";

        /// <summary>The version this mod was made for and tested with. Its makers' server only has the newest one.</summary>
        public const string Version = "v2.0.42.3";

        /// <summary>The checksum over the file list of that version (<see cref="TaomBuild.Fingerprint"/>): public build 2026-12-15-232246.</summary>
        public const string BuildFingerprint = "db4d4988228d7801ece699625e6066f88013e6ddcd93de9c8956246c77231e9e";

        public const string MainId = "TAOM";

        /// <summary>The modules TAOM consists of; all carry TAOM's version.</summary>
        public static readonly string[] Modules = { "TAOM.Dependencies", "TAOM_Map", "LOTRLOME_Armory", MainId };

        /// <summary>The module of TAOM's makers that carries its own systems through Coop. MIT licence.</summary>
        public const string CompatId = "TAOM.CoopCompat";

        /// <summary>
        /// TAOM.CoopCompat for <see cref="Version"/>. Its makers publish it inside the source archive of the co-op tools for
        /// TAOM (by Coodsz); setup takes only this folder out of it.
        /// </summary>
        public static readonly PinnedModule Compat = new PinnedModule(CompatId, "TAOM.CoopCompat", Version,
            new PinnedFile("TAOM.CoopCompat " + Version, "TAOM-Tools-Source-v1.2.35.zip",
                "https://github.com/haterade22/TAOM-CoopTools-Releases/releases/download/v1.2.35/TAOM-Tools-Source-v1.2.35.zip",
                "https://github.com/haterade22/TAOM-CoopTools-Releases/releases/tag/v1.2.35",
                "bd9209c3c8781f6e60193c7a294dc3d4f590e8b0ed9b0644c56e9cb1acdbaf2d", 16362451),
            "TAOM-Tools-Source/compat/TAOM.CoopCompat.157/" + Version, "taom-coopcompat.sha256");

        /// <summary>TAOM's launcher. It brings itself up to date when it starts, so an older one does.</summary>
        public static readonly PinnedFile Launcher = new PinnedFile("the TAOM Launcher", "LOTRAOM.Launcher.exe",
            "https://dl.taommod.com/launcher/windows/2.2.21/LOTRAOM.Launcher.exe",
            DownloadPage,
            "ac0602f1088dc70b0bd4dc9846b85083da96301ae48eccfcd247eef9eef807ad", 140134312);

        public const string DownloadPage = "https://taommod.com/download/";

        /// <summary>What TAOM takes on the drive, roughly. Its launcher keeps a second copy of its own.</summary>
        public const int Gigabytes = 26;

        /// <summary>
        /// TAOM's own order, with Coop, the module between the two and this mod after it: this mod builds on the game's
        /// rules as TAOM left them. Without BirthAndDeath, which TAOM's launcher loads too: Coop refuses it.
        /// </summary>
        public static readonly string[] LoadOrder = new[] { "TAOM.Dependencies" }
            .Concat(Pins.OfficialModules)
            .Concat(new[] { "TAOM_Map", "LOTRLOME_Armory", MainId, Pins.CoopId, CompatId, Pins.ModId })
            .ToArray();

        /// <summary>TAOM's map needs the game's Terrain Quality at Medium (2) or higher; below it the map has no ground.</summary>
        public const string TerrainQualityKey = "terrain_quality";
        public const int LeastTerrainQuality = 2;

        /// <summary>
        /// While this is 0, the game throws away the shaders it has built itself whenever the list of modules changes. TAOM's
        /// troops need thousands that the game doesn't bring, so every switch between the two editions would cost minutes.
        /// </summary>
        public const string KeepShadersKey = "keep_shader_cache_on_module_change";
    }
}
