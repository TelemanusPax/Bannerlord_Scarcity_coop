using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Economy;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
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
    /// Scales the vanilla "troops to take from my garrison" by need(vanilla limit) / need(real limit), so a lord with a
    /// normal-sized party does not strip a garrison just because its limit is huge. Authority only in practice (the
    /// game calls it when an AI lord enters its own fief); uses the game's own random rounding like vanilla.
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
