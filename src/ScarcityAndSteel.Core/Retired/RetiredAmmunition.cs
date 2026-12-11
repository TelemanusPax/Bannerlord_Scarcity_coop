using System.Globalization;

namespace ScarcityAndSteel.Core.Retired
{
    /// <summary>
    /// What is left of arrow logistics, removed in 1.4.0 (DECISIONS AT31): the old Ammunition Supplies item, which saves
    /// from earlier versions may still hold, and the texts of its removal from the world. Pure; the game side finds and
    /// removes the item.
    /// </summary>
    public static class RetiredAmmunition
    {
        /// <summary>The old item's id (sns_items.xml), kept defined so that saves holding it load.</summary>
        public const string ItemId = "sns_ammunition_supplies";

        /// <summary>
        /// The log line after a load took the supplies out of the world, or null when there were none: how many, from how
        /// many parties and settlements, and how many were the player's own.
        /// </summary>
        public static string LogLine(int supplies, int parties, int settlements, int players)
        {
            if (supplies <= 0) return null;
            var places = parties > 0 && settlements > 0
                ? Count(parties, "party", "parties") + " and " + Count(settlements, "settlement", "settlements")
                : parties > 0 ? Count(parties, "party", "parties")
                : settlements > 0 ? Count(settlements, "settlement", "settlements")
                : "the world";
            return "Arrow logistics was removed in 1.4.0: took " + supplies.ToString(CultureInfo.InvariantCulture) + " Ammunition Supplies" +
                   " out of " + places + (players > 0 ? " (" + players.ToString(CultureInfo.InvariantCulture) + " of them your party's)" : string.Empty) +
                   "; they no longer do anything, and every battle starts with full quivers.";
        }

        /// <summary>The message the player sees when their own party held supplies, or null when it held none.</summary>
        public static string PlayerMessage(int players)
        {
            if (players <= 0) return null;
            return "Arrow logistics has been removed: your party's " + players.ToString(CultureInfo.InvariantCulture) + " Ammunition Supplies" +
                   " are gone, and your troops start every battle with full quivers, as in the base game.";
        }

        private static string Count(int n, string one, string many)
            => n.ToString(CultureInfo.InvariantCulture) + " " + (n == 1 ? one : many);
    }
}
