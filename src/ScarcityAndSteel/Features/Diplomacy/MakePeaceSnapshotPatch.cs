using System;
using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace ScarcityAndSteel.Features.Diplomacy
{
    /// <summary>
    /// Making peace resets the war's statistics (StanceLink.ResetStats) before the MakePeace event fires, so the
    /// ledger keeps both sides' final exhaustion here, just before. Reads only; never skips the game's code (or
    /// Coop's patch on the same method). Authority only: on a co-op player's game the call is Coop's replay.
    /// </summary>
    [HarmonyPatch(typeof(MakePeaceAction), "ApplyInternal")]
    internal static class MakePeaceSnapshotPatch
    {
        private static void Prefix(IFaction faction1, IFaction faction2)
        {
            if (!NetworkRole.IsAuthority) return;
            try
            {
                WarBehavior.Instance?.BeforePeace(faction1, faction2);
            }
            catch (Exception ex)
            {
                Log.Error(WarState.FeatureId, ex, "peace snapshot");
            }
        }
    }
}
