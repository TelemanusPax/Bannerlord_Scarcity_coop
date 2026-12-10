using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;

namespace ScarcityAndSteel.Features.Ammunition
{
    /// <summary>
    /// Spent ammunition is deducted when a battle ends, for the parties still on its sides. A party that leaves a
    /// battle which goes on without it would never be charged: the player joining someone else's battle, retreating
    /// and choosing Leave (PlayerEncounter.LeaveBattle takes him off his side and the battle continues), or fleeing
    /// with "Try to get away" from such a battle; a co-op player's party leaving through Coop's leave request (the
    /// server sets the party's side to null); peace made mid-battle; a party leaving its army. Every such exit runs
    /// through this setter with null, so this void Prefix (it never skips the original, and with it Coop's own
    /// prefix and finalizer on this setter) charges the party just before it leaves, with nothing recovered
    /// (<see cref="AmmunitionCampaignBehavior.OnPartyLeavingBattle"/>; authority only). A battle that has ended
    /// (finalized) is skipped: its parties are charged in MapEventEnded.
    /// </summary>
    [HarmonyPatch(typeof(PartyBase), nameof(PartyBase.MapEventSide), MethodType.Setter)]
    internal static class LeaveBattlePatch
    {
        [HarmonyPrefix]
        private static void Prefix(PartyBase __instance, MapEventSide value)
        {
            try
            {
                if (!Settings.On(K.Ammo) || value != null) return; // joining or switching sides costs nothing
                var side = __instance?.MapEventSide;
                if (side == null) return;
                AmmunitionCampaignBehavior.OnPartyLeavingBattle(__instance, side);
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "party leaving a battle");
            }
        }
    }
}
