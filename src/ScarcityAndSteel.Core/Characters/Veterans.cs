using System;
using System.Collections.Generic;
using System.Globalization;

namespace ScarcityAndSteel.Core.Characters
{
    /// <summary>One soldier of the player's own party in the battle just fought.</summary>
    public sealed class Veteran
    {
        public string TroopId;
        public int Tier;
        public int Kills;
        public bool Wounded;
        public bool Dead;
    }

    /// <summary>Who may be promoted to companion after a battle, and how good they become (DECISIONS PR1-PR6). Pure.</summary>
    public static class VeteranRules
    {
        /// <summary>The highest skill and attribute a new companion can start with.</summary>
        public const int MaxSkill = 330;
        public const int MaxAttribute = 10;

        /// <summary>The soldiers who qualify, most kills first (then the higher tier, then the healthy).</summary>
        public static List<Veteran> Eligible(IEnumerable<Veteran> soldiers, int kills, int tier, bool woundedCount)
        {
            var result = new List<Veteran>();
            foreach (var soldier in soldiers ?? Array.Empty<Veteran>())
            {
                if (soldier == null || soldier.Dead || soldier.Kills < Math.Max(1, kills) || soldier.Tier < tier) continue;
                if (soldier.Wounded && !woundedCount) continue;
                result.Add(soldier);
            }

            result.Sort((a, b) =>
            {
                var order = b.Kills.CompareTo(a.Kills);
                if (order == 0) order = b.Tier.CompareTo(a.Tier);
                if (order == 0) order = a.Wounded.CompareTo(b.Wounded);
                return order != 0 ? order : string.CompareOrdinal(a.TroopId, b.TroopId);
            });
            return result;
        }

        /// <summary>A skill of the new companion: the troop's own, and more of what the troop fights with.</summary>
        public static int Skill(int troopValue, bool combatSkill, int bonus)
        {
            var value = Math.Max(0, troopValue);
            if (combatSkill && value > 0) value += Math.Max(0, bonus);
            return Math.Min(MaxSkill, Math.Max(value, 0));
        }

        /// <summary>An attribute after the bonus.</summary>
        public static int Attribute(int value, int bonus) => Math.Max(value, Math.Min(MaxAttribute, value + Math.Max(0, bonus)));

        /// <summary>The request "kills;w" (w: the soldier is wounded, h: healthy).</summary>
        public static string Write(int kills, bool wounded) => kills.ToString(CultureInfo.InvariantCulture) + ";" + (wounded ? "w" : "h");

        public static bool Read(string body, out int kills, out bool wounded)
        {
            kills = 0;
            wounded = false;
            var parts = (body ?? "").Split(';');
            if (parts.Length != 2 || parts[1] != "w" && parts[1] != "h") return false;
            wounded = parts[1] == "w";
            return int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out kills);
        }
    }
}
