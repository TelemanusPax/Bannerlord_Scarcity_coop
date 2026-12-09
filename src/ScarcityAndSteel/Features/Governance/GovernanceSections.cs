using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ScarcityAndSteel.Core.Governance;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Governance
{
    /// <summary>Small text helpers of the area's Governance sections.</summary>
    internal static class SectionText
    {
        /// <summary>The lines of an ExplainedNumber, one per row ("Name: +1.5"), or "" when it has none.</summary>
        public static string Lines(ExplainedNumber number)
        {
            var sb = new StringBuilder();
            try
            {
                foreach (var (name, value) in number.GetLines())
                {
                    if (string.IsNullOrEmpty(name) || Math.Abs(value) < 0.005f) continue;
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(name).Append(": ").Append(Gov.Signed(value, "0.##"));
                }
            }
            catch (Exception ex)
            {
                Log.Debug("[" + GovernanceWindowFeature.FeatureId + "] lines: " + ex.Message);
            }

            return sb.ToString();
        }

        public static PanelTone SignTone(double value, double margin = 0.05)
            => value > margin ? PanelTone.Good : value < -margin ? PanelTone.Bad : PanelTone.Neutral;

        public static string Gold(double value) => Math.Round(value).ToString("#,0", CultureInfo.InvariantCulture);

        public static string Share(double fraction) => Math.Round(fraction * 100).ToString("0", CultureInfo.InvariantCulture) + "%";

        /// <summary>Asks the host for a settlement's rate and rebellion days (co-op players' games only).</summary>
        public static void QuerySettlement(Settlement settlement)
        {
            if (settlement == null || !NetworkRole.IsCoopClient || !SnsNet.Available) return;
            SnsNet.Query(Gov.StateTopic, GovStateText.SettlementKey(settlement.StringId));
        }
    }

    /// <summary>
    /// "Approval" (Order 0): the approval meter (zones: rebellion risk, unrest, content; the mark is the target), today's
    /// change, the target and its parts, and what approval does here. Villages show their town's or castle's.
    /// </summary>
    internal sealed class ApprovalSection : GovernanceSection
    {
        public override string Id => "approval";
        public override string Title => "Approval";
        public override int Order => 0;

        public override bool AppliesTo(Settlement settlement) => Gov.ApprovalTown(settlement) != null;

        public override void OnOpen(Settlement settlement) => SectionText.QuerySettlement(Gov.ApprovalTown(settlement)?.Settlement);

        public override void Build(Settlement settlement, PanelContent content)
        {
            var town = Gov.ApprovalTown(settlement);
            if (town == null) return;
            var castle = town.IsCastle;
            var home = Gov.Name(town.Settlement);
            if (settlement.IsVillage)
                content.Text("The villagers share the approval of " + home + ", the " + (castle ? "castle" : "town") + " their village belongs to.");

            var rebellionLine = Gov.GameRebellionLine();
            var unrestLine = Gov.GameUnrestLine();
            var contentFrom = Gov.ContentFrom();
            var loyalty = town.Loyalty;
            var zone = Gov.Zone(loyalty);
            var report = Settings.On(K.GovApproval) && ApprovalCalc.Applies(town) ? ApprovalCalc.Compute(town, true) : null;

            content.Meter("Approval", loyalty / 100f, Gov.Number(loyalty) + " " + Gov.ZoneName(zone, castle),
                MeterTooltip(castle, rebellionLine, unrestLine, contentFrom, report), Gov.ZoneTone(zone));
            MeterMarks.Attach(content.Items[content.Items.Count - 1], new MeterMarks
            {
                RebellionLine = rebellionLine / 100f,
                UnrestLine = unrestLine / 100f,
                ContentFrom = contentFrom / 100f,
                Target = report != null ? (float)(report.Breakdown.Target / 100.0) : -1f,
            });

            var change = town.LoyaltyChangeExplanation;
            var changeLines = SectionText.Lines(change);
            content.Line("Change today", Gov.Signed(change.ResultNumber, "0.##"),
                "Today's change of approval" + (changeLines.Length > 0 ? ":\n" + changeLines : "."), SectionText.SignTone(change.ResultNumber));

            if (report != null) Parts(town, report, content);
            else content.Text("Population approval is switched off in the settings (Government and approval): approval follows the game's own loyalty rules.");

            Consequences(town, loyalty, rebellionLine, unrestLine, content);
        }

        private static string MeterTooltip(bool castle, int rebellionLine, int unrestLine, int contentFrom, ApprovalReport report)
        {
            var text = "Approval is the game's loyalty, 0 to 100. ";
            text += castle
                ? "Castles never rebel; at or below " + unrestLine + " their people are unhappy, at or below " + rebellionLine + " very unhappy."
                : "At or below " + unrestLine + " the town is in unrest; at or below " + rebellionLine + " it may rebel.";
            text += " From " + contentFrom + " the people are content.";
            if (report != null) text += " The mark shows where approval is heading (" + Gov.Number(report.Breakdown.Target) + ").";
            return text;
        }

        private static void Parts(Town town, ApprovalReport report, PanelContent content)
        {
            var b = report.Breakdown;
            var p = Gov.ApprovalParams();
            content.Line("Heading toward", Gov.Number(b.Target) + " (" + ApprovalCalc.MainReason(b) + ")",
                "Each day approval moves " + SectionText.Share(p.RateUp) + " of the way up toward this, or " + SectionText.Share(p.RateDown) +
                " of the way down, at most " + Gov.Number(p.MaxDailyMove, "0.#") + " points. It is the sum of the parts below" +
                (b.RawTarget > 100 || b.RawTarget < 0 ? " (" + Gov.Number(b.RawTarget) + ", kept between 0 and 100)." : "."),
                Gov.ZoneTone(Gov.Zone(b.Target)));

            var poor = town.IsCastle ? p.CastlePoorProsperity : p.TownPoorProsperity;
            var rich = town.IsCastle ? p.CastleRichProsperity : p.TownRichProsperity;
            content.Line("Living conditions", Gov.Number(b.Living),
                "Prosperity " + SectionText.Gold(town.Prosperity) + ", " + SectionText.Share(b.ProsperityShare) + " of the way from a poor " +
                (town.IsCastle ? "castle" : "town") + " (" + SectionText.Gold(poor) + ") to a rich one (" + SectionText.Gold(rich) + "). Fed people of the poorest place settle near " +
                Gov.Number(p.LivingPoor) + ", of the richest near " + Gov.Number(p.LivingRich) + ".");

            content.Line("Food", FoodValue(b), FoodTooltip(town, b, p),
                b.FoodState == FoodState.Starving ? PanelTone.Bad : b.FoodState == FoodState.Low ? PanelTone.Warning : PanelTone.Good);

            content.Line("Security", Gov.Signed(b.Security),
                "Security " + Gov.Number(town.Security) + ". At " + Gov.Number(p.SecurityPivot) + " it costs nothing; at 0 it costs " +
                Gov.Number(p.SecurityLow, "0.#") + ", at 100 it adds " + Gov.Number(p.SecurityHigh, "0.#") + ".",
                SectionText.SignTone(b.Security));

            content.Line("Taxes", Gov.Signed(b.Taxes) + " (rate " + Gov.Percent(report.Inputs.TaxRatePercent) + ")",
                "Taxes at 100% or below never cost approval; below 100% they help a little. Above 100% they cost approval in proportion to hardship, " +
                SectionText.Share(b.Hardship) + " here (food and poverty: the harder it is to afford necessities, the more taxes hurt).",
                SectionText.SignTone(b.Taxes));

            content.Line("Realm policies", Gov.Signed(b.Policies),
                PartsTooltip("The realm's policies (the game's daily effects, here at " + SectionText.Share(p.PolicyStrength) + " strength):",
                    report.PolicyLines, p.PolicyStrength), SectionText.SignTone(b.Policies));

            content.Line("Buildings, notables, issues", Gov.Signed(b.Others),
                PartsTooltip("Buildings and projects, notables' support, issues and the governor's perks (the game's daily effects, here at " +
                             SectionText.Share(p.OtherStrength) + " strength):", report.OtherLines, p.OtherStrength), SectionText.SignTone(b.Others));

            content.Line("Foreign rule", Gov.Signed(b.ForeignRule), ForeignTooltip(town, report, p), SectionText.SignTone(b.ForeignRule));
        }

        private static string FoodValue(ApprovalBreakdown b)
        {
            switch (b.FoodState)
            {
                case FoodState.Starving: return Gov.Signed(b.Food) + " (starving)";
                case FoodState.Low: return Gov.Signed(b.Food) + " (food for " + Gov.Number(Math.Max(0, b.DaysOfFood), "0.#") + " days)";
                default: return "fed";
            }
        }

        private static string FoodTooltip(Town town, ApprovalBreakdown b, ApprovalParams p)
        {
            var text = "Food stocks " + Gov.Number(town.FoodStocks) + ", " + Gov.Signed(town.FoodChange, "0.#") + " a day. ";
            switch (b.FoodState)
            {
                case FoodState.Starving:
                    return text + "The stores are empty: the people lose " + SectionText.Share(b.FoodShare) + " of their living conditions.";
                case FoodState.Low:
                    return text + "The stores run out within " + Gov.Number(p.LowFoodDays) + " days: the people lose " + SectionText.Share(b.FoodShare) +
                           " of their living conditions, more as the day comes closer.";
                default:
                    return text + "Basic needs are met: no loss.";
            }
        }

        private static string PartsTooltip(string header, List<KeyValuePair<string, float>> lines, double strength)
        {
            if (lines == null || lines.Count == 0) return header + "\nNone.";
            var sb = new StringBuilder(header);
            foreach (var line in lines)
            {
                sb.Append('\n').Append(line.Key).Append(": ").Append(Gov.Signed(line.Value, "0.##")).Append(" a day = ")
                  .Append(Gov.Signed(line.Value * ApprovalParams.DailyToPoints * strength, "0.#")).Append(" approval");
            }

            return sb.ToString();
        }

        private static string ForeignTooltip(Town town, ApprovalReport report, ApprovalParams p)
        {
            var realm = town.Settlement.MapFaction;
            var culture = realm?.Culture?.Name?.ToString() ?? "?";
            if (report.RealmCultureShare.HasValue)
                return SectionText.Share(report.RealmCultureShare.Value) + " of the people share the realm's culture (" + culture +
                       "). Fully foreign rule costs " + Gov.Number(p.ForeignRule) + " approval; it fades as the realm's culture spreads.";
            var owner = town.Settlement.OwnerClan;
            return report.Breakdown.ForeignRule < 0
                ? "The owner clan's culture (" + (owner?.Culture?.Name?.ToString() ?? "?") + ") is not the people's (" +
                  (town.Settlement.Culture?.Name?.ToString() ?? "?") + "): " + Gov.Number(p.ForeignRule) + " approval."
                : "The people share the culture of their rulers.";
        }

        private static void Consequences(Town town, float loyalty, int rebellionLine, int unrestLine, PanelContent content)
        {
            var model = Campaign.Current?.Models?.SettlementLoyaltyModel;
            if (model != null)
            {
                var collected = TaxCollected(town, model, out var tone);
                content.Line("Tax collected", collected,
                    "The game's rule: from " + model.ThresholdForTaxBoost + " approval up to a fifth more tax; at or below " + model.ThresholdForTaxCorruption +
                    " up to half of it is lost, and below " + model.ThresholdForHigherTaxCorruption + " none is collected.", tone);
            }

            if (town.IsCastle)
            {
                content.Text("Castles never rebel; low approval costs their tax.");
                return;
            }

            if (town.InRebelliousState)
                content.Text("Unrest (at or below " + unrestLine + "): no new volunteers here or in its villages, the militia grows faster, and no tournament is held.",
                    PanelTone.Warning);

            if (!Settings.On(K.GovRebellion)) return;
            var days = GovernanceBehavior.DaysAtOrBelow(town.Settlement);
            var need = Settings.Int(K.GovRebellionDays);
            if (loyalty > rebellionLine && days <= 0) return;
            content.Line("Days at or below " + rebellionLine, days + " of " + need,
                "A rebellion becomes possible after " + need + " days in a row at or below " + rebellionLine + ". Then the game decides each day, by chance: " +
                "the militia rise when they are at least 1.4 times as strong as the garrison and the realm's lords in the town." +
                (NetworkRole.IsCoopClient ? " Counted by the host; refreshed when this window opens." : ""),
                RebellionClock.Allows(days, need) ? PanelTone.Bad : PanelTone.Warning);
        }

        private static string TaxCollected(Town town, SettlementLoyaltyModel model, out PanelTone tone)
        {
            var loyalty = town.Loyalty;
            if (loyalty >= model.ThresholdForTaxBoost)
            {
                var gain = new ExplainedNumber(1f);
                model.CalculateGoldGainDueToHighLoyalty(town, ref gain);
                tone = PanelTone.Good;
                return Gov.Signed((gain.ResultNumber - 1f) * 100f, "0") + "%";
            }

            if (loyalty >= model.ThresholdForHigherTaxCorruption && loyalty <= model.ThresholdForTaxCorruption)
            {
                var cut = new ExplainedNumber(1f);
                model.CalculateGoldCutDueToLowLoyalty(town, ref cut);
                tone = PanelTone.Warning;
                return Gov.Signed((cut.ResultNumber - 1f) * 100f, "0") + "%";
            }

            if (loyalty < model.ThresholdForHigherTaxCorruption)
            {
                tone = PanelTone.Bad;
                return "none";
            }

            tone = PanelTone.Neutral;
            return "in full";
        }
    }

    /// <summary>
    /// "Taxes" (Order 10): the fief's tax rate slider (its owner clan's leader only; sent to the authority as
    /// "gov.tax"), what it brings in today and what it does to approval or, for a village, to hearth growth.
    /// </summary>
    internal sealed class TaxesSection : GovernanceSection
    {
        public override string Id => "taxes";
        public override string Title => "Taxes";
        public override int Order => 10;

        public override bool AppliesTo(Settlement settlement) => Gov.IsFief(settlement);

        public override void OnOpen(Settlement settlement) => SectionText.QuerySettlement(settlement);

        public override void Build(Settlement settlement, PanelContent content)
        {
            if (!Settings.On(K.GovTax))
            {
                content.Text("Fief tax rates are switched off in the settings (Government and approval): every fief pays the game's normal tax.");
                return;
            }

            var rate = Gov.TaxRate(settlement);
            var lord = Gov.FiefLord(settlement);
            var mine = lord != null && NetworkRole.HasLocalPlayer && lord == Hero.MainHero;
            string disabled = null;
            if (!mine)
                disabled = lord == null
                    ? "Nobody holds " + Gov.Name(settlement) + "."
                    : "Only " + lord.Name + ", the leader of the clan that holds " + Gov.Name(settlement) + ", sets its taxes.";
            else if (!SnsNet.Available)
                disabled = "Scarcity & Steel can't reach the host's game right now (Coop's chat isn't ready).";

            var target = settlement;
            content.Slider("rate", "Tax rate", 0, Gov.MaxRate(), Gov.RateStep(), rate, Format,
                disabled == null ? v => GovernanceBehavior.RequestTaxRate(target, (int)Math.Round(v)) : (Action<float>)null,
                disabled == null,
                "100% is the game's normal tax. " + (settlement.IsVillage
                    ? "A village's rate scales the tax its owner takes from its villagers' sales; above 100% its hearths grow a little slower, below a little faster."
                    : "Above 100% approval suffers in proportion to hardship (a fed, prosperous town hardly minds); below 100% approval rises a little."),
                disabled);

            if (settlement.Town != null) TownLines(settlement.Town, rate, content);
            else if (settlement.Village != null) VillageLines(settlement.Village, rate, content);

            if (lord != null && !GovPlayers.IsHumanPlayer(lord))
            {
                content.Text(Settings.On(K.GovTaxAi)
                    ? lord.Name + " adjusts this rate: lower when approval falls below " + Settings.Int(K.GovTaxAiLowApproval) +
                      " or food runs short, higher when approval is above " + Settings.Int(K.GovTaxAiHighApproval) + " and the people are fed (one step a day)."
                    : lord.Name + " leaves this rate as it is.");
            }
        }

        private static string Format(float value) => Gov.Percent((int)Math.Round(value)) + " of normal";

        private static void TownLines(Town town, int rate, PanelContent content)
        {
            var models = Campaign.Current?.Models;
            if (models?.SettlementTaxModel != null)
            {
                var tax = models.SettlementTaxModel.CalculateTownTax(town, true);
                var lines = SectionText.Lines(tax);
                content.Line("Tax today", SectionText.Gold(tax.ResultNumber) + " denars",
                    "The " + (town.IsCastle ? "castle's" : "town's") + " daily tax, before the realm's and the owner's shares" +
                    (lines.Length > 0 ? ":\n" + lines : "."));
            }

            if (!Settings.On(K.GovApproval) || !ApprovalCalc.Applies(town)) return;
            var report = ApprovalCalc.Compute(town, false);
            content.Line("Effect on approval", Gov.Signed(report.Breakdown.Taxes),
                "Hardship here: " + SectionText.Share(report.Breakdown.Hardship) + ". At " + Gov.Percent(rate) +
                " the taxes move the approval target by " + Gov.Signed(report.Breakdown.Taxes) + ".",
                SectionText.SignTone(report.Breakdown.Taxes));
        }

        private static void VillageLines(Village village, int rate, PanelContent content)
        {
            var models = Campaign.Current?.Models;
            if (models?.SettlementTaxModel != null)
            {
                var ratio = models.SettlementTaxModel.GetVillageTaxRatio(village);
                var normal = rate > 0 ? ratio / (float)TaxRates.Multiplier(rate) : float.NaN;
                content.Line("Share taxed", (ratio * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%",
                    "The share of the villagers' sales and income its owner takes" +
                    (float.IsNaN(normal) ? "." : " (normally " + (normal * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%)."));
            }

            if (models?.SettlementProsperityModel != null)
            {
                var hearth = models.SettlementProsperityModel.CalculateHearthChange(village, true);
                var lines = SectionText.Lines(hearth);
                content.Line("Hearths", Gov.Signed(hearth.ResultNumber, "0.##") + " a day",
                    "Hearths " + Gov.Number(village.Hearth) + (lines.Length > 0 ? ". Today's change:\n" + lines : "."),
                    SectionText.SignTone(hearth.ResultNumber, 0.005));
            }

            var bound = village.Bound;
            if (bound != null)
                content.Text("A village's tax rate doesn't change approval: its people share " + Gov.Name(bound) + "'s.");
        }
    }

    /// <summary>
    /// Realm page, "Noble tax" (Order 10): the realm's rate (its ruler's slider, sent as "gov.noble_tax"), what each
    /// vassal clan pays today and what reaches the ruling clan (estimates on today's incomes).
    /// </summary>
    internal sealed class NobleTaxSection : GovernanceSection
    {
        public override string Id => "noble_tax";
        public override string Title => "Noble tax";
        public override int Order => 10;
        public override PanelScope Scope => PanelScope.Realm;

        public override void OnOpen(Kingdom kingdom)
        {
            if (kingdom == null || !NetworkRole.IsCoopClient || !SnsNet.Available) return;
            SnsNet.Query(Gov.StateTopic, GovStateText.KingdomKey(kingdom.StringId));
        }

        public override void Build(Kingdom kingdom, PanelContent content)
        {
            if (!Settings.On(K.GovNobleTax))
            {
                content.Text("The noble tax is switched off in the settings (Government and approval).");
                return;
            }

            var ruler = kingdom.RulingClan?.Leader;
            var rate = Gov.NobleRate(kingdom);
            var mine = ruler != null && NetworkRole.HasLocalPlayer && ruler == Hero.MainHero;
            string disabled = null;
            if (!mine) disabled = "Only the ruler" + (ruler != null ? ", " + ruler.Name + "," : "") + " sets the noble tax.";
            else if (!SnsNet.Available) disabled = "Scarcity & Steel can't reach the host's game right now (Coop's chat isn't ready).";

            var target = kingdom;
            content.Slider("rate", "Noble tax", 0, Gov.MaxNobleRate(), 1, rate, v => Gov.Percent((int)Math.Round(v)) + " of their income",
                disabled == null ? v => GovernanceBehavior.RequestNobleRate(target, (int)Math.Round(v)) : (Action<float>)null,
                disabled == null,
                "Each vassal clan pays the ruling clan this share of its daily income, on days it has one. Mercenaries and the ruling clan pay nothing. " +
                "Rulers who aren't players keep " + Gov.Percent(Gov.DefaultNobleRate()) + ".",
                disabled);

            var model = SnsNobleTaxFinanceModel.Current;
            if (model == null) return;
            var payers = new List<KeyValuePair<Clan, int>>();
            var mercenaries = 0;
            foreach (var clan in kingdom.Clans)
            {
                if (clan == null || clan.IsEliminated || clan == kingdom.RulingClan) continue;
                if (clan.IsUnderMercenaryService)
                {
                    mercenaries++;
                    continue;
                }

                if (Gov.IsTaxedVassal(clan)) payers.Add(new KeyValuePair<Clan, int>(clan, model.EstimateForVassal(clan)));
            }

            var total = payers.Sum(pair => (long)pair.Value);
            content.Line("To the ruling clan today", "+" + SectionText.Gold(total) + " denars",
                "The sum of the vassals' payments on today's incomes (an estimate: they pay during the day's clan updates).",
                total > 0 ? PanelTone.Good : PanelTone.Neutral);

            foreach (var pair in payers.OrderByDescending(pair => pair.Value).ThenBy(pair => Gov.Name(pair.Key), StringComparer.Ordinal))
            {
                var income = model.IncomeBeforeTax(pair.Key);
                content.Line(Gov.Name(pair.Key), pair.Value > 0 ? SectionText.Gold(pair.Value) + " a day" : "nothing today",
                    "Daily income before the tax: " + Gov.Signed(Math.Round(income), "0") + " denars" +
                    (pair.Value > 0 ? "." : ": only income above zero is taxed."));
            }

            if (payers.Count == 0) content.Text("The realm has no vassal clans that pay.");
            if (mercenaries > 0) content.Text(mercenaries + " mercenary clan" + (mercenaries == 1 ? "" : "s") + " serve the realm and pay nothing.");
        }
    }

    /// <summary>Realm page, "Approval" (Order 0): the approval of each of the realm's towns and castles, lowest first.</summary>
    internal sealed class RealmApprovalSection : GovernanceSection
    {
        private const int MaxRows = 40;

        public override string Id => "realm_approval";
        public override string Title => "Approval of the realm's fiefs";
        public override int Order => 0;
        public override PanelScope Scope => PanelScope.Realm;

        public override void Build(Kingdom kingdom, PanelContent content)
        {
            var fiefs = kingdom.Fiefs.Where(town => town?.Settlement != null).OrderBy(town => town.Loyalty)
                .ThenBy(town => Gov.Name(town.Settlement), StringComparer.Ordinal).ToList();
            if (fiefs.Count == 0)
            {
                content.Text("The realm holds no towns or castles.");
                return;
            }

            var approvalOn = Settings.On(K.GovApproval);
            var unrest = fiefs.Count(town => town.IsTown && town.InRebelliousState);
            content.Text(fiefs.Count + " towns and castles" + (unrest > 0 ? ", " + unrest + " town" + (unrest == 1 ? "" : "s") + " in unrest." : ", no town in unrest."),
                unrest > 0 ? PanelTone.Warning : PanelTone.Neutral);

            foreach (var town in fiefs.Take(MaxRows))
            {
                var zone = Gov.Zone(town.Loyalty);
                var tooltip = (town.IsCastle ? "Castle" : "Town") + " of the " + Gov.Name(town.Settlement.OwnerClan) + " clan.";
                if (approvalOn && ApprovalCalc.Applies(town))
                {
                    var b = ApprovalCalc.Compute(town, false).Breakdown;
                    tooltip += " Heading toward " + Gov.Number(b.Target) + " (" + ApprovalCalc.MainReason(b) + ").";
                }

                content.Line(Gov.Name(town.Settlement), Gov.Number(town.Loyalty) + " " + Gov.ZoneName(zone, town.IsCastle), tooltip, Gov.ZoneTone(zone));
            }

            if (fiefs.Count > MaxRows) content.Text((fiefs.Count - MaxRows) + " more, all with higher approval.");
        }
    }
}
