using ScarcityAndSteel.Core.Army;

namespace ScarcityAndSteel.Tests.Army
{
    /// <summary>
    /// The basic and noble recruit lines of the six main cultures, shaped like the official troop trees (ids, levels,
    /// default formations). Tier = (level - 1) / 5, as the game computes it for these levels.
    /// </summary>
    internal static class VanillaLines
    {
        private const TroopRole I = TroopRole.Infantry;
        private const TroopRole A = TroopRole.Archer;
        private const TroopRole X = TroopRole.Crossbow;
        private const TroopRole C = TroopRole.Cavalry;
        private const TroopRole H = TroopRole.HorseArcher;

        // id, parent (null for a root), level, own role
        private static readonly (string id, string parent, int level, TroopRole role)[] Troops =
        {
            ("imperial_recruit", null, 6, I),
            ("imperial_infantryman", "imperial_recruit", 11, I),
            ("imperial_trained_infantryman", "imperial_infantryman", 16, I),
            ("imperial_veteran_infantryman", "imperial_trained_infantryman", 21, I),
            ("imperial_legionary", "imperial_veteran_infantryman", 26, I),
            ("imperial_menavliaton", "imperial_trained_infantryman", 21, I),
            ("imperial_elite_menavliaton", "imperial_menavliaton", 26, I),
            ("imperial_archer", "imperial_recruit", 11, A),
            ("imperial_trained_archer", "imperial_archer", 16, A),
            ("imperial_veteran_archer", "imperial_trained_archer", 21, A),
            ("imperial_palatine_guard", "imperial_veteran_archer", 26, A),
            ("bucellarii", "imperial_veteran_archer", 26, H),
            ("imperial_crossbowman", "imperial_trained_archer", 21, X),
            ("imperial_sergeant_crossbowman", "imperial_crossbowman", 26, X),
            ("imperial_vigla_recruit", null, 11, I),
            ("imperial_equite", "imperial_vigla_recruit", 16, C),
            ("imperial_heavy_horseman", "imperial_equite", 21, C),
            ("imperial_cataphract", "imperial_heavy_horseman", 26, C),
            ("imperial_elite_cataphract", "imperial_cataphract", 31, C),

            ("aserai_recruit", null, 6, I),
            ("aserai_tribesman", "aserai_recruit", 11, I),
            ("aserai_skirmisher", "aserai_tribesman", 16, A),
            ("aserai_archer", "aserai_skirmisher", 21, A),
            ("aserai_master_archer", "aserai_archer", 26, A),
            ("aserai_footman", "aserai_tribesman", 16, I),
            ("aserai_infantry", "aserai_footman", 21, I),
            ("aserai_veteran_infantry", "aserai_infantry", 26, I),
            ("aserai_mameluke_soldier", "aserai_recruit", 11, I),
            ("aserai_mameluke_regular", "aserai_mameluke_soldier", 16, C),
            ("aserai_mameluke_cavalry", "aserai_mameluke_regular", 21, H),
            ("aserai_mameluke_heavy_cavalry", "aserai_mameluke_cavalry", 26, H),
            ("aserai_mameluke_axeman", "aserai_mameluke_soldier", 16, I),
            ("aserai_mameluke_guard", "aserai_mameluke_axeman", 21, I),
            ("mamluke_palace_guard", "aserai_mameluke_guard", 26, I),
            ("aserai_youth", null, 11, C),
            ("aserai_tribal_horseman", "aserai_youth", 16, C),
            ("aserai_faris", "aserai_tribal_horseman", 21, C),
            ("aserai_veteran_faris", "aserai_faris", 26, C),
            ("aserai_vanguard_faris", "aserai_veteran_faris", 31, C),

            ("sturgian_recruit", null, 6, I),
            ("sturgian_warrior", "sturgian_recruit", 11, I),
            ("sturgian_soldier", "sturgian_warrior", 16, I),
            ("sturgian_spearman", "sturgian_soldier", 21, I),
            ("sturgian_shock_troop", "sturgian_spearman", 26, I),
            ("sturgian_veteran_warrior", "sturgian_spearman", 26, I),
            ("sturgian_berzerker", "sturgian_soldier", 21, I),
            ("sturgian_ulfhednar", "sturgian_berzerker", 26, I),
            ("sturgian_woodsman", "sturgian_recruit", 11, I),
            ("sturgian_brigand", "sturgian_woodsman", 16, I),
            ("sturgian_hardened_brigand", "sturgian_brigand", 21, C),
            ("sturgian_horse_raider", "sturgian_hardened_brigand", 26, C),
            ("sturgian_hunter", "sturgian_woodsman", 16, A),
            ("sturgian_archer", "sturgian_hunter", 21, A),
            ("sturgian_veteran_bowman", "sturgian_archer", 26, A),
            ("sturgian_warrior_son", null, 11, I),
            ("varyag", "sturgian_warrior_son", 16, I),
            ("varyag_veteran", "varyag", 21, C),
            ("druzhinnik", "varyag_veteran", 26, C),
            ("druzhinnik_champion", "druzhinnik", 31, C),

            ("vlandian_recruit", null, 6, I),
            ("vlandian_levy_crossbowman", "vlandian_recruit", 11, X),
            ("vlandian_crossbowman", "vlandian_levy_crossbowman", 16, X),
            ("vlandian_hardened_crossbowman", "vlandian_crossbowman", 21, X),
            ("vlandian_sharpshooter", "vlandian_hardened_crossbowman", 26, X),
            ("vlandian_footman", "vlandian_recruit", 11, I),
            ("vlandian_spearman", "vlandian_footman", 16, I),
            ("vlandian_billman", "vlandian_spearman", 21, I),
            ("vlandian_voulgier", "vlandian_billman", 26, I),
            ("vlandian_pikeman", "vlandian_billman", 26, I),
            ("vlandian_swordsman", "vlandian_spearman", 21, I),
            ("vlandian_sergeant", "vlandian_swordsman", 26, I),
            ("vlandian_light_cavalry", "vlandian_footman", 16, C),
            ("vlandian_cavalry", "vlandian_light_cavalry", 21, C),
            ("vlandian_vanguard", "vlandian_cavalry", 26, C),
            ("vlandian_squire", null, 11, C),
            ("vlandian_gallant", "vlandian_squire", 16, C),
            ("vlandian_knight", "vlandian_gallant", 21, C),
            ("vlandian_champion", "vlandian_knight", 26, C),
            ("vlandian_banner_knight", "vlandian_champion", 31, C),

            ("battanian_volunteer", null, 6, I),
            ("battanian_clanwarrior", "battanian_volunteer", 11, I),
            ("battanian_trained_warrior", "battanian_clanwarrior", 16, I),
            ("battanian_picked_warrior", "battanian_trained_warrior", 21, I),
            ("battanian_oathsworn", "battanian_picked_warrior", 26, I),
            ("battanian_scout", "battanian_trained_warrior", 21, C),
            ("battanian_horseman", "battanian_scout", 26, C),
            ("battanian_woodrunner", "battanian_volunteer", 11, I),
            ("battanian_raider", "battanian_woodrunner", 16, I),
            ("battanian_falxman", "battanian_raider", 21, I),
            ("battanian_veteran_falxman", "battanian_falxman", 26, I),
            ("battanian_skirmisher", "battanian_woodrunner", 16, I),
            ("battanian_veteran_skirmisher", "battanian_skirmisher", 21, I),
            ("battanian_wildling", "battanian_veteran_skirmisher", 26, I),
            ("battanian_mounted_skirmisher", "battanian_veteran_skirmisher", 26, C),
            ("battanian_highborn_youth", null, 11, A),
            ("battanian_highborn_warrior", "battanian_highborn_youth", 16, A),
            ("battanian_hero", "battanian_highborn_warrior", 21, A),
            ("battanian_fian", "battanian_hero", 26, A),
            ("battanian_fian_champion", "battanian_fian", 31, A),

            ("khuzait_nomad", null, 6, I),
            ("khuzait_tribal_warrior", "khuzait_nomad", 11, H),
            ("khuzait_raider", "khuzait_tribal_warrior", 16, H),
            ("khuzait_horse_archer", "khuzait_raider", 21, H),
            ("khuzait_heavy_horse_archer", "khuzait_horse_archer", 26, H),
            ("khuzait_horseman", "khuzait_tribal_warrior", 16, C),
            ("khuzait_lancer", "khuzait_horseman", 21, C),
            ("khuzait_heavy_lancer", "khuzait_lancer", 26, C),
            ("khuzait_footman", "khuzait_nomad", 11, I),
            ("khuzait_hunter", "khuzait_footman", 16, A),
            ("khuzait_archer", "khuzait_hunter", 21, A),
            ("khuzait_marksman", "khuzait_archer", 26, A),
            ("khuzait_spearman", "khuzait_footman", 16, I),
            ("khuzait_spear_infantry", "khuzait_spearman", 21, I),
            ("khuzait_darkhan", "khuzait_spear_infantry", 26, I),
            ("khuzait_noble_son", null, 11, H),
            ("khuzait_qanqli", "khuzait_noble_son", 16, H),
            ("khuzait_torguud", "khuzait_qanqli", 21, H),
            ("khuzait_kheshig", "khuzait_torguud", 26, H),
            ("khuzait_khans_guard", "khuzait_kheshig", 31, H)
        };

        /// <summary>Culture id, basic recruit, noble recruit.</summary>
        public static readonly (string culture, string basic, string elite)[] Cultures =
        {
            ("empire", "imperial_recruit", "imperial_vigla_recruit"),
            ("aserai", "aserai_recruit", "aserai_youth"),
            ("sturgia", "sturgian_recruit", "sturgian_warrior_son"),
            ("vlandia", "vlandian_recruit", "vlandian_squire"),
            ("battania", "battanian_volunteer", "battanian_highborn_youth"),
            ("khuzait", "khuzait_nomad", "khuzait_noble_son")
        };

        public static TroopGraph Graph()
        {
            var graph = new TroopGraph();
            foreach (var t in Troops) graph.AddTroop(t.id, (t.level - 1) / 5, t.role);
            foreach (var t in Troops)
            {
                if (t.parent != null) graph.AddUpgrade(t.parent, t.id);
            }

            return graph;
        }
    }
}
