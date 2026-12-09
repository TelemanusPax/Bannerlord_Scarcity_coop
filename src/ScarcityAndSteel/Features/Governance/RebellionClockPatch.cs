using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Governance;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Governance
{
    /// <summary>
    /// Rebels rise only after a town's approval stayed at or below the rebellion line for the set number of days. The
    /// game's own daily check (RebellionsCampaignBehavior: a random chance, then CheckRebellionEvent = loyalty at or
    /// below RebellionStartLoyaltyThreshold and militia at least 1.4 times garrison and lords) still decides; this
    /// postfix only says "not yet" while the authority's day count is short. Garrison and militia hold rebels down as
    /// in the game. Coop runs the game's rebellion behaviour only on its server (the authority), where the count is
    /// kept. The rebellion itself is the game's, untouched here: the recruitment area's no-spawn rule (its postfix on
    /// ApplyRebellionConsequencesToSettlement) still removes the free troops the game gives a rebel garrison.
    /// </summary>
    [HarmonyPatch(typeof(RebellionsCampaignBehavior), "CheckRebellionEvent")]
    internal static class RebellionClockPatch
    {
        private static bool _errorLogged;

        private static void Postfix(Settlement settlement, ref bool __result)
        {
            if (!__result) return;
            try
            {
                if (!Settings.On(K.GovRebellion) || !NetworkRole.IsAuthority || settlement == null) return;
                var days = GovernanceBehavior.DaysAtOrBelow(settlement);
                var required = Settings.Int(K.GovRebellionDays);
                if (RebellionClock.Allows(days, required)) return;
                __result = false;
                Log.Debug("[" + RebellionFeature.FeatureId + "] " + Gov.Name(settlement) + " could rebel but has been at or below the line for " +
                          days + " of " + required + " days.");
            }
            catch (Exception ex)
            {
                if (_errorLogged) return;
                _errorLogged = true;
                Log.Error(RebellionFeature.FeatureId, ex, "rebellion check");
            }
        }
    }
}
