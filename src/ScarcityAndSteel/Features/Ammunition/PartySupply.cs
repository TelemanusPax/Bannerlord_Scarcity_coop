using System;
using ScarcityAndSteel.Core.Ammunition;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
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

        /// <summary>Full loads in one supply (ammo.soldiers_per_supply, 1 by default).</summary>
        public static double SoldiersPerSupply => Settings.Double(K.AmmoSoldiersPerSupply);

        /// <summary>The exact price of one supply in denars (ammo.supply_price, at least 1): the item's value and the restock price.</summary>
        public static int SupplyPrice => Math.Max(1, Settings.Int(K.AmmoSupplyPrice));

        /// <summary>
        /// Share of a full load the party's ranged troops carry into battle. In a player's party the heroes are
        /// supplied first (<see cref="HeroFraction"/>) and the troops share what is left. <paramref name="loadsSpent"/>:
        /// loads the party already shot in an earlier mission of the same battle, not deducted yet (single player).
        /// </summary>
        public static double CarriedFraction(MobileParty party, double loadsSpent = 0)
        {
            if (!KeepsStock(party) || SupplyItem.Item == null) return UnsuppliedFraction;
            var heroes = HeroesUseSupplies(party) ? HeroesNeedingAmmo(party) : 0;
            return AmmoSupply.TroopFractionOfLoads(AmmoSupply.LoadsLeft(Stock(party), SoldiersPerSupply, loadsSpent, Owed(party)), heroes,
                HealthyRangedTroops(party), Settings.Double(K.AmmoMinPercent));
        }

        /// <summary>
        /// The fraction of a supply the player's party already used in earlier battles and still owes, taken off before
        /// the next battle's quivers are filled: one archer whose one supply is half used goes in with half a quiver
        /// (DECISIONS AT26). Single player only. In co-op the fractions live on the server and players' games hold an old
        /// copy, so shares stay whole supplies there, the same on every machine (at most one soldier's load more); AI
        /// parties round instead and owe nothing.
        /// </summary>
        public static double Owed(MobileParty party)
            => !NetworkRole.CoopActive && HeroesUseSupplies(party) ? AmmunitionCampaignBehavior.OwedBy(party) : 0;

        /// <summary>
        /// A player's party (single-player main party, or in co-op any player's party): its heroes take their
        /// ammunition from the party's supplies (ammo.heroes.enabled). AI lords' heroes keep their own kit.
        /// </summary>
        public static bool HeroesUseSupplies(MobileParty party)
        {
            if (party == null || !Settings.On(K.AmmoHeroes) || !KeepsStock(party)) return false;
            if (party.IsMainParty) return true;
            var leader = party.LeaderHero;
            return leader != null && PlayerHeroes.IsHumanPlayer(leader);
        }

        /// <summary>Healthy heroes of the party whose battle equipment holds ammunition (<see cref="CarriesAmmo"/>).</summary>
        public static int HeroesNeedingAmmo(MobileParty party)
        {
            var roster = party?.MemberRoster;
            if (roster == null) return 0;
            var thrown = Settings.On(K.AmmoHeroesThrown);
            var count = 0;
            for (var i = 0; i < roster.Count; i++)
            {
                var element = roster.GetElementCopyAtIndex(i);
                var troop = element.Character;
                if (troop == null || !troop.IsHero || element.Number - element.WoundedNumber <= 0) continue;
                if (CarriesAmmo(troop.HeroObject, thrown)) count++;
            }

            return count;
        }

        /// <summary>
        /// The hero's battle equipment holds arrows, bolts or other ammunition, or (with <paramref name="thrown"/>)
        /// throwing weapons: the same test the battle applies to the agent's weapons (IsAnyAmmo, IsAnyConsumable).
        /// </summary>
        public static bool CarriesAmmo(Hero hero, bool thrown)
        {
            var equipment = hero?.BattleEquipment;
            if (equipment == null) return false;
            for (var slot = EquipmentIndex.Weapon0; slot <= EquipmentIndex.Weapon3; slot++)
            {
                var weapons = equipment[slot].Item?.WeaponComponent?.Weapons;
                if (weapons == null) continue;
                foreach (var weapon in weapons)
                {
                    if (weapon != null && (weapon.IsAmmo || (thrown && weapon.IsConsumable))) return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Share of a full load each hero of a player's party carries; 1 (own kit) for every other party.
        /// <paramref name="loadsSpent"/> as in <see cref="CarriedFraction"/>.
        /// </summary>
        public static double HeroFraction(MobileParty party, double loadsSpent = 0)
        {
            if (SupplyItem.Item == null || !HeroesUseSupplies(party)) return 1;
            return AmmoSupply.HeroFractionOfLoads(AmmoSupply.LoadsLeft(Stock(party), SoldiersPerSupply, loadsSpent, Owed(party)),
                HeroesNeedingAmmo(party), Settings.Double(K.AmmoMinPercent));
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

        /// <summary>sns.status: "20 Ammunition Supplies for 15 ranged troop(s), 100% of a full load; 1 hero(es) ... (one supply fills one soldier's quivers)".</summary>
        public static string Summary(MobileParty party)
        {
            if (party == null || SupplyItem.Item == null) return "no supplies item";
            var text = Stock(party) + " Ammunition Supplies for " + HealthyRangedTroops(party) + " ranged troop(s), " +
                       Math.Round(CarriedFraction(party) * 100, MidpointRounding.AwayFromZero) + "% of a full load";
            if (HeroesUseSupplies(party))
                text += "; " + HeroesNeedingAmmo(party) + " hero(es) with ammunition, " +
                        Math.Round(HeroFraction(party) * 100, MidpointRounding.AwayFromZero) + "% of a full load";
            var description = AmmoText.Description(SoldiersPerSupply).TrimEnd('.');
            return text + " (" + char.ToLowerInvariant(description[0]) + description.Substring(1) + ")";
        }
    }
}
