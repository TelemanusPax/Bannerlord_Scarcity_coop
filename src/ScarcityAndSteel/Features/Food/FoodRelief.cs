using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Core.Food;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Food
{
    /// <summary>Food given from a player's party to the stores of a player's fief (DECISIONS FD6).</summary>
    public sealed class FoodDonationFeature : Feature
    {
        internal const string FeatureId = "food.donation";

        public override string Id => FeatureId;

        public override string ToggleKey => K.FoodDonation;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            SnsNet.OnRequest(FoodGame.TopicDonate, FoodDonations.OnDonate);
            starter.AddBehavior(new FoodDonationBehavior());
        }

        public override void OnApplicationTick(float dt) => FoodDonationWindow.Tick();

        public override string Describe() => Settings.On(K.FoodDonation) ? "players give food to their fiefs' stores" : "off";
    }

    /// <summary>The players' fiefs take grain and fish from their market before they starve (in the daily food step; DECISIONS FD7).</summary>
    public sealed class FoodMarketFeedFeature : Feature
    {
        public override string Id => "food.market_feed";

        public override string ToggleKey => K.FoodMarketFeed;
    }

    /// <summary>Adds "Donate food" to the menus. Saves nothing.</summary>
    internal sealed class FoodDonationBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
            => CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            if (!NetworkRole.HasLocalPlayer) return;
            try
            {
                FoodDonationMenu.Add(starter);
            }
            catch (Exception ex)
            {
                Log.Error(FoodDonationFeature.FeatureId, ex, "menu option");
            }
        }
    }

    /// <summary>"Donate food (N carried)" in the town and castle menus and in the menu of a besieged fief the player is in.</summary>
    internal static class FoodDonationMenu
    {
        private const string OptionId = "sns_donate_food";
        private const string CountVariable = "SNS_FOOD_CARRIED";

        private static readonly string[][] Menus =
        {
            new[] { "town", "town_wait" },
            new[] { "castle", "town_wait" },
            new[] { "menu_siege_strategies", "menu_siege_strategies_leave" },
        };

        internal static void Add(CampaignGameStarter starter)
        {
            foreach (var menu in Menus)
            {
                starter.AddGameMenuOption(menu[0], OptionId, "{=sns_food_donate_option}Donate food to the stores ({" + CountVariable + "} carried)",
                    Condition, Consequence, false, IndexOf(starter, menu[0], menu[1]));
            }
        }

        private static bool Condition(MenuCallbackArgs args)
        {
            try
            {
                if (!Settings.On(K.FoodDonation)) return false;
                var town = Settlement.CurrentSettlement?.Town;
                if (town == null || !FoodDonations.IsPlayersFief(town)) return false;
                var carried = FoodDonations.Carried(MobileParty.MainParty).Sum(each => each.Count);
                var room = FoodDonation.Room(town.FoodStocks, town.FoodStocksUpperLimit(), FoodConfig.Read());
                MBTextManager.SetTextVariable(CountVariable, carried);
                args.optionLeaveType = GameMenuOption.LeaveType.DonateTroops;
                args.IsEnabled = carried > 0 && room > 0;
                args.Tooltip = carried <= 0
                    ? new TextObject("{=sns_food_donate_none}Your party carries no food.")
                    : room <= 0
                        ? new TextObject("{=sns_food_donate_full}The stores are full.")
                        : new TextObject("{=sns_food_donate_tip}Stores {STOCKS} of {LIMIT}, {CHANGE} a day. Food you give goes straight into them.")
                            .SetTextVariable("STOCKS", Fmt.Num(town.FoodStocks))
                            .SetTextVariable("LIMIT", town.FoodStocksUpperLimit())
                            .SetTextVariable("CHANGE", Fmt.Signed(town.FoodChange));
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(FoodDonationFeature.FeatureId, ex, "menu condition");
                return false;
            }
        }

        private static void Consequence(MenuCallbackArgs args)
        {
            var town = Settlement.CurrentSettlement?.Town;
            SettingsUi.ModScreens.Defer(() => FoodDonationWindow.Open(town)); // next frame, outside the menu's click
        }

        private static int IndexOf(CampaignGameStarter starter, string menuId, string optionId)
        {
            var options = starter.GetPresumedGameMenu(menuId)?.MenuOptions;
            if (options == null) return -1;
            var i = 0;
            foreach (var option in options)
            {
                if (option?.IdString == optionId) return i;
                i++;
            }

            return -1;
        }
    }

    /// <summary>The donation itself: what a party carries, whose fiefs may be fed, and the authority's handler.</summary>
    internal static class FoodDonations
    {
        /// <summary>Owned by a human player's clan (either player's in co-op).</summary>
        internal static bool IsPlayersFief(Town town)
        {
            var owner = town?.Settlement?.OwnerClan?.Leader;
            return owner != null && FoodPlayers.IsHuman(owner);
        }

        /// <summary>The party's food by item, in the baggage's order.</summary>
        internal static List<FoodGift> Carried(MobileParty party)
        {
            var result = new List<FoodGift>();
            var roster = party?.ItemRoster;
            if (roster == null) return result;
            var at = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < roster.Count; i++)
            {
                var element = roster.GetElementCopyAtIndex(i);
                var item = element.EquipmentElement.Item;
                if (item == null || !item.IsFood || element.Amount <= 0) continue;
                if (at.TryGetValue(item.StringId, out var known)) result[known] = new FoodGift(item.StringId, result[known].Count + element.Amount);
                else
                {
                    at[item.StringId] = result.Count;
                    result.Add(new FoodGift(item.StringId, element.Amount));
                }
            }

            return result;
        }

        /// <summary>Takes up to <paramref name="count"/> of one item out of a roster (whatever its modifiers). Returns how many it took.</summary>
        internal static int Remove(ItemRoster roster, ItemObject item, int count)
        {
            var left = count;
            for (var i = roster.Count - 1; i >= 0 && left > 0; i--)
            {
                var element = roster.GetElementCopyAtIndex(i);
                if (element.EquipmentElement.Item != item || element.Amount <= 0) continue;
                var take = Math.Min(left, element.Amount);
                roster.AddToCounts(element.EquipmentElement, -take);
                left -= take;
            }

            return count - left;
        }

        /// <summary>Authority: a player gives food ("grain=120;fish=4") to the fief their party is in.</summary>
        internal static string OnDonate(SnsRequest request)
        {
            if (!Settings.On(K.FoodDonation)) return Text("sns_food_donate_off", "Donating food is switched off.");
            var town = FoodGame.FindFief(request.Key);
            if (town?.Settlement == null) return Text("sns_food_refuse_unknown", "That settlement can't be found in the host's game.");
            if (!IsPlayersFief(town)) return Text("sns_food_donate_not_ours", "Only towns and castles a player owns take donations.");
            var party = request.Sender?.PartyBelongedTo;
            if (party == null || party.LeaderHero != request.Sender || party.CurrentSettlement != town.Settlement)
                return Text("sns_food_donate_not_here", "Your party must be in the settlement to give it food.");

            var rules = FoodConfig.Read();
            var carried = Carried(party).ToDictionary(gift => gift.ItemId, gift => gift.Count, StringComparer.Ordinal);
            var room = FoodDonation.Room(town.FoodStocks, town.FoodStocksUpperLimit(), rules);
            if (room <= 0) return Text("sns_food_donate_full", "The stores are full.");
            var accepted = FoodDonation.Accept(FoodDonation.Read(request.Body), id => carried.TryGetValue(id, out var count) ? count : 0, room);
            var given = 0;
            foreach (var gift in accepted)
            {
                var item = Game.Current.ObjectManager.GetObject<ItemObject>(gift.ItemId);
                if (item != null) given += Remove(party.ItemRoster, item, gift.Count);
            }

            if (given <= 0) return Text("sns_food_donate_gone", "Your party doesn't carry that food any more.");
            var before = town.FoodStocks;
            town.FoodStocks = Math.Min(town.FoodStocksUpperLimit(), Math.Max(0, before) + (float)(given * Math.Max(0.01, rules.FoodPerItem)));
            Log.Info("[" + FoodDonationFeature.FeatureId + "] " + request.Sender.StringId + " gave " + given + " food items to " + request.Key + ": stores " +
                     before.ToString("0", CultureInfo.InvariantCulture) + " -> " + town.FoodStocks.ToString("0", CultureInfo.InvariantCulture) + ".");
            FoodMarkets.Calm(town, before, rules);
            GovernancePanels.NotifyChanged();
            return null;
        }

        private static string Text(string id, string text) => new TextObject("{=" + id + "}" + text).ToString();
    }

    /// <summary>Authority: grain and fish from the market into the stores of the players' own fiefs.</summary>
    internal static class FoodMarkets
    {
        /// <summary>The day's fetching for one fief; called at the end of its daily food step.</summary>
        internal static void Feed(Town town, FoodRules rules)
        {
            if (!rules.MarketFeed || !FoodPlayers.Known || !FoodDonations.IsPlayersFief(town)) return;
            var limit = town.FoodStocksUpperLimit();
            var need = MarketFeed.Need(town.FoodStocks, town.FoodChange, limit, FoodGame.DailyEating(town, 0, rules), rules);
            if (need <= 0) return;
            var source = SourceFor(town, rules);
            if (source == null) return;

            var roster = source.Settlement.ItemRoster;
            var stacks = Goods(source);
            var counts = stacks.Select(stack => stack.Value).ToArray();
            if (source != town)
            {
                var spare = MarketFeed.Spare(counts.Sum(), source.FoodStocks, source.FoodChange, rules);
                for (var i = counts.Length - 1; i >= 0; i--)
                {
                    // Keep back what the town needs, fish first (the castle gets the grain).
                    var others = counts.Take(i).Sum();
                    counts[i] = Math.Max(0, Math.Min(counts[i], spare - others));
                }
            }

            var take = MarketFeed.Take(need, counts, rules);
            var owner = town.Settlement.OwnerClan.Leader;
            var taken = 0;
            var paid = 0;
            for (var i = 0; i < take.Length; i++)
            {
                if (take[i] <= 0) continue;
                var item = stacks[i].Key;
                var count = take[i];
                var each = rules.MarketFeedPrice > 0 ? source.GetItemPrice(item) : 0;
                if (each > 0)
                {
                    var one = MarketFeed.Price(each, rules);
                    if (one > 0) count = Math.Min(count, Math.Max(0, owner.Gold - paid) / one);
                    if (count <= 0) continue;
                    paid += MarketFeed.Price((double)each * count, rules);
                }

                taken += FoodDonations.Remove(roster, item, count);
            }

            if (taken <= 0) return;
            if (paid > 0) GiveGoldAction.ApplyForCharacterToSettlement(owner, source.Settlement, Math.Min(paid, owner.Gold), true);
            var before = town.FoodStocks;
            town.FoodStocks = Math.Min(limit, Math.Max(0, before) + (float)(taken * Math.Max(0.01, rules.FoodPerItem)));
            Log.Info("[food.market_feed] " + town.Settlement.StringId + " took " + taken + " grain and fish from " + source.Settlement.StringId +
                     "'s market" + (paid > 0 ? " for " + paid : "") + ": stores " + before.ToString("0", CultureInfo.InvariantCulture) + " -> " +
                     town.FoodStocks.ToString("0", CultureInfo.InvariantCulture) + " (" + Fmt.Signed(town.FoodChange) + " a day).");
            Calm(town, before, rules);
        }

        /// <summary>A town that was starving and is fed again counts its days towards a rebellion from the start (DECISIONS FD8).</summary>
        internal static void Calm(Town town, float before, FoodRules rules)
        {
            if (!town.IsTown || !MarketFeed.Calms(before, town.FoodStocks, town.FoodChange, rules)) return;
            var days = Governance.GovernanceBehavior.StartOver(town.Settlement);
            if (days > 0) Log.Info("[food.relief] " + town.Settlement.StringId + " has food again; its " + days + " day(s) towards a rebellion start over.");
        }

        /// <summary>
        /// Once after a campaign has loaded, before its first day passes: a starving fief shouldn't wait for its own daily step,
        /// which the game runs after its check for a rebellion.
        /// </summary>
        internal static void FeedAll()
        {
            var rules = FoodConfig.Read();
            foreach (var town in Town.AllFiefs.ToList())
            {
                if (town?.Settlement != null) Feed(town, rules);
            }
        }

        /// <summary>The town whose market feeds a fief: itself, or for a castle its clan's nearest town (neither besieged).</summary>
        internal static Town SourceFor(Town town, FoodRules rules)
        {
            if (town.IsTown) return town;
            if (!rules.MarketFeedCastles || town.IsUnderSiege) return null;
            var fiefs = town.Settlement?.OwnerClan?.Fiefs;
            if (fiefs == null) return null;
            var here = town.Settlement.GetPosition2D;
            Town best = null;
            var nearest = float.MaxValue;
            foreach (var fief in fiefs)
            {
                if (fief == null || !fief.IsTown || fief.IsUnderSiege || fief.Settlement == null) continue;
                var distance = here.DistanceSquared(fief.Settlement.GetPosition2D);
                if (distance >= nearest) continue;
                nearest = distance;
                best = fief;
            }

            return best;
        }

        /// <summary>The market's grain, then its fish.</summary>
        internal static List<KeyValuePair<ItemObject, int>> Goods(Town town)
        {
            var grain = new List<KeyValuePair<ItemObject, int>>();
            var fish = new List<KeyValuePair<ItemObject, int>>();
            var roster = town?.Settlement?.ItemRoster;
            if (roster == null) return grain;
            for (var i = 0; i < roster.Count; i++)
            {
                var element = roster.GetElementCopyAtIndex(i);
                var item = element.EquipmentElement.Item;
                if (item == null || element.Amount <= 0) continue;
                if (item.ItemCategory == DefaultItemCategories.Grain) grain.Add(new KeyValuePair<ItemObject, int>(item, element.Amount));
                else if (item.ItemCategory == DefaultItemCategories.Fish) fish.Add(new KeyValuePair<ItemObject, int>(item, element.Amount));
            }

            grain.AddRange(fish);
            return grain;
        }
    }
}
