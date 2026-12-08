using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.CultureArmies;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Culture
{
    /// <summary>
    /// "Their recruits change with them": after the game's daily volunteer update of a settlement, the recruits a
    /// notable offers that belong to another culture's basic or noble line become the matching troops of the notable's
    /// current culture (same line, same tier, closest role). New recruits already follow the notable's culture.
    ///
    /// Authority only (the method itself only runs there in co-op). High priority so it runs before Coop's postfix on
    /// the same method, whose volunteer snapshot then carries the converted recruits to the clients.
    /// </summary>
    [HarmonyPatch(typeof(RecruitmentCampaignBehavior), "UpdateVolunteersOfNotablesInSettlement")]
    internal static class VolunteerConversionPatch
    {
        [HarmonyPriority(Priority.High)]
        private static void Postfix(Settlement settlement)
        {
            if (!NetworkRole.IsAuthority || !Settings.On(K.CultureMixture) || !Settings.On(K.CultureNotablesRecruits)) return;
            try
            {
                Convert(settlement);
            }
            catch (Exception ex)
            {
                Log.Error("culture.notables", ex, "volunteer conversion");
            }
        }

        private static void Convert(Settlement settlement)
        {
            if (settlement == null) return;

            // The game skips rebellious towns and their villages (and so does Coop's snapshot); so do we.
            if (settlement.IsTown && settlement.Town != null && settlement.Town.InRebelliousState) return;
            if (settlement.IsVillage && settlement.Village?.Bound?.Town != null && settlement.Village.Bound.Town.InRebelliousState) return;
            if (!settlement.IsTown && !settlement.IsVillage) return;

            foreach (var hero in CultureCommon.LivingNotables(settlement))
            {
                var slots = hero.VolunteerTypes;
                var culture = hero.Culture;
                if (slots == null || culture == null || !culture.IsMainCulture) continue;
                for (var i = 0; i < slots.Length; i++)
                {
                    var troop = slots[i];
                    if (troop == null) continue;
                    var replacement = TroopCatalog.ConvertToCulture(troop, culture);
                    if (replacement == null || replacement == troop) continue;
                    Log.Debug("[culture.notables] " + hero.Name + " of " + settlement.Name + ": recruit " + troop.StringId + " -> " + replacement.StringId);
                    slots[i] = replacement;
                }
            }
        }
    }
}
