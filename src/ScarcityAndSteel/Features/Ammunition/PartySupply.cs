using System;
using ScarcityAndSteel.Core.Ammunition;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Ammunition
{
    /// <summary>Reads a party's ammunition supply. Read-only; safe on every machine.</summary>
    internal static class PartySupply
    {
        /// <summary>Lord parties and the player's party keep a supply stock; every other party is "unsupplied".</summary>
        public static bool KeepsStock(MobileParty party)
        {
            return party != null && (party.IsMainParty || party.IsLordParty);
        }

        /// <summary>Healthy regular (non-hero) troops with a bow or crossbow.</summary>
        public static int HealthyRangedTroops(MobileParty party)
        {
            var roster = party?.MemberRoster;
            if (roster == null) return 0;
            var count = 0;
            for (var i = 0; i < roster.Count; i++)
            {
                var element = roster.GetElementCopyAtIndex(i);
                var troop = element.Character;
                if (troop == null || troop.IsHero || !troop.IsRanged) continue;
                count += Math.Max(0, element.Number - element.WoundedNumber);
            }

            return count;
        }

        public static int Stock(MobileParty party)
        {
            var item = SupplyItem.Item;
            var roster = party?.ItemRoster;
            return item == null || roster == null ? 0 : Math.Max(0, roster.GetItemNumber(item));
        }

        public static int Stock(ItemRoster roster)
        {
            var item = SupplyItem.Item;
            return item == null || roster == null ? 0 : Math.Max(0, roster.GetItemNumber(item));
        }

        /// <summary>Share of a full load the party's ranged troops carry into battle.</summary>
        public static double CarriedFraction(MobileParty party)
        {
            if (!KeepsStock(party) || SupplyItem.Item == null) return UnsuppliedFraction;
            return AmmoSupply.CarriedFraction(Stock(party), HealthyRangedTroops(party),
                Settings.Double(K.AmmoTroopsPerSupply), Settings.Double(K.AmmoMinPercent));
        }

        /// <summary>Share of a full load carried by parties without a stock (and in custom battles).</summary>
        public static double UnsuppliedFraction
        {
            get
            {
                var p = Settings.Double(K.AmmoUnsuppliedPercent) / 100.0;
                return double.IsNaN(p) ? 1 : Math.Max(0, Math.Min(1, p));
            }
        }

        /// <summary>Adds (or with a negative count removes) supplies. Authority only: Coop replicates this call.</summary>
        public static void Change(ItemRoster roster, int count)
        {
            var item = SupplyItem.Item;
            if (item == null || roster == null || count == 0) return;
            roster.AddToCounts(new EquipmentElement(item), count);
        }

        public static string Summary(MobileParty party)
        {
            if (party == null || SupplyItem.Item == null) return "no supplies item";
            var stock = Stock(party);
            var ranged = HealthyRangedTroops(party);
            return stock + " crate(s) for " + ranged + " ranged troop(s), " +
                   Math.Round(CarriedFraction(party) * 100, MidpointRounding.AwayFromZero) + "% of a full load";
        }
    }
}
