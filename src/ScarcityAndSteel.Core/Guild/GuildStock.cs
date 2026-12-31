using System;

namespace ScarcityAndSteel.Core.Guild
{
    /// <summary>The Guild's counters, as its menu offers them.</summary>
    public enum GuildCounter
    {
        None,
        Weapons,
        Shields,
        Armour,
        Mounts,
        Banners,
    }

    /// <summary>
    /// Which of the game's items the Merchant's Guild sells (DECISIONS MG3): every weapon, shield, ammunition, armour and
    /// piece of clothing, mounts with their harness, and banners; no placeholders, sparring gear, siege ammunition or props. Pure.
    /// </summary>
    public static class GuildStock
    {
        // Words in an item's id that mark gear not meant for sale: test dummies, the arenas' and tournaments' blunt
        // weapons, the training field's, the draught animals of caravans, and what siege engines shoot.
        private static readonly string[] Marks =
        {
            "dummy", "test_", "_test", "placeholder", "template", "debug", "blunt", "sparring", "tournament", "training_",
            "practice_", "wooden_sword", "wooden_2hsword", "ballista", "boulder", "grapeshot", "projectile", "unmountable", "mule_load",
            "campaign_banner", "dragon_banner", // the parties' flags on the map, and the story's quest item in pieces
        };

        // Props of scenes and siege machines that count as weapons in the item list.
        private static readonly string[] Props =
        {
            "torch", "shackle", "horse_whip", "push_fork", "execution_axe", "throwing_stone", "stealth_throwing_stone", "pot",
            "camel_saddle_a", "camel_saddle_b", "flail", "flail_b", // the flails are unfinished: nobody in the game carries one
        };

        /// <summary>The counter for one of the game's item types ("OneHandedWeapon", "BodyArmor", ...).</summary>
        public static GuildCounter CounterOf(string itemType)
        {
            switch (itemType)
            {
                case "OneHandedWeapon":
                case "TwoHandedWeapon":
                case "Polearm":
                case "Thrown":
                case "Bow":
                case "Crossbow":
                case "Sling":
                case "Pistol":
                case "Musket":
                case "Arrows":
                case "Bolts":
                case "SlingStones":
                case "Bullets":
                    return GuildCounter.Weapons;
                case "Shield":
                    return GuildCounter.Shields;
                case "HeadArmor":
                case "BodyArmor":
                case "ChestArmor":
                case "LegArmor":
                case "HandArmor":
                case "Cape":
                    return GuildCounter.Armour;
                case "Horse":
                case "HorseHarness":
                    return GuildCounter.Mounts;
                case "Banner":
                    return GuildCounter.Banners;
                default:
                    return GuildCounter.None;
            }
        }

        /// <summary>Whether an item belongs in the store at all.</summary>
        /// <param name="id">The item's StringId.</param>
        /// <param name="name">Its name as shown; items without one are placeholders.</param>
        /// <param name="itemType">The game's item type.</param>
        /// <param name="value">Its standard value; items worth nothing are placeholders.</param>
        /// <param name="playerMade">Smithed by a player, or an item of the multiplayer game.</param>
        /// <param name="hasModel">Whether it has something to show.</param>
        public static bool IsSold(string id, string name, string itemType, int value, bool playerMade, bool hasModel)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrWhiteSpace(name) || value <= 0 || playerMade || !hasModel) return false;
            if (CounterOf(itemType) == GuildCounter.None) return false;
            if (id.StartsWith("mp_", StringComparison.OrdinalIgnoreCase)) return false;
            foreach (var mark in Marks)
                if (id.IndexOf(mark, StringComparison.OrdinalIgnoreCase) >= 0) return false;
            foreach (var prop in Props)
                if (string.Equals(id, prop, StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        /// <summary>A price from the item's standard value: at least 1 when it costs anything at all.</summary>
        public static int Price(int value, double percent)
        {
            if (value <= 0 || percent <= 0 || double.IsNaN(percent)) return 0;
            return (int)Math.Max(1, Math.Min(int.MaxValue / 2, Math.Round(value * percent / 100)));
        }
    }
}
