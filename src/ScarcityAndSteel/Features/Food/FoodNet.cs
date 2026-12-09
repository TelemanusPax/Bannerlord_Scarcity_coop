using System;
using System.Collections.Generic;
using System.Globalization;
using ScarcityAndSteel.Core.Food;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Food
{
    /// <summary>The decrees' effects. Authority only: they write synchronised game state and the mod's own state.</summary>
    internal static class FoodActions
    {
        public static DecreeInputs DecreeInputsFor(Town town, TownFood state, bool allowed, long today) => new DecreeInputs
        {
            IsTown = town.IsTown,
            Allowed = allowed,
            Besieged = town.IsUnderSiege,
            Starving = town.Settlement.IsStarving,
            Stocks = town.FoodStocks,
            Limit = town.FoodStocksUpperLimit(),
            Change = town.FoodChange,
            Approval = town.Loyalty,
            Hoard = state?.Hoard ?? 0,
            Herd = state?.Herd ?? 0,
            Today = today,
            LastRequisitionDay = state?.LastRequisitionDay ?? -1,
        };

        /// <summary>Moves the seized share of the hoard into the stocks and charges the approval. Returns the food.</summary>
        public static double Requisition(Town town, TownFood state, FoodRules rules, long today)
        {
            var amount = FoodMath.RequisitionAmount(state.Hoard, town.FoodStocks, town.FoodStocksUpperLimit(), rules);
            if (amount <= 0) return 0;
            state.Hoard = Math.Max(0, state.Hoard - amount);
            state.LastRequisitionDay = today;
            town.FoodStocks += (float)amount;
            town.Loyalty -= (float)Math.Max(0, rules.RequisitionCost);
            return amount;
        }

        /// <summary>Slaughters a share of the herd into meat in the stocks (as much as fits). Returns the food.</summary>
        public static double Slaughter(Town town, TownFood state, int percent, FoodRules rules, out double heads)
        {
            heads = FoodMath.SlaughterHeads(state.Herd, percent / 100.0, town.FoodStocks, town.FoodStocksUpperLimit(), rules);
            if (heads <= 0) return 0;
            var food = heads * Math.Max(0, rules.MeatPerHead);
            state.Herd = Math.Max(0, state.Herd - heads);
            state.Meat += food;
            town.FoodStocks += (float)food;
            return food;
        }
    }

    /// <summary>
    /// The food area's messages between players' games and the authority (SnsNet): the requests "food.requisition"
    /// and "food.slaughter" (key: the settlement's StringId; slaughter's body: the percent), and the query
    /// "food.state" (answer: the town's state and its villages', see <see cref="FoodSerializer"/>).
    /// </summary>
    internal static class FoodQueries
    {
        private static readonly HashSet<string> Waiting = new HashSet<string>(StringComparer.Ordinal);
        private static bool _hooked;

        public static void Register()
        {
            SnsNet.OnRequest(FoodGame.TopicRequisition, OnRequisition);
            SnsNet.OnRequest(FoodGame.TopicSlaughter, OnSlaughter);
            SnsNet.OnQuery(FoodGame.TopicState, OnState);
            if (_hooked) return;
            _hooked = true;
            SnsNet.StateReceived += OnStateReceived;
        }

        /// <summary>A player's game: asks the authority for a town's state (no-op on the authority).</summary>
        public static void Ask(string settlementId)
        {
            if (NetworkRole.IsAuthority || string.IsNullOrEmpty(settlementId) || !SnsNet.Available) return;
            lock (Waiting) Waiting.Add(settlementId);
            SnsNet.Query(FoodGame.TopicState, settlementId);
        }

        public static bool IsWaiting(string settlementId)
        {
            if (string.IsNullOrEmpty(settlementId)) return false;
            lock (Waiting) return Waiting.Contains(settlementId);
        }

        public static void Forget()
        {
            lock (Waiting) Waiting.Clear();
        }

        private static void OnStateReceived(string topic, string key)
        {
            if (topic != FoodGame.TopicState) return;
            lock (Waiting) Waiting.Remove(key ?? "");
            GovernancePanels.NotifyChanged();
        }

        // ------------------------------------------------------------------ authority handlers

        private static string OnState(SnsRequest request)
        {
            var behavior = FoodCampaignBehavior.Instance;
            var town = FoodGame.FindFief(request.Key);
            if (behavior == null || town?.Settlement == null) return null;
            var villages = new List<VillageFood>();
            foreach (var village in town.Settlement.BoundVillages)
            {
                var record = behavior.State.Village(village?.Settlement?.StringId);
                if (record != null) villages.Add(record);
            }

            return FoodSerializer.WriteTown(behavior.State.Town(request.Key), villages, FoodGame.Today());
        }

        private static string OnRequisition(SnsRequest request)
        {
            var rules = FoodConfig.Read();
            var town = FoodGame.FindFief(request.Key);
            var behavior = FoodCampaignBehavior.Instance;
            if (town?.Settlement == null || behavior == null) return Text("sns_food_refuse_unknown", "That settlement can't be found in the host's game.");
            var state = behavior.StateFor(town, rules);
            if (state == null) return Text("sns_food_refuse_unknown", "That settlement can't be found in the host's game.");
            var today = FoodGame.Today();
            var inputs = FoodActions.DecreeInputsFor(town, state, FoodGame.IsOwnerLeader(town, request.Sender), today);
            var refusal = FoodDecrees.CheckRequisition(inputs, rules);
            if (refusal != DecreeRefusal.None)
                return FoodGame.Show(FoodTexts.Refusal(refusal, false, town.Name?.ToString(), FoodMath.CooldownLeft(state.LastRequisitionDay, today, rules), rules));

            var amount = FoodActions.Requisition(town, state, rules, today);
            Log.Info("[" + FoodGame.FeatureId + "] " + request.Sender?.StringId + " requisitioned " +
                     amount.ToString("0", CultureInfo.InvariantCulture) + " food in " + request.Key + ".");
            if (request.IsLocal)
            {
                var text = new TextObject("{=sns_food_requisition_done}Requisition in {SETTLEMENT}: {AMOUNT} hoarded food seized for the stores. Approval -{COST}.")
                    .SetTextVariable("SETTLEMENT", town.Name)
                    .SetTextVariable("AMOUNT", Fmt.Num(amount))
                    .SetTextVariable("COST", Fmt.Num(rules.RequisitionCost));
                InformationManager.DisplayMessage(new InformationMessage(text.ToString(), Colors.Yellow));
            }

            GovernancePanels.NotifyChanged();
            return null;
        }

        private static string OnSlaughter(SnsRequest request)
        {
            var rules = FoodConfig.Read();
            var town = FoodGame.FindFief(request.Key);
            var behavior = FoodCampaignBehavior.Instance;
            if (town?.Settlement == null || behavior == null) return Text("sns_food_refuse_unknown", "That settlement can't be found in the host's game.");
            if (!int.TryParse(request.Body, NumberStyles.Integer, CultureInfo.InvariantCulture, out var percent)) percent = 0;
            var state = behavior.StateFor(town, rules);
            if (state == null) return Text("sns_food_refuse_unknown", "That settlement can't be found in the host's game.");
            var today = FoodGame.Today();
            var inputs = FoodActions.DecreeInputsFor(town, state, FoodGame.MaySlaughter(town, request.Sender), today);
            var refusal = FoodDecrees.CheckSlaughter(inputs, percent, rules);
            if (refusal != DecreeRefusal.None) return FoodGame.Show(FoodTexts.Refusal(refusal, true, town.Name?.ToString(), 0, rules));

            var food = FoodActions.Slaughter(town, state, percent, rules, out var heads);
            Log.Info("[" + FoodGame.FeatureId + "] " + request.Sender?.StringId + " slaughtered " + heads.ToString("0.#", CultureInfo.InvariantCulture) +
                     " animals for " + food.ToString("0", CultureInfo.InvariantCulture) + " food in " + request.Key + ".");
            if (request.IsLocal)
            {
                var text = new TextObject("{=sns_food_slaughter_done}{SETTLEMENT}: {HEADS} animals slaughtered, {FOOD} food of meat added to the stores.")
                    .SetTextVariable("SETTLEMENT", town.Name)
                    .SetTextVariable("HEADS", Fmt.Num(heads, "0.#"))
                    .SetTextVariable("FOOD", Fmt.Num(food));
                InformationManager.DisplayMessage(new InformationMessage(text.ToString(), Colors.Yellow));
            }

            GovernancePanels.NotifyChanged();
            return null;
        }

        private static string Text(string id, string text) => new TextObject("{=" + id + "}" + text).ToString();
    }
}
