using System;
using System.Collections.Generic;
using HarmonyLib;
using Helpers;
using ScarcityAndSteel.Core.Governance;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Governance
{
    /// <summary>
    /// Population approval: replaces the daily loyalty change of towns and castles with a move toward an approval
    /// target (Core <see cref="Approval"/>); every lasting influence is a part of the target, including the culture
    /// of the rule ("Foreign rule", which replaces the game's daily owner-culture penalty and the culture area's
    /// fading version of it: that decorator skips its daily term while approval is on). The decorator order does not
    /// matter: this model does not call the inner models' CalculateLoyaltyChange while approval is on, and an outer
    /// culture decorator adds nothing then. Kept from the game: the governor's Honor bonus on rising loyalty. It also
    /// moves the game's unrest and rebellion lines (<see cref="RebelliousStateStartLoyaltyThreshold"/>,
    /// <see cref="RebellionStartLoyaltyThreshold"/>) to the area's settings so the game's state and the approval meter
    /// agree. Every other member is delegated. Runs on every machine: a deterministic function of synchronised state,
    /// settings, the replayed culture mixture and the saved tax rates.
    /// </summary>
    internal sealed class SnsApprovalLoyaltyModel : SettlementLoyaltyModel
    {
        private static bool _errorLogged;
        private static SnsApprovalLoyaltyModel _active;

        public SnsApprovalLoyaltyModel()
        {
            _active = this;
        }

        /// <summary>
        /// What the world's own mod adds to the game's daily loyalty (TAOM: one a day in Gondor, Arnor and the dwarves'
        /// halls, half a point more or less among other peoples; DECISIONS ME9), found as the difference between its model
        /// and the game's. 0 in the game's own world.
        /// </summary>
        internal static float WorldsOwn(Town town)
        {
            if (!GameWorld.MiddleEarth) return 0f;
            var world = _active?.BaseModel;
            if (world == null) return 0f;
            var own = world.CalculateLoyaltyChange(town).ResultNumber - new GamesRule(world).CalculateLoyaltyChange(town).ResultNumber;
            return float.IsNaN(own) || Math.Abs(own) < 0.001f ? 0f : own;
        }

        /// <summary>The game's rule with the world's number for a foreign owner, which approval's "Foreign rule" replaces.</summary>
        private sealed class GamesRule : DefaultSettlementLoyaltyModel
        {
            private readonly SettlementLoyaltyModel _world;

            internal GamesRule(SettlementLoyaltyModel world)
            {
                _world = world;
            }

            public override float SettlementOwnerDifferentCultureLoyaltyEffect => _world.SettlementOwnerDifferentCultureLoyaltyEffect;
        }

        public override int SettlementLoyaltyChangeDueToSecurityThreshold => BaseModel.SettlementLoyaltyChangeDueToSecurityThreshold;
        public override int MaximumLoyaltyInSettlement => BaseModel.MaximumLoyaltyInSettlement;
        public override int LoyaltyDriftMedium => BaseModel.LoyaltyDriftMedium;
        public override float HighLoyaltyProsperityEffect => BaseModel.HighLoyaltyProsperityEffect;
        public override int LowLoyaltyProsperityEffect => BaseModel.LowLoyaltyProsperityEffect;
        public override int MilitiaBoostPercentage => BaseModel.MilitiaBoostPercentage;
        public override float HighSecurityLoyaltyEffect => BaseModel.HighSecurityLoyaltyEffect;
        public override float LowSecurityLoyaltyEffect => BaseModel.LowSecurityLoyaltyEffect;
        public override float SettlementOwnerDifferentCultureLoyaltyEffect => BaseModel.SettlementOwnerDifferentCultureLoyaltyEffect;
        public override int ThresholdForTaxBoost => BaseModel.ThresholdForTaxBoost;
        public override int ThresholdForTaxCorruption => BaseModel.ThresholdForTaxCorruption;
        public override int ThresholdForHigherTaxCorruption => BaseModel.ThresholdForHigherTaxCorruption;
        public override int ThresholdForProsperityBoost => BaseModel.ThresholdForProsperityBoost;
        public override int ThresholdForProsperityPenalty => BaseModel.ThresholdForProsperityPenalty;
        public override int AdditionalStarvationPenaltyStartDay => BaseModel.AdditionalStarvationPenaltyStartDay;
        public override int AdditionalStarvationLoyaltyEffect => BaseModel.AdditionalStarvationLoyaltyEffect;
        public override int LoyaltyBoostAfterRebellionStartValue => BaseModel.LoyaltyBoostAfterRebellionStartValue;
        public override float ThresholdForNotableRelationBonus => BaseModel.ThresholdForNotableRelationBonus;
        public override int DailyNotableRelationBonus => BaseModel.DailyNotableRelationBonus;

        /// <summary>Unrest (Town.InRebelliousState = Loyalty &lt;= this) at the area's unrest line.</summary>
        public override int RebelliousStateStartLoyaltyThreshold
            => Settings.On(K.GovRebellion) ? Gov.UnrestLine() : BaseModel.RebelliousStateStartLoyaltyThreshold;

        /// <summary>A rebellion needs Loyalty &lt;= this (and, with this area, enough days there: RebellionClockPatch).</summary>
        public override int RebellionStartLoyaltyThreshold
            => Settings.On(K.GovRebellion) ? Gov.RebellionLine() : BaseModel.RebellionStartLoyaltyThreshold;

        public override ExplainedNumber CalculateLoyaltyChange(Town town, bool includeDescriptions = false)
        {
            if (!Settings.On(K.GovApproval) || !ApprovalCalc.Applies(town))
                return BaseModel.CalculateLoyaltyChange(town, includeDescriptions);
            try
            {
                return DailyChange(town, includeDescriptions);
            }
            catch (Exception ex)
            {
                if (!_errorLogged)
                {
                    _errorLogged = true;
                    Log.Error(ApprovalFeature.FeatureId, ex, "approval of " + Gov.Name(town?.Settlement));
                }

                return BaseModel.CalculateLoyaltyChange(town, includeDescriptions);
            }
        }

        public override void CalculateGoldGainDueToHighLoyalty(Town town, ref ExplainedNumber explainedNumber)
            => BaseModel.CalculateGoldGainDueToHighLoyalty(town, ref explainedNumber);

        public override void CalculateGoldCutDueToLowLoyalty(Town town, ref ExplainedNumber explainedNumber)
            => BaseModel.CalculateGoldCutDueToLowLoyalty(town, ref explainedNumber);

        private ExplainedNumber DailyChange(Town town, bool includeDescriptions)
        {
            var report = ApprovalCalc.Compute(town, false);
            var p = Gov.ApprovalParams();
            var step = (float)Approval.Step(town.Loyalty, report.Breakdown.Target, p);
            var result = new ExplainedNumber(0f, includeDescriptions);
            if (includeDescriptions)
            {
                var text = new TextObject("{=sns_gov_toward_target}Approval moving toward {TARGET} ({REASON})");
                text.SetTextVariable("TARGET", Gov.Number(report.Breakdown.Target));
                text.SetTextVariable("REASON", ApprovalCalc.MainReason(report.Breakdown));
                result.Add(step, text);
            }
            else
            {
                result.Add(step);
            }

            // The game's Honor bonus of a governor who is there, on a rising loyalty only.
            var governor = town.Governor;
            if (governor != null && result.ResultNumber > 0f && ApprovalCalc.GovernorPresent(governor, town))
                TraitEffectHelper.ApplyTraitEffect(governor, DefaultPersonalityTraitEffects.HonorLoyaltyGainEffect, ref result);
            return result;
        }
    }

    /// <summary>One settlement's approval target and the parts it came from.</summary>
    internal sealed class ApprovalReport
    {
        public Town Town;
        public ApprovalInputs Inputs;
        public ApprovalBreakdown Breakdown;

        /// <summary>The realm culture's share of the people (null without the culture mixture).</summary>
        public double? RealmCultureShare;

        /// <summary>The game's daily loyalty effects of the realm's policies (name, value), when asked for.</summary>
        public List<KeyValuePair<string, float>> PolicyLines = new List<KeyValuePair<string, float>>();

        /// <summary>The game's other daily loyalty effects (buildings, issues, notables, governor perks).</summary>
        public List<KeyValuePair<string, float>> OtherLines = new List<KeyValuePair<string, float>>();
    }

    /// <summary>Reads a town or castle into the Core approval model.</summary>
    internal static class ApprovalCalc
    {
        public static bool Applies(Town town) => town?.Settlement != null && (town.IsTown || town.IsCastle);

        public static ApprovalReport Compute(Town town, bool withLines)
        {
            var report = new ApprovalReport { Town = town };
            var policies = new ExplainedNumber(0f, withLines);
            var others = new ExplainedNumber(0f, withLines);
            VanillaLoyaltyParts.Policies(town, ref policies);
            VanillaLoyaltyParts.Others(town, ref others);
            var peoples = SnsApprovalLoyaltyModel.WorldsOwn(town);
            if (peoples != 0f) others.Add(peoples, withLines ? new TextObject("{=sns_gov_peoples_own}The realm's people (TAOM)") : null);
            if (withLines)
            {
                Collect(policies, report.PolicyLines);
                Collect(others, report.OtherLines);
            }

            report.Inputs = new ApprovalInputs
            {
                IsCastle = town.IsCastle,
                Prosperity = town.Prosperity,
                FoodStocks = town.FoodStocks,
                FoodChange = town.FoodChange,
                Security = town.Security,
                TaxRatePercent = Gov.TaxRate(town.Settlement),
                PolicyDaily = policies.ResultNumber,
                OtherDaily = others.ResultNumber,
                ForeignWeight = ForeignRule.Weight(town.Settlement, out var realmShare),
            };
            report.RealmCultureShare = realmShare;
            report.Breakdown = Approval.Target(report.Inputs, Gov.ApprovalParams());
            return report;
        }

        /// <summary>The part that pulls the target down the most, or up the most when nothing pulls down.</summary>
        public static string MainReason(ApprovalBreakdown b)
        {
            if (b.FoodState == FoodState.Starving) return "starving";
            if (b.FoodState == FoodState.Low) return "food running out";
            var worst = Math.Min(Math.Min(Math.Min(b.Security, b.Taxes), Math.Min(b.Policies, b.Others)), b.ForeignRule);
            if (worst <= -3)
            {
                if (worst == b.Taxes) return "high taxes";
                if (worst == b.ForeignRule) return "foreign rule";
                if (worst == b.Security) return "lawlessness";
                if (worst == b.Policies) return "realm policies";
                return "local troubles";
            }

            return b.ProsperityShare >= 0.67 ? "fed, prosperous" : b.ProsperityShare >= 0.33 ? "fed, modest living" : "fed, poor living";
        }

        /// <summary>
        /// The governor is in the settlement (the game's rule); a player governor counts as there, as Coop treats
        /// player governors as present in the town they govern.
        /// </summary>
        public static bool GovernorPresent(Hero governor, Town town)
        {
            if (governor == null || town == null) return false;
            if (governor.CurrentSettlement != null && governor.CurrentSettlement == town.Settlement) return true;
            return NetworkRole.CoopActive && governor.GovernorOf == town && GovPlayers.IsHumanPlayer(governor);
        }

        private static void Collect(ExplainedNumber number, List<KeyValuePair<string, float>> into)
        {
            try
            {
                foreach (var (name, value) in number.GetLines())
                {
                    if (Math.Abs(value) < 0.0001f || string.IsNullOrEmpty(name)) continue;
                    into.Add(new KeyValuePair<string, float>(name, value));
                }
            }
            catch (Exception ex)
            {
                Log.Debug("[" + ApprovalFeature.FeatureId + "] loyalty lines: " + ex.Message);
            }
        }
    }

    /// <summary>
    /// How foreign a settlement's rule is, for the approval target's "Foreign rule" part. With the culture area's
    /// mixture and fading conquest penalty on (the same switches its loyalty decorator checks): the share of the
    /// people not yet of the realm's culture, times that area's conquest penalty multiplier, read from its replayed
    /// mixture (read-only; the same on every machine). Otherwise the game's rule: all or nothing, by whether the
    /// owner clan's culture differs from the settlement's.
    /// </summary>
    internal static class ForeignRule
    {
        public static double Weight(Settlement settlement, out double? realmShare)
        {
            realmShare = null;
            var owner = settlement?.OwnerClan;
            if (owner == null) return 0;
            if (Settings.On(K.CultureLoyalty) && Settings.On(K.CultureMixture))
            {
                var entry = Culture.CultureMixtureBehavior.Instance?.EntryOf(settlement);
                var realm = Culture.CultureCommon.MainCultureId(settlement.MapFaction?.Culture);
                if (entry != null && realm != null)
                {
                    var share = entry.Share(realm);
                    if (double.IsNaN(share) || share < 0) share = 0;
                    if (share > 1) share = 1;
                    realmShare = share;
                    return (1 - share) * Math.Max(0, Settings.Double(K.CultureLoyaltyPenaltyMult));
                }
            }

            return owner.Culture != settlement.Culture ? 1 : 0;
        }
    }

    /// <summary>
    /// The game's own daily loyalty parts that approval keeps (at a share of their size): the realm's policies,
    /// buildings and projects, issues, notables' support and governor perks. Called on a private instance of the
    /// game's model through its private part methods (verified in v1.5.7); a part that can't be found is left out
    /// with one warning.
    /// </summary>
    internal static class VanillaLoyaltyParts
    {
        private delegate void Part(DefaultSettlementLoyaltyModel model, Town town, ref ExplainedNumber number);

        private static readonly object Gate = new object();
        private static DefaultSettlementLoyaltyModel _model;
        private static Part _policies;
        private static Part[] _others;
        private static bool _resolved;
        private static bool _errorLogged;

        public static void Policies(Town town, ref ExplainedNumber number)
        {
            Resolve();
            Run(_policies, town, ref number);
        }

        public static void Others(Town town, ref ExplainedNumber number)
        {
            Resolve();
            var parts = _others;
            if (parts == null) return;
            foreach (var part in parts) Run(part, town, ref number);
        }

        /// <summary>How many of the five parts were found (for the feature's description).</summary>
        public static int Found()
        {
            Resolve();
            return (_policies != null ? 1 : 0) + (_others?.Length ?? 0);
        }

        private static void Run(Part part, Town town, ref ExplainedNumber number)
        {
            if (part == null) return;
            try
            {
                part(_model, town, ref number);
            }
            catch (Exception ex)
            {
                if (_errorLogged) return;
                _errorLogged = true;
                Log.Error(ApprovalFeature.FeatureId, ex, "game loyalty part for " + Gov.Name(town?.Settlement));
            }
        }

        private static void Resolve()
        {
            if (_resolved) return;
            lock (Gate)
            {
                if (_resolved) return;
                try
                {
                    _model = new DefaultSettlementLoyaltyModel();
                    _policies = Bind("GetSettlementLoyaltyChangeDueToPolicies");
                    var others = new List<Part>();
                    foreach (var name in new[]
                             {
                                 "GetSettlementLoyaltyChangeDueToProjects", "GetSettlementLoyaltyChangeDueToIssues",
                                 "GetSettlementLoyaltyChangeDueToNotableRelations", "GetSettlementLoyaltyChangeDueToGovernorPerks",
                             })
                    {
                        var part = Bind(name);
                        if (part != null) others.Add(part);
                    }

                    _others = others.ToArray();
                }
                catch (Exception ex)
                {
                    Log.Error(ApprovalFeature.FeatureId, ex, "binding the game's loyalty parts");
                }

                _resolved = true;
            }
        }

        private static Part Bind(string name)
        {
            var method = AccessTools.Method(typeof(DefaultSettlementLoyaltyModel), name, new[] { typeof(Town), typeof(ExplainedNumber).MakeByRefType() });
            if (method == null || method.IsStatic || method.ReturnType != typeof(void))
            {
                Log.Warn("[" + ApprovalFeature.FeatureId + "] DefaultSettlementLoyaltyModel." + name +
                         " not found (game version?): its loyalty effect is left out of approval.");
                return null;
            }

            return AccessTools.MethodDelegate<Part>(method);
        }
    }
}
