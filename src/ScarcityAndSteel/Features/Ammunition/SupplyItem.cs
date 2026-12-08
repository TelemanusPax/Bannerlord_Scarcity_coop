using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Ammunition
{
    /// <summary>
    /// The "Ammunition Supplies" trade item (ModuleData/sns_items.xml, campaign game types only). Its value and
    /// weight come from the settings (ammo.crate_value, ammo.crate_weight) and are written on every machine when the
    /// game is ready and whenever the settings change.
    /// </summary>
    internal static class SupplyItem
    {
        public const string ItemId = "sns_ammunition_supplies";

        private static ItemObject _item;
        private static Game _game;
        private static bool _reflectionBroken;
        private static AccessTools.FieldRef<ItemObject, int> _value;
        private static AccessTools.FieldRef<ItemObject, float> _weight;

        /// <summary>The supplies item of the running game, or null (custom battle, item missing).</summary>
        public static ItemObject Item => _game != null && _game == Game.Current ? _item : null;

        public static void Attach(Game game)
        {
            _game = game;
            _item = null;
            try
            {
                _item = game?.ObjectManager?.GetObject<ItemObject>(ItemId);
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "finding " + ItemId);
            }

            if (_item == null)
            {
                if (TaleWorlds.CampaignSystem.Campaign.Current != null)
                    Log.Warn("Ammunition: item " + ItemId + " not found; arrow logistics treats every party as unsupplied.");
                return;
            }

            ApplyStats();
        }

        public static void Detach()
        {
            _item = null;
            _game = null;
        }

        public static void ApplyStats()
        {
            var item = Item;
            if (item == null || _reflectionBroken) return;
            try
            {
                if (_value == null)
                {
                    _value = AccessTools.FieldRefAccess<ItemObject, int>("<Value>k__BackingField");
                    _weight = AccessTools.FieldRefAccess<ItemObject, float>("<Weight>k__BackingField");
                }

                _value(item) = Math.Max(1, Settings.Int(K.AmmoCrateValue));
                _weight(item) = Math.Max(0f, Settings.Float(K.AmmoCrateWeight));
            }
            catch (Exception ex)
            {
                _reflectionBroken = true;
                Log.Error(AmmunitionFeature.FeatureId, ex, "crate value/weight");
            }
        }
    }
}
