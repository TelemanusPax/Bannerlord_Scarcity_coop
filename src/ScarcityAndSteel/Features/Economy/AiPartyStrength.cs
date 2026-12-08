using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Economy;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Economy
{
    /// <summary>
    /// AI lords judge their strength against the vanilla party limit, not the mod's much larger one
    /// (see <see cref="AiStrengthMath"/>). Applies to AI lord parties only: never the local main party and never a
    /// co-op player's party, so players still see and use their real ratio. Runs on every machine; it only changes
    /// what the AI reads, and the AI runs on the authority (Coop's own army patches read the same getter).
    /// </summary>
    internal static class AiPartyStrength
    {
        /// <summary>
        /// The party's real limit and the limit vanilla would have given it. False when the party is not an AI lord
        /// party, the feature is off, or the mod adds nothing to this party's limit.
        /// </summary>
        public static bool TryGetLimits(MobileParty party, out int limit, out int vanillaLimit)
        {
            limit = vanillaLimit = 0;
            if (party == null || !party.IsLordParty || party == MobileParty.MainParty) return false;
            if (!Settings.On(K.PartySizeAiVanillaJudgement)) return false;
            var leader = party.LeaderHero;
            if (leader == null) return false;
            var extra = SnsPartySizeModel.ExtraOverVanilla(leader);
            if (extra <= 0 || PlayerHeroes.IsHumanPlayer(leader)) return false;
            limit = party.Party.PartySizeLimit;
            return AiStrengthMath.TryVanillaLimit(limit, extra, out vanillaLimit);
        }
    }

    /// <summary>
    /// MobileParty.PartySizeRatio is read by army creation and calls (vanilla and Coop's replacement), army cohesion,
    /// engage, patrol, army-member and visit-settlement AI. Postfix: for AI lord parties report members / vanilla limit.
    /// The getter is ~90 bytes of IL with a field cache, so it is not inlined.
    /// </summary>
    [HarmonyPatch(typeof(MobileParty), nameof(MobileParty.PartySizeRatio), MethodType.Getter)]
    internal static class AiPartySizeRatioPatch
    {
        private static bool _errorLogged;

        private static void Postfix(MobileParty __instance, ref float __result)
        {
            try
            {
                if (!AiPartyStrength.TryGetLimits(__instance, out _, out var vanillaLimit)) return;
                var judged = AiStrengthMath.JudgedRatio(__instance.Party.NumberOfAllMembers, vanillaLimit);
                if (judged > __result) __result = judged;
            }
            catch (Exception ex)
            {
                if (_errorLogged) return;
                _errorLogged = true;
                Log.Error(PartySizeFeature.FeatureId, ex, "PartySizeRatio (further errors suppressed)");
            }
        }
    }

    /// <summary>
    /// The troops an AI lord shares with its own garrison. In v1.5.7, when a lord party (or an army) enters its own fief,
    /// GarrisonTroopsCampaignBehavior.CollectPartyGarrisonTransferData splits the lord's and the garrison's regulars in
    /// proportion to their "ideal sizes" (garrison floor 125 in a town, 75 in a castle). The lord's ideal size is this
    /// method: min(party limit, payment limit / average wage, food). With the mod's large limits the wage or food cap
    /// decides instead, so a first visit strips the garrison to its floor (seen in the first 30-day soak: garrisons
    /// −23% on day 1). Postfix: for AI lord parties also cap it at the vanilla limit, which restores the vanilla split:
    /// a normal-sized lord takes only a garrison's surplus and a lord above vanilla size leaves its surplus behind.
    /// Authority only (Coop removes this behaviour on clients).
    /// </summary>
    [HarmonyPatch(typeof(GarrisonTroopsCampaignBehavior), "CalculateMobilePartySizeLimitWithFoodAndWage")]
    internal static class AiGarrisonIdealSizePatch
    {
        private static bool _errorLogged;

        private static void Postfix(MobileParty mobileParty, ref int __result)
        {
            try
            {
                if (!AiPartyStrength.TryGetLimits(mobileParty, out _, out var vanillaLimit)) return;
                if (vanillaLimit < __result) __result = vanillaLimit;
            }
            catch (Exception ex)
            {
                if (_errorLogged) return;
                _errorLogged = true;
                Log.Error(PartySizeFeature.FeatureId, ex, "CalculateMobilePartySizeLimitWithFoodAndWage (further errors suppressed)");
            }
        }
    }

    /// <summary>
    /// Scales the vanilla "troops to take from my garrison" by need(vanilla limit) / need(real limit). In v1.5.7 the
    /// game reads this only in AiVisitSettlementBehavior.CalculateBeingSettlementOwnerScores (how much an AI lord wants
    /// to visit its own fief); the transfer itself is <see cref="AiGarrisonIdealSizePatch"/>. Without the scaling a
    /// normal-sized lord would keep rating its fiefs as worth visiting for troops. Uses the game's random rounding.
    /// </summary>
    public sealed class SnsAiGarrisonTakeModel : SettlementGarrisonModel
    {
        public override ExplainedNumber GetMaximumDailyAutoRecruitmentCount(Town town, bool includeDescriptions = false)
            => BaseModel.GetMaximumDailyAutoRecruitmentCount(town, includeDescriptions);

        public override float GetMaximumDailyRepairAmount(Settlement settlement) => BaseModel.GetMaximumDailyRepairAmount(settlement);

        public override ExplainedNumber CalculateBaseGarrisonChange(Settlement settlement, bool includeDescriptions = false)
            => BaseModel.CalculateBaseGarrisonChange(settlement, includeDescriptions);

        public override int FindNumberOfTroopsToTakeFromGarrison(MobileParty mobileParty, Settlement settlement,
            float idealGarrisonStrengthPerWalledCenter = 0f)
        {
            var take = BaseModel.FindNumberOfTroopsToTakeFromGarrison(mobileParty, settlement, idealGarrisonStrengthPerWalledCenter);
            if (take <= 0) return take;
            try
            {
                if (!AiPartyStrength.TryGetLimits(mobileParty, out var limit, out var vanillaLimit)) return take;
                var scale = AiStrengthMath.GarrisonTakeScale(limit, vanillaLimit, mobileParty.Party.NumberOfAllMembers);
                if (scale >= 1.0) return take;
                return Math.Min(take, Math.Max(0, MBRandom.RoundRandomized((float)(take * scale))));
            }
            catch (Exception ex)
            {
                Log.Error(PartySizeFeature.FeatureId, ex, "FindNumberOfTroopsToTakeFromGarrison");
                return take;
            }
        }
    }
}
