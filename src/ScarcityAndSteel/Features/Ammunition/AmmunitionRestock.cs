using System;
using System.Globalization;
using ScarcityAndSteel.Core.Ammunition;
using ScarcityAndSteel.Core.Army;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Ammunition
{
    /// <summary>
    /// "Restock ammunition (N denars)" in the town menu (ammo.restock_menu): buys from the town's market just the
    /// Ammunition Supplies the player's heroes and ranged troops need for full loads (one supply per soldier's load),
    /// at exactly ammo.supply_price per supply (1 denar), not the market's price; fewer if the market has fewer.
    /// The option is shown on machines with a player; the purchase is a request ("ammo.restock") that the authority
    /// checks and applies with synchronised vanilla calls (the market's and the party's ItemRoster.AddToCounts,
    /// GiveGoldAction to the town, the town's trade tax as a vanilla trade pays it), so in co-op the host makes the
    /// trade and Coop carries the items and the gold to everyone.
    /// </summary>
    internal static class AmmunitionRestock
    {
        internal const string Topic = "ammo.restock";
        private const string MenuId = "town";
        private const string OptionId = "sns_ammo_restock";
        private const string PriceVariable = "SNS_AMMO_RESTOCK_PRICE";

        private struct Plan
        {
            public int Needed;
            public int Count;
            public int UnitPrice;
            public int Cost => AmmoSupply.RestockCost(Count, UnitPrice);
        }

        /// <summary>On every machine (OnCampaignGameStart): the request runs on the authority.</summary>
        internal static void Register()
        {
            SnsNet.OnRequest(Topic, Handle);
        }

        /// <summary>On machines with a player (OnSessionLaunched), right after the town's Trade option.</summary>
        internal static void AddMenuOption(CampaignGameStarter starter)
        {
            var index = IndexAfter(starter, MenuId, "trade");
            starter.AddGameMenuOption(MenuId, OptionId, "{=!}Restock ammunition ({" + PriceVariable + "} denars)", Condition, Consequence,
                false, index);
        }

        private static bool Condition(MenuCallbackArgs args)
        {
            try
            {
                if (!Settings.On(K.Ammo) || !Settings.On(K.AmmoRestockMenu) || SupplyItem.Item == null) return false;
                var settlement = Settlement.CurrentSettlement;
                var party = MobileParty.MainParty;
                if (settlement == null || !settlement.IsTown || settlement.Town == null || party == null) return false;
                var plan = MakePlan(party, settlement);
                if (plan.Needed <= 0) return false; // every quiver can be filled already

                args.optionLeaveType = GameMenuOption.LeaveType.Trade;
                // What the purchase costs; with an empty market, what the missing supplies would cost.
                MBTextManager.SetTextVariable(PriceVariable, plan.Count > 0 ? plan.Cost : AmmoSupply.RestockCost(plan.Needed, plan.UnitPrice));
                if (plan.Count <= 0) return Disabled(args, "The market has no Ammunition Supplies left.");
                var gold = Hero.MainHero?.Gold ?? 0;
                if (gold < plan.Cost) return Disabled(args, "You need " + plan.Cost + " denars for " + plan.Count + " Ammunition Supplies.");
                if (!SnsNet.Available) return Disabled(args, "The host's game can't be reached yet; use the market instead.");
                Tooltip(args, "Buys " + plan.Count + " Ammunition Supplies at " + plan.UnitPrice + " denar(s) each" +
                              (plan.Count < plan.Needed ? " (all the market has; you need " + plan.Needed + ")" : "") +
                              ": enough for your heroes and ranged troops to carry full loads. " +
                              AmmoText.Description(PartySupply.SoldiersPerSupply));
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "restock option");
                return false;
            }
        }

        private static void Consequence(MenuCallbackArgs args)
        {
            try
            {
                var settlement = Settlement.CurrentSettlement;
                var party = MobileParty.MainParty;
                if (settlement == null || party == null) return;
                var plan = MakePlan(party, settlement);
                if (plan.Count <= 0) return;

                var problem = SnsNet.Send(Topic, settlement.StringId, plan.Count.ToString(CultureInfo.InvariantCulture));
                if (problem != null)
                {
                    InformationManager.DisplayMessage(new InformationMessage("Ammunition: " + problem, Colors.Red));
                    return;
                }

                InformationManager.DisplayMessage(new InformationMessage(NetworkRole.IsCoopClient
                        ? "Ammunition: buying " + plan.Count + " Ammunition Supplies for " + plan.Cost +
                          " denars (the host makes the trade)."
                        : "Ammunition: bought " + plan.Count + " Ammunition Supplies for " + plan.Cost +
                          " denars; you now have " + PartySupply.Stock(party) + ".",
                    Colors.Green));

                args.MenuContext?.Refresh();
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "restock");
            }
        }

        /// <summary>Authority: the player's party buys up to the asked number of supplies, never more than it needs.</summary>
        private static string Handle(SnsRequest request)
        {
            if (!Settings.On(K.Ammo) || !Settings.On(K.AmmoRestockMenu) || SupplyItem.Item == null) return "restocking is switched off";
            var hero = request.Sender;
            var party = hero?.PartyBelongedTo;
            if (party == null || party.LeaderHero != hero) return "only the leader of a party can restock its ammunition";
            var settlement = Settlement.Find(request.Key);
            if (settlement == null || !settlement.IsTown || settlement.Town == null || settlement.Party == null) return "that is not a town";
            if (party.CurrentSettlement != settlement) return "your party is not in " + settlement.Name;
            if (!int.TryParse(request.Body, NumberStyles.Integer, CultureInfo.InvariantCulture, out var asked) || asked <= 0)
                return "unreadable request";

            var plan = MakePlan(party, settlement);
            if (plan.Count <= 0) return plan.Needed <= 0 ? "your quivers can already be filled" : "the market has no Ammunition Supplies left";
            var count = AmmoSupply.RestockCount(asked, plan.Needed, plan.Count, hero.Gold, plan.UnitPrice);
            if (count <= 0) return "not enough denars";

            var cost = Buy(hero, party, settlement, count, plan.UnitPrice);
            Log.Info("Ammunition: " + hero.Name + " bought " + count + " Ammunition Supplies in " + settlement.Name +
                     " for " + cost + " denars.");
            return null;
        }

        /// <summary>
        /// Authority: the trade at the exact price. The supplies move from the market to the party
        /// (ItemRoster.AddToCounts), the hero pays the town (GiveGoldAction.ApplyForCharacterToSettlement), and the town
        /// passes the trade tax on to its owner as SellItemsAction does for any purchase (settlement gold to
        /// Town.TradeTaxAccumulated); every call is one Coop replicates. Returns the denars paid.
        /// </summary>
        private static int Buy(Hero hero, MobileParty party, Settlement settlement, int count, int unitPrice)
        {
            var cost = AmmoSupply.RestockCost(count, unitPrice);
            PartySupply.Change(settlement.ItemRoster, -count);
            PartySupply.Change(party.ItemRoster, count);
            if (cost <= 0) return 0;
            GiveGoldAction.ApplyForCharacterToSettlement(hero, settlement, cost);

            try
            {
                var town = settlement.Town;
                var taxModel = Campaign.Current?.Models?.SettlementTaxModel;
                if (town == null || taxModel == null || settlement.SettlementComponent == null) return cost;
                // Stochastic rounding like the vanilla trade (MBRandom.RoundRandomized), from a stable hash instead.
                var tax = AmmoSupply.RoundStochastic(cost * taxModel.GetTownTaxRatio(town),
                    ArmyTemplates.StableHash(hero.StringId + "|" + settlement.StringId + "|" + (long)CampaignTime.Now.ToHours));
                if (tax <= 0) return cost;
                settlement.SettlementComponent.ChangeGold(-tax);
                town.TradeTaxAccumulated += (int)taxModel.GetTownCommissionChangeBasedOnSecurity(town, tax);
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "restock trade tax");
            }

            return cost;
        }

        private static Plan MakePlan(MobileParty party, Settlement settlement)
        {
            var heroes = PartySupply.HeroesUseSupplies(party) ? PartySupply.HeroesNeedingAmmo(party) : 0;
            var needed = AmmoSupply.SuppliesToFillUp(heroes, PartySupply.HealthyRangedTroops(party), PartySupply.SoldiersPerSupply,
                PartySupply.Stock(party));
            var available = PartySupply.Stock(settlement.ItemRoster);
            return new Plan
            {
                Needed = needed,
                Count = Math.Max(0, Math.Min(needed, available)),
                UnitPrice = PartySupply.SupplyPrice,
            };
        }

        private static int IndexAfter(CampaignGameStarter starter, string menuId, string optionId)
        {
            try
            {
                var options = starter.GetPresumedGameMenu(menuId)?.MenuOptions;
                if (options == null) return -1;
                var i = 0;
                foreach (var option in options)
                {
                    if (option?.IdString == optionId) return i + 1;
                    i++;
                }
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "menu index");
            }

            return -1;
        }

        private static bool Disabled(MenuCallbackArgs args, string tooltip)
        {
            args.IsEnabled = false;
            Tooltip(args, tooltip);
            return true;
        }

        private static void Tooltip(MenuCallbackArgs args, string text) => args.Tooltip = new TextObject("{=!}" + text);
    }
}
