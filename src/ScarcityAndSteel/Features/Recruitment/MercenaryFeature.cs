using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Spec 1, rare mercenaries (DECISIONS F3): a fresh tavern group appears only with probability
    /// <c>recruit.mercenaries.chance_mult</c> (0.25) and all group sizes and daily growth are multiplied by
    /// <c>recruit.mercenaries.count_mult</c> (0.5). See <see cref="MercenarySupply"/> for the vanilla mechanics.
    ///
    /// Runs on the authority only (RecruitmentCampaignBehavior runs only there). Coop compares each town's mercenary
    /// stock before and after DailyTickTown / CheckRecruiting on the server and sends changes to clients, and sends a
    /// full snapshot when a client joins, so the reduced stock reaches both players without extra work.
    /// </summary>
    public sealed class MercenaryFeature : Feature
    {
        internal const string FeatureId = "recruit.mercenaries";

        public override string Id => FeatureId;
        public override string ToggleKey => K.RecruitMercenaries;

        public override string Describe()
            => "fresh group chance x" + Settings.Double(K.RecruitMercenaryChanceMult).ToString("0.##")
               + ", size x" + Settings.Double(K.RecruitMercenaryCountMult).ToString("0.##");
    }

    [HarmonyPatch(typeof(RecruitmentCampaignBehavior), "FindNumberOfMercenariesWillBeAdded")]
    internal static class MercenaryCountPatch
    {
        private static void Postfix(bool dailyUpdate, ref int __result)
        {
            if (!Settings.On(K.RecruitMercenaries) || !NetworkRole.IsAuthority || __result <= 0) return;
            try
            {
                __result = MercenarySupply.AdjustCount(__result, dailyUpdate,
                    Settings.Double(K.RecruitMercenaryChanceMult), Settings.Double(K.RecruitMercenaryCountMult),
                    MBRandom.RandomFloat, MBRandom.RandomFloat);
            }
            catch (Exception ex)
            {
                Log.Error(MercenaryFeature.FeatureId, ex, "FindNumberOfMercenariesWillBeAdded");
            }
        }
    }
}
