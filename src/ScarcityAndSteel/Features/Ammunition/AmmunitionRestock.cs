using System;
using System.Globalization;
using ScarcityAndSteel.Core.Ammunition;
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
    /// crates of Ammunition Supplies the player's heroes and ranged troops need for full loads, at the market's price.
    /// The option is shown on machines with a player; the purchase is a request ("ammo.restock") that the authority
    /// checks and applies with the game's own trade action (SellItemsAction, the same one AI lords use), so in co-op the
    /// host makes the trade and Coop carries the items and the gold to everyone.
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
            public int Cost => Count * UnitPrice;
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
                // What the purchase costs; with an empty market, what the missing crates would cost.
                MBTextManager.SetTextVariable(PriceVariable, plan.Count > 0 ? plan.Cost : plan.Needed * plan.UnitPrice);
                if (plan.Count <= 0) return Disabled(args, "The market has no Ammunition Supplies left.");
                var gold = Hero.MainHero?.Gold ?? 0;
                if (gold < plan.Cost) return Disabled(args, "You need " + plan.Cost + " denars for " + plan.Count + " crate(s).");
                if (!SnsNet.Available) return Disabled(args, "The host's game can't be reached yet; use the market instead.");
                Tooltip(args, "Buys " + plan.Count + " crate(s) of Ammunition Supplies at " + plan.UnitPrice + " denars each" +
                              (plan.Count < plan.Needed ? " (all the market has; you need " + plan.Needed + ")" : "") +
                              ": enough for your heroes and ranged troops to carry full loads.");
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
                        ? "Ammunition: buying " + plan.Count + " crate(s) of Ammunition Supplies for " + plan.Cost + " denars (the host makes the trade)."
                        : "Ammunition: bought " + plan.Count + " crate(s) of Ammunition Supplies; you now have " + PartySupply.Stock(party) + ".",
                    Colors.Green));

                args.MenuContext?.Refresh();
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "restock");
            }
        }

        /// <summary>Authority: the player's party buys up to the asked number of crates, never more than it needs.</summary>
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
            var count = Math.Min(asked, plan.Count);
            if (count <= 0) return plan.Needed <= 0 ? "your quivers can already be filled" : "the market has no Ammunition Supplies left";
            if (plan.UnitPrice > 0) count = Math.Min(count, hero.Gold / plan.UnitPrice);
            if (count <= 0) return "not enough denars";

            SellItemsAction.Apply(settlement.Party, party.Party, new ItemRosterElement(SupplyItem.Item, count), count, settlement);
            Log.Info("Ammunition: " + hero.Name + " bought " + count + " crate(s) of Ammunition Supplies in " + settlement.Name + ".");
            return null;
        }

        private static Plan MakePlan(MobileParty party, Settlement settlement)
        {
            var heroes = PartySupply.HeroesUseSupplies(party) ? PartySupply.HeroesNeedingAmmo(party) : 0;
            var needed = AmmoSupply.CratesToFillUp(heroes, PartySupply.HealthyRangedTroops(party), Settings.Double(K.AmmoTroopsPerSupply),
                PartySupply.Stock(party));
            var available = PartySupply.Stock(settlement.ItemRoster);
            return new Plan
            {
                Needed = needed,
                Count = Math.Max(0, Math.Min(needed, available)),
                UnitPrice = Math.Max(0, settlement.Town.GetItemPrice(SupplyItem.Item, party, false)),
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
