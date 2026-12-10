using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Ammunition;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem.ViewModelCollection.Inventory;
using TaleWorlds.Core.ViewModelCollection;

namespace ScarcityAndSteel.Features.Ammunition
{
    /// <summary>
    /// Items have no description in v1.5.7, so the inventory and trade tooltip of Ammunition Supplies gets one line of
    /// its own: "One supply fills one soldier's quivers." (or N soldiers', ammo.soldiers_per_supply). Postfix on the
    /// private ItemMenuVM.RefreshItemTooltips, which clears and rebuilds the tooltip each time an item is shown; the line
    /// is added the way the game adds its "Food" line (no label). UI only: it runs on the machine that shows the
    /// tooltip and changes no campaign state, so there is nothing for Coop to replicate.
    /// </summary>
    [HarmonyPatch(typeof(ItemMenuVM), "RefreshItemTooltips")]
    internal static class SupplyTooltipPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ItemMenuVM __instance, ItemVM item)
        {
            try
            {
                if (!Settings.On(K.Ammo)) return;
                var supplies = SupplyItem.Item;
                if (supplies == null || item == null || item.ItemRosterElement.EquipmentElement.Item != supplies) return;
                __instance.TargetItemProperties?.Add(new ItemMenuTooltipPropertyVM("",
                    AmmoText.Description(PartySupply.SoldiersPerSupply), 0));
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "supplies tooltip");
            }
        }
    }
}
