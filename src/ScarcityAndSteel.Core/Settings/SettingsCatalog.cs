using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Settings
{
    /// <summary>
    /// Every adjustable value in the mod. Each feature area registers its settings in its own file under
    /// Settings/Areas (a partial class), so areas never edit each other's files.
    ///
    /// Rules for area files:
    ///  * Only implement the matching <c>static partial void RegisterXxx()</c> method and add <c>const string</c>
    ///    keys to <see cref="K"/>. Never add static fields with initialisers here (initialisation order).
    ///  * Every feature has a Bool toggle; every number the spec mentions is a setting whose default is the
    ///    spec value.
    ///  * Keys are lower-case, dot separated, prefixed with the area prefix (e.g. "recruit.").
    /// </summary>
    public static partial class SettingsCatalog
    {
        private static readonly List<SettingDef> Defs = new List<SettingDef>();
        private static readonly Dictionary<string, SettingDef> ByKey = new Dictionary<string, SettingDef>(StringComparer.Ordinal);
        private static readonly List<string> AreaOrder = new List<string>();

        static SettingsCatalog()
        {
            RegisterGeneral();
            RegisterRecruitment();
            RegisterCaptivity();
            RegisterEconomy();
            RegisterGovernance();
            RegisterFood();
            RegisterCharacters();
            RegisterGuild();
            RegisterCampaignAi();
            RegisterDiplomacy();
            RegisterArmour();
            RegisterArmy();
            RegisterTactics();
            RegisterSiege();
            RegisterCavalry();
            RegisterSkills();
            RegisterControlGroups();
            RegisterCulture();
            RegisterTowns();
            RegisterLegends();
            RegisterAshen();
            RegisterCoop();
            RegisterInterface();
            RegisterRts();
        }

        static partial void RegisterRecruitment();
        static partial void RegisterCaptivity();
        static partial void RegisterEconomy();
        static partial void RegisterCampaignAi();
        static partial void RegisterArmour();
        static partial void RegisterArmy();
        static partial void RegisterTactics();
        static partial void RegisterCavalry();
        static partial void RegisterSkills();
        static partial void RegisterControlGroups();
        static partial void RegisterCulture();
        static partial void RegisterInterface();
        static partial void RegisterRts();
        static partial void RegisterGovernance();
        static partial void RegisterFood();
        static partial void RegisterCharacters();
        static partial void RegisterGuild();
        static partial void RegisterDiplomacy();
        static partial void RegisterSiege();
        static partial void RegisterTowns();
        static partial void RegisterCoop();
        static partial void RegisterLegends();
        static partial void RegisterAshen();

        public static IReadOnlyList<SettingDef> All => Defs;

        /// <summary>Area names in display order.</summary>
        public static IReadOnlyList<string> Areas => AreaOrder;

        public static SettingDef Find(string key)
        {
            if (key == null) return null;
            ByKey.TryGetValue(key, out var def);
            return def;
        }

        /// <summary>
        /// Settings that belong to this machine rather than the campaign: the Interface area (settings screen and hotkeys).
        /// The game reads them from the local defaults, never from the campaign, so co-op players each keep their own.
        /// </summary>
        public static bool IsPersonal(SettingDef def) =>
            def != null && (def.Area == AreaNames.Interface || def.Area == AreaNames.RtsCamera || def.Area == AreaNames.RtsCommands);

        /// <summary>The personal-setting check by key (false for unknown keys).</summary>
        public static bool IsPersonal(string key) => IsPersonal(Find(key));

        public static SettingDef Get(string key)
        {
            var def = Find(key);
            if (def == null) throw new KeyNotFoundException("Unknown Scarcity & Steel setting '" + key + "'.");
            return def;
        }

        private static SettingDef Add(SettingDef def)
        {
            if (ByKey.ContainsKey(def.Key)) throw new InvalidOperationException("Duplicate setting key " + def.Key);
            ByKey.Add(def.Key, def);
            Defs.Add(def);
            if (!AreaOrder.Contains(def.Area)) AreaOrder.Add(def.Area);
            return def;
        }

        internal static SettingDef Bool(string area, string key, bool defaultValue, string label, string help)
            => Add(new SettingDef(area, key, SettingKind.Bool, defaultValue ? 1 : 0, 0, 1, label, help, null));

        internal static SettingDef Int(string area, string key, int defaultValue, int min, int max, string label, string help)
            => Add(new SettingDef(area, key, SettingKind.Int, defaultValue, min, max, label, help, null));

        internal static SettingDef Float(string area, string key, double defaultValue, double min, double max, string label, string help)
            => Add(new SettingDef(area, key, SettingKind.Float, defaultValue, min, max, label, help, null));

        internal static SettingDef Choice(string area, string key, int defaultIndex, string[] choices, string label, string help)
            => Add(new SettingDef(area, key, SettingKind.Choice, defaultIndex, 0, choices.Length - 1, label, help, choices));

        /// <summary>Display names of the areas.</summary>
        public static class AreaNames
        {
            public const string General = "General";
            public const string Recruitment = "Recruitment";
            public const string Captivity = "Captivity and ransom";
            public const string Economy = "Party, clan and economy";
            public const string CampaignAi = "Campaign AI";
            public const string Armour = "Armour";
            public const string Army = "Culture armies";
            public const string Tactics = "Battle tactics";
            public const string Cavalry = "Cavalry and horses";
            public const string Skills = "Skills";
            public const string ControlGroups = "Control groups";
            public const string Culture = "Settlement culture";
            public const string Governance = "Government and approval";
            public const string Food = "Food and stockpiles";
            public const string Characters = "Characters and companions";
            public const string Guild = "Merchant's Guild";
            public const string Diplomacy = "War and diplomacy";
            public const string Siege = "Sieges";
            public const string Towns = "Towns";
            public const string Legends = "Legends";
            public const string Ashen = "The Ashen Host";
            public const string Coop = "Co-op";
            public const string Interface = "Interface";
            public const string RtsCamera = "RTS camera";
            public const string RtsCommands = "RTS commands";
        }

        private static void RegisterGeneral()
        {
            const string a = AreaNames.General;
            Bool(a, K.GeneralDebugLog, false, "Verbose logging",
                "Writes detailed diagnostics to the Scarcity & Steel log file. Leave off for normal play.");
            Bool(a, K.GeneralErrorPopups, true, "Show feature errors in game",
                "Shows a red message the first time a feature hits an error in a session, so a misbehaving feature can be switched off.");
            Bool(a, K.GeneralPerfLog, true, "Battle performance log",
                "Writes one line per battle to the Scarcity & Steel log: frames per second, how many frames were slow, the number of soldiers, and how long the game's own battle simulation took each frame. For finding the cause of lag; it costs nothing noticeable.");
            Bool(a, K.GeneralPerfProfile, false, "Battle performance profile",
                "Also times every part of Scarcity & Steel that runs in a battle and adds the most expensive ones to that line. The timing costs a little itself, so leave it off unless you are looking for lag.");
        }
    }

    /// <summary>
    /// Setting keys. Each area adds its own constants in its own file (partial class).
    /// </summary>
    public static partial class K
    {
        public const string GeneralDebugLog = "general.debug_log";
        public const string GeneralErrorPopups = "general.error_popups";
        public const string GeneralPerfLog = "general.perf_log";
        public const string GeneralPerfProfile = "general.perf_profile";
    }
}
