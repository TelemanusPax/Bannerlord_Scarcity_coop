using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Core.Food;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Food
{
    /// <summary>
    /// "Food &amp; stockpiles" in the Governance window (lead design 6): stocks and days left, the daily change with
    /// its breakdown, the villages' share, raided villages recovering, refugees, hoard, livestock and meat, and the
    /// requisition and slaughter decrees. Built on the player's machine from synchronised state plus the best food
    /// state it has; the buttons send requests that the authority checks and applies.
    /// </summary>
    internal sealed class FoodGovernanceSection : GovernanceSection
    {
        public override string Id => "food";

        public override string Title => new TextObject("{=sns_food_title}Food & stockpiles").ToString();

        public override int Order => 20;

        public override bool AppliesTo(Settlement settlement)
            => settlement != null && settlement.IsFortification && settlement.Town != null && Settings.On(K.FoodPanel);

        public override bool AppliesTo(Kingdom kingdom) => false;

        public override void OnOpen(Settlement settlement)
        {
            try
            {
                FoodQueries.Ask(settlement?.StringId);
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "Governance window opened");
            }
        }

        public override void Build(Settlement settlement, PanelContent content)
        {
            var town = settlement?.Town;
            if (town == null || content == null) return;
            try
            {
                var input = Read(town);
                foreach (var row in FoodPanel.Build(input)) Render(row, settlement.StringId, content);
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "Governance window section");
                content.Text(new TextObject("{=sns_food_panel_error}The food numbers couldn't be shown (see the Scarcity & Steel log).").ToString(), PanelTone.Bad);
            }
        }

        /// <summary>Reads what the section shows for a town or castle on this machine.</summary>
        internal static FoodPanelInput Read(Town town)
        {
            var rules = FoodConfig.Read();
            var terms = FoodTerms.Compute(town, rules, includeMarket: true);
            var view = terms.View;
            var state = view.Town;
            var explanation = town.FoodChangeExplanation;
            var input = new FoodPanelInput
            {
                Rules = rules,
                Name = town.Name?.ToString() ?? "",
                IsTown = town.IsTown,
                Stocks = town.FoodStocks,
                Limit = town.FoodStocksUpperLimit(),
                Change = explanation.ResultNumber,
                Starving = town.Settlement.IsStarving,
                Besieged = terms.Besieged,
                VillageFood = terms.Besieged ? 0 : terms.VillageFood,
                VillagePotential = terms.PeaceVillages,
                OtherFood = terms.Lands + terms.Market,
                Hoard = state.Hoard,
                Approval = town.Loyalty,
                Plan = terms.Plan ?? new DayPlan(),
                Herd = state.Herd,
                HerdCap = FoodMath.HerdCap(town.Prosperity, rules),
                HerdFill = terms.HerdFill,
                Meat = Math.Min(state.Meat, Math.Max(0, town.FoodStocks)),
                Source = view.Source,
                Waiting = FoodQueries.IsWaiting(town.Settlement.StringId),
                Unreachable = NetworkRole.IsCoopClient && !SnsNet.Available,
                Today = FoodGame.Today(),
                LastRequisitionDay = state.LastRequisitionDay,
                PlayerIsOwner = FoodGame.IsOwnerLeader(town, Hero.MainHero),
                PlayerMaySlaughter = FoodGame.MaySlaughter(town, Hero.MainHero),
            };

            var market = rules.MarketFeed && FoodDonations.IsPlayersFief(town) ? FoodMarkets.SourceFor(town, rules) : null;
            if (market != null)
            {
                input.MarketGoods = FoodMarkets.Goods(market).Sum(stack => stack.Value);
                input.MarketTown = market == town ? null : market.Name?.ToString();
            }

            foreach (var (name, number) in explanation.GetLines())
                input.ChangeLines.Add(new KeyValuePair<string, double>(name ?? "", number));

            foreach (var term in terms.Villages)
            {
                if (double.IsNaN(term.DaysSinceLoot)) continue;
                var left = FoodMath.RaidDaysLeft(term.DaysSinceLoot, rules);
                var looted = term.Village.VillageState == Village.VillageStates.Looted;
                if (left <= 0 && !looted) continue;
                input.Recovering.Add(new RecoveringVillage
                {
                    Name = term.Village.Name?.ToString() ?? "",
                    LootedNow = looted,
                    DaysSinceLoot = term.DaysSinceLoot,
                    Factor = FoodMath.RaidFactor(term.DaysSinceLoot, rules),
                    DaysLeft = left,
                });
            }

            foreach (var kv in state.Refugees)
                input.Refugees.Add(new KeyValuePair<string, double>(FoodGame.NameOf(kv.Key), kv.Value));
            return input;
        }

        private static void Render(FoodRow row, string settlementId, PanelContent content)
        {
            var tone = ToneOf(row.Tone);
            switch (row.Kind)
            {
                case FoodRowKind.Text:
                    content.Text(FoodGame.Show(row.Label), tone);
                    break;
                case FoodRowKind.Line:
                    content.Line(FoodGame.Show(row.Label), FoodGame.Show(row.Value), FoodGame.Show(row.Tooltip), tone);
                    break;
                case FoodRowKind.Meter:
                    content.Meter(FoodGame.Show(row.Label), row.Fraction, FoodGame.Show(row.Value), FoodGame.Show(row.Tooltip), tone);
                    break;
                case FoodRowKind.Button:
                    content.Button(row.Id, FoodGame.Show(row.Label), ActionFor(row, settlementId), row.Enabled,
                        FoodGame.Show(row.Tooltip), FoodGame.Show(row.DisabledReason), FoodGame.Show(row.Confirm));
                    break;
            }
        }

        private static Action ActionFor(FoodRow row, string settlementId)
        {
            if (row.Id == FoodPanel.RequisitionId) return () => Send(FoodGame.TopicRequisition, settlementId, "");
            if (row.Percent > 0)
            {
                var body = row.Percent.ToString(CultureInfo.InvariantCulture);
                return () => Send(FoodGame.TopicSlaughter, settlementId, body);
            }

            return null;
        }

        private static void Send(string topic, string settlementId, string body)
        {
            try
            {
                var problem = SnsNet.Send(topic, settlementId, body);
                if (problem != null)
                    InformationManager.DisplayMessage(new InformationMessage(problem, Colors.Red));
                else
                    FoodQueries.Ask(settlementId);
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "sending " + topic);
            }

            GovernancePanels.NotifyChanged();
        }

        private static PanelTone ToneOf(FoodTone tone)
        {
            switch (tone)
            {
                case FoodTone.Good:
                    return PanelTone.Good;
                case FoodTone.Warning:
                    return PanelTone.Warning;
                case FoodTone.Bad:
                    return PanelTone.Bad;
                default:
                    return PanelTone.Neutral;
            }
        }
    }
}
