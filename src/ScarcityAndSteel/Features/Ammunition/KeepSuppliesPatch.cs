using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Ammunition
{
    /// <summary>
    /// Vanilla AI lords sell every non-food item in their inventory as loot whenever they enter a town
    /// (PartiesSellLootCampaignBehavior), which would include the ammunition supplies they just bought. This Prefix
    /// skips exactly that sale: seller = an AI lord party, buyer = a settlement, item = Ammunition Supplies. It
    /// returns false on purpose (the sale must not happen at all); no roster or gold changes, so Coop has nothing to
    /// replicate. Runs only where the campaign AI runs (the authority).
    /// Patched on the private ApplyInternal: the public Apply is a 12-byte forwarder the JIT may inline into callers.
    /// </summary>
    [HarmonyPatch(typeof(SellItemsAction), "ApplyInternal")]
    internal static class KeepSuppliesPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(PartyBase sellerParty, PartyBase buyerParty, ItemRosterElement itemRosterElement)
        {
            try
            {
                if (!Settings.On(K.Ammo)) return true;
                var item = SupplyItem.Item;
                if (item == null || itemRosterElement.EquipmentElement.Item != item) return true;
                var seller = sellerParty?.MobileParty;
                if (seller == null || !seller.IsLordParty || seller.IsMainParty) return true;
                // On a Coop server the other players' parties are ordinary lord parties (not the main party): use the
                // Coop-aware check so their own sales of supplies still go through.
                if (seller.LeaderHero != null && Recruitment.PlayerHeroes.IsHumanPlayer(seller.LeaderHero)) return true;
                if (buyerParty == null || !buyerParty.IsSettlement) return true;
                return false;
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "keep supplies prefix");
                return true;
            }
        }
    }
}
