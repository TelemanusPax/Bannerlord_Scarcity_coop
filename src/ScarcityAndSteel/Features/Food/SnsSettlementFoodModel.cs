using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Food;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Food
{
    /// <summary>One bound village's part in its town's or castle's food.</summary>
    internal sealed class VillageTerm
    {
        public Village Village;
        public VillageFoodKind Kind;
        public HerdKind Herd;

        /// <summary>Not raided, looted or pressed: the game counts its food only then.</summary>
        public bool Working;

        /// <summary>The game's own food for it.</summary>
        public double Vanilla;

        /// <summary>Food at full production today (0 unless working; the game's amount when "villages" is off).</summary>
        public double Full;

        /// <summary>This mod's food for it when working (any state), for the villages' peacetime share.</summary>
        public double Potential;

        /// <summary>Raid recovery: share of <see cref="Full"/> it yields now (1 = recovered).</summary>
        public double Factor = 1;

        public double DaysSinceLoot = double.NaN;

        public double Today => Full * Factor;
    }

    /// <summary>
    /// This mod's terms of a town's or castle's daily food change, worked out from synchronised game state, the
    /// settings and the best food state this machine has (<see cref="FoodView"/>). Used by the food model (all
    /// machines) and the Governance window.
    /// </summary>
    internal sealed class FoodTerms
    {
        public readonly List<VillageTerm> Villages = new List<VillageTerm>();
        public bool Besieged;
        public double LandsVanilla;
        public double Lands;
        public double MarketVanilla;
        public double MarketFactor = 1;
        public double VillagePotential;
        public double HerdFill;
        public double RefugeeFood;
        public FoodView View;

        public double VillageFood
        {
            get
            {
                var sum = 0.0;
                foreach (var v in Villages) sum += v.Today;
                return sum;
            }
        }

        public double Market => MarketVanilla * MarketFactor;

        public static FoodTerms Compute(Town town, FoodRules r, bool includeMarket)
        {
            var terms = new FoodTerms { View = FoodView.For(town), Besieged = town.IsUnderSiege };
            var now = FoodGame.Now();
            var bound = town.Settlement?.BoundVillages;
            if (bound != null)
            {
                foreach (var village in bound)
                {
                    if (village == null) continue;
                    var kind = FoodGame.KindOf(village);
                    var term = new VillageTerm
                    {
                        Village = village,
                        Kind = kind.Food,
                        Herd = kind.Herd,
                        Working = village.VillageState == Village.VillageStates.Normal,
                        Vanilla = FoodGame.VanillaVillageFood(village),
                        Potential = FoodMath.VillageFood(village.Hearth, kind.Food, r),
                    };
                    if (term.Working) term.Full = r.Villages ? term.Potential : term.Vanilla;
                    var record = terms.View.Village(village.Settlement?.StringId);
                    if (record != null && !double.IsNaN(record.LootDay))
                    {
                        term.DaysSinceLoot = Math.Max(0, now - record.LootDay);
                        if (r.RaidRecovery) term.Factor = FoodMath.RaidFactor(term.DaysSinceLoot, r);
                    }

                    if (terms.Besieged)
                    {
                        term.Full = 0;
                    }
                    else if (term.Working && r.Livestock)
                    {
                        terms.HerdFill += FoodMath.HerdFill(village.Hearth, term.Herd, term.Factor, r);
                    }

                    terms.VillagePotential += term.Potential;
                    terms.Villages.Add(term);
                }
            }

            terms.LandsVanilla = terms.Besieged ? 0 : FoodGame.VanillaLands(town);
            terms.Lands = terms.LandsVanilla * (r.Villages ? Math.Max(0, r.LandsMult) : 1);
            if (includeMarket && town.IsTown)
            {
                var sold = town.SoldItems;
                if (sold != null)
                {
                    foreach (var log in sold)
                    {
                        if (log.Category != null && log.Category.Properties == ItemCategory.Property.BonusToFoodStores)
                            terms.MarketVanilla += log.Number;
                    }
                }
            }

            // The villages' share is a peacetime rule: it uses the lands' food as if not besieged.
            terms.MarketFactor = r.Villages
                ? FoodMath.MarketFactor(terms.VillagePotential, FoodGame.VanillaLands(town) * Math.Max(0, r.LandsMult), terms.MarketVanilla, r)
                : 1;
            if (r.Refugees && town.IsTown) terms.RefugeeFood = FoodMath.RefugeeFood(terms.View.Town.RefugeeTotal, r);
            return terms;
        }
    }

    /// <summary>
    /// The settlement food model, decorated (lead design 1-5): bound villages grow most of a town's or castle's
    /// food (by hearths and kind, only while working and not besieged), the lands around and the market count for
    /// less, looted villages recover slowly, and the day's refugees, fodder, meat spoiling and hoarding show and
    /// apply as their own lines. The game's consumption terms (prosperity, garrison, perks, buildings) are kept.
    /// Lines that replace the game's own amounts are added under the same names, so the tooltip shows one line each.
    /// Deterministic: synchronised state, settings and the machine's best food state (see <see cref="FoodView"/>).
    /// </summary>
    internal sealed class SnsSettlementFoodModel : SettlementFoodModel
    {
        private static readonly TextObject RefugeesText = new TextObject("{=sns_food_line_refugees}Refugees");
        private static readonly TextObject FodderText = new TextObject("{=sns_food_line_fodder}Livestock fodder");
        private static readonly TextObject MeatText = new TextObject("{=sns_food_line_meat}Meat spoiling");
        private static readonly TextObject HoardText = new TextObject("{=sns_food_line_hoarding}Hoarding");
        private static readonly TextObject ReturnText = new TextObject("{=sns_food_line_hoard_return}Hoarded food returning");
        private static TextObject _landsText;
        private static bool _errorLogged;

        public override int FoodStocksUpperLimit => BaseModel.FoodStocksUpperLimit;
        public override int NumberOfProsperityToEatOneFood => BaseModel.NumberOfProsperityToEatOneFood;
        public override int NumberOfMenOnGarrisonToEatOneFood => BaseModel.NumberOfMenOnGarrisonToEatOneFood;
        public override int CastleFoodStockUpperLimitBonus => BaseModel.CastleFoodStockUpperLimitBonus;

        public override ExplainedNumber CalculateTownFoodStocksChange(Town town, bool includeMarketStocks = true, bool includeDescriptions = false)
        {
            var result = BaseModel.CalculateTownFoodStocksChange(town, includeMarketStocks, includeDescriptions);
            if (town == null || town.Settlement == null) return result;
            try
            {
                AddTerms(town, ref result, includeMarketStocks, includeDescriptions);
            }
            catch (Exception ex)
            {
                if (!_errorLogged)
                {
                    _errorLogged = true;
                    Log.Error(FoodGame.FeatureId, ex, "CalculateTownFoodStocksChange");
                }
            }

            return result;
        }

        private static void AddTerms(Town town, ref ExplainedNumber result, bool includeMarket, bool describe)
        {
            var r = FoodConfig.Read();
            if (!r.Villages && !r.RaidRecovery && !r.Refugees && !r.Hoarding && !r.Livestock) return;
            var terms = FoodTerms.Compute(town, r, includeMarket);

            if (r.Villages && !terms.Besieged)
            {
                foreach (var v in terms.Villages)
                    Add(ref result, v.Full - v.Vanilla, describe ? v.Village.Name : null);
                Add(ref result, terms.Lands - terms.LandsVanilla, describe ? LandsText() : null);
            }

            if (r.Villages && includeMarket && town.IsTown && Math.Abs(terms.MarketFactor - 1) > 1e-6 && town.SoldItems != null)
            {
                foreach (var log in town.SoldItems)
                {
                    if (log.Category == null || log.Category.Properties != ItemCategory.Property.BonusToFoodStores) continue;
                    Add(ref result, log.Number * (terms.MarketFactor - 1), describe ? log.Category.GetName() : null);
                }
            }

            if (r.RaidRecovery && !terms.Besieged)
            {
                foreach (var v in terms.Villages)
                {
                    if (!v.Working || v.Factor >= 1) continue;
                    var text = describe
                        ? new TextObject("{=sns_food_line_raided}{VILLAGE}: fields recovering from a raid").SetTextVariable("VILLAGE", v.Village.Name)
                        : null;
                    Add(ref result, -v.Full * (1 - v.Factor), text);
                }
            }

            if (r.Refugees && town.IsTown) Add(ref result, -terms.RefugeeFood, describe ? RefugeesText : null);

            // The day's plan (worked out by the authority right after the town's daily tick) is applied by the
            // town's next tick. On the authority a plan older than that means the step failed for this town, and an
            // old plan is not applied again day after day. Players' games show the latest plan they know of.
            var plan = terms.View.Town.Plan;
            if (plan == null) return;
            if (terms.View.Source == FoodDataSource.Live && plan.Day >= 0 && plan.Day < FoodGame.Today() - 2) return;
            if (r.Livestock)
            {
                Add(ref result, -plan.Fodder, describe ? FodderText : null);
                Add(ref result, -plan.Spoiled, describe ? MeatText : null);
            }

            if (r.Hoarding && town.IsTown)
            {
                Add(ref result, -plan.Hoarded, describe ? HoardText : null);
                Add(ref result, plan.Returned, describe ? ReturnText : null);
            }
        }

        private static void Add(ref ExplainedNumber result, double value, TextObject description)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || Math.Abs(value) < 1e-4) return;
            result.Add((float)value, description);
        }

        private static TextObject LandsText()
        {
            if (_landsText == null) _landsText = GameTexts.FindText("str_lands_around_settlement");
            return _landsText;
        }
    }
}
