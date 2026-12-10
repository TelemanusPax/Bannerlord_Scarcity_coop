using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Ammunition
{
    /// <summary>
    /// Ammunition Supplies cost exactly ammo.supply_price (1 denar) a supply in the trade screen too, buying or selling,
    /// as the town menu's restock charges: the document asks for exactly one denar per soldier, and the game's market
    /// factor would make an item worth 1 cost 1 or 2 (DECISIONS AT27). Every other item keeps the game's price.
    /// Decorates the TradeItemPriceFactorModel on every machine (deterministic: the same price on each side of a trade).
    /// </summary>
    public sealed class SnsSupplyPriceModel : TradeItemPriceFactorModel
    {
        public override float GetTradePenalty(ItemObject item, MobileParty clientParty, PartyBase merchant, bool isSelling,
            float inStore, float supply, float demand)
            => BaseModel.GetTradePenalty(item, clientParty, merchant, isSelling, inStore, supply, demand);

        public override float GetBasePriceFactor(ItemCategory itemCategory, float inStoreValue, float supply, float demand,
            bool isSelling, int transferValue)
            => BaseModel.GetBasePriceFactor(itemCategory, inStoreValue, supply, demand, isSelling, transferValue);

        public override int GetPrice(EquipmentElement itemRosterElement, MobileParty clientParty, PartyBase merchant,
            bool isSelling, float inStoreValue, float supply, float demand)
        {
            var price = BaseModel.GetPrice(itemRosterElement, clientParty, merchant, isSelling, inStoreValue, supply, demand);
            try
            {
                var item = itemRosterElement.Item;
                if (item != null && item == SupplyItem.Item && Settings.On(K.Ammo))
                    return Math.Max(1, Settings.Int(K.AmmoSupplyPrice));
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "supply price");
            }

            return price;
        }

        public override int GetTheoreticalMaxItemMarketValue(ItemObject item) => BaseModel.GetTheoreticalMaxItemMarketValue(item);
    }
}
