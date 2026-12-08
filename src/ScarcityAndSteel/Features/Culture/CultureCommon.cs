using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.Culture
{
    /// <summary>Small helpers shared by the culture and army-template features.</summary>
    internal static class CultureCommon
    {
        /// <summary>
        /// Index of the current campaign day. The small offset keeps a daily tick that fires a hair before midnight
        /// (floating point) on the new day.
        /// </summary>
        public static long Today() => (long)Math.Floor(CampaignTime.Now.ToDays + 0.01);

        /// <summary>StringId of a main culture (one that settlements, kingdoms and recruits belong to), else null.</summary>
        public static string MainCultureId(CultureObject culture) => culture != null && culture.IsMainCulture ? culture.StringId : null;

        public static CultureObject FindCulture(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return MBObjectManager.Instance?.GetObject<CultureObject>(id);
        }

        /// <summary>Towns, castles and villages take part in the mixture (hideouts and special places don't).</summary>
        public static bool TakesPart(Settlement settlement) =>
            settlement != null && (settlement.IsTown || settlement.IsCastle || settlement.IsVillage) && MainCultureId(settlement.Culture) != null;

        /// <summary>Notables of a settlement that are alive, in a fixed order (by StringId).</summary>
        public static List<Hero> LivingNotables(Settlement settlement)
        {
            var list = new List<Hero>();
            var notables = settlement?.Notables;
            if (notables == null) return list;
            foreach (var hero in notables)
            {
                if (hero != null && hero.IsAlive && hero.IsNotable) list.Add(hero);
            }

            list.Sort((a, b) => string.CompareOrdinal(a.StringId, b.StringId));
            return list;
        }
    }
}
