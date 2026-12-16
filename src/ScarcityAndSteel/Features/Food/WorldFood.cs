using System;
using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Food
{
    /// <summary>
    /// What a town's lands and villages grow by the world's own rules, before this mod shares it out anew
    /// (<see cref="Core.Food.FoodMath.Split"/>): the game's amounts, and in Middle-earth TAOM's (DECISIONS ME9), which are
    /// higher there and come on top of the game's as one line. Without knowing them this mod would share out only the
    /// game's part, and a town would live well on TAOM's with every one of its villages burnt.
    /// Read by name from TAOM's food model: its settings file and its switch in the Mod Options.
    /// </summary>
    internal static class WorldFood
    {
        private const double GamesPerHearthLevel = 6;

        /// <summary>TAOM's own line in the food tooltip.</summary>
        internal static readonly TextObject LineText = new TextObject("{=taom_settlement_food_adjustment}Settlement food (TAOM)");

        private static object _model;
        private static Numbers _numbers;

        private sealed class Numbers
        {
            public Func<bool> Enabled;
            public double Town;
            public double Castle;
            public double PerHearthLevel;
            public double Flat;
            public double PerProsperity;
        }

        /// <summary>The game's own part of a working village's food (v1.5.7).</summary>
        internal static double GamesVillage(Village village) => (village.GetHearthLevel() + 1) * GamesPerHearthLevel;

        /// <summary>The game's own "lands around settlement" food (v1.5.7).</summary>
        internal static double GamesLands(Town town) => town.IsTown ? 15 : 10;

        /// <summary>Food a bound village gives by the world's rules when it works (its hearth level as it is now).</summary>
        internal static double Village(Village village)
            => (village.GetHearthLevel() + 1) * (Current()?.PerHearthLevel ?? GamesPerHearthLevel);

        /// <summary>Food from the lands around by the world's rules, unless besieged.</summary>
        internal static double Lands(Town town)
        {
            var taom = Current();
            if (taom == null) return GamesLands(town);
            var prosperity = town.Prosperity;
            var hinterland = float.IsNaN(prosperity) || float.IsInfinity(prosperity) ? 0 : prosperity * taom.PerProsperity;
            return (town.IsTown ? taom.Town : taom.Castle) + taom.Flat + hinterland;
        }

        internal static void Forget()
        {
            _model = null;
            _numbers = null;
        }

        private static Numbers Current()
        {
            if (!GameWorld.MiddleEarth) return null;
            var model = SnsSettlementFoodModel.World;
            if (!ReferenceEquals(model, _model))
            {
                _model = model;
                _numbers = model == null ? null : Read(model);
            }

            return _numbers != null && _numbers.Enabled() ? _numbers : null;
        }

        private static Numbers Read(object model)
        {
            try
            {
                var type = model.GetType();
                var config = AccessTools.Field(type, "_config")?.GetValue(model);
                var enabled = AccessTools.PropertyGetter(type, "Enabled");
                if (config != null && enabled != null && enabled.ReturnType == typeof(bool))
                {
                    var numbers = new Numbers
                    {
                        Enabled = AccessTools.MethodDelegate<Func<bool>>(enabled, model),
                        Town = Number(config, "TownBaseFood"),
                        Castle = Number(config, "CastleBaseFood"),
                        PerHearthLevel = Number(config, "VillageFoodMultiplier"),
                        Flat = Number(config, "FlatFoodBonus"),
                        PerProsperity = Number(config, "HinterlandFoodPerProsperity"),
                    };
                    Log.Info("[" + FoodGame.FeatureId + "] TAOM's own food: lands " + numbers.Town + " (castles " + numbers.Castle + ") + " + numbers.Flat + " + " +
                             numbers.PerProsperity + " per prosperity, villages " + numbers.PerHearthLevel + " per hearth level.");
                    return numbers;
                }
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "reading TAOM's food numbers");
            }

            Log.Warn("[" + FoodGame.FeatureId + "] TAOM's food numbers were not found (another version?): its extra food stays outside the villages' share, so raids hurt towns less.");
            return null;
        }

        private static double Number(object config, string property)
            => Convert.ToDouble(AccessTools.PropertyGetter(config.GetType(), property).Invoke(config, null));
    }
}
