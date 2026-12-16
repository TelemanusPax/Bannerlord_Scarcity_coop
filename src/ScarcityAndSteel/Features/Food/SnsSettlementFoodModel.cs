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

        /// <summary>The world's own food for it today (0 unless working): the game's, in Middle-earth TAOM's.</summary>
        public double Vanilla;

        /// <summary>The part of <see cref="Vanilla"/> that stands under the village's name (the rest in TAOM's line).</summary>
        public double VanillaGame;

        /// <summary>The world's food for it if it were working (its hearth level as it is now).</summary>
        public double VanillaWorking;

        /// <summary>
        /// Food at full production today: 0 unless working and not besieged; its part of the villages' peacetime food
        /// (<see cref="FoodSplit.Villages"/>, by its own food); the game's amount when "villages" is off.
        /// </summary>
        public double Full;

        /// <summary>This mod's own formula for it, undamaged (any state): its weight in the villages' share.</summary>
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

        /// <summary>The world's own lands-around food today (0 under siege): the game's, in Middle-earth TAOM's.</summary>
        public double LandsVanilla;

        /// <summary>The part of <see cref="LandsVanilla"/> that stands in the game's line (the rest in TAOM's).</summary>
        public double LandsGame;

        /// <summary>This mod's lands-around food today.</summary>
        public double Lands;

        /// <summary>The game's market food today (0 when the caller leaves the market out).</summary>
        public double MarketVanilla;

        /// <summary>This mod's market food = the game's × this (1 when "villages" is off or the fief has no villages).</summary>
        public double MarketFactor = 1;

        /// <summary>The villages' own food by this mod's formula, undamaged (V).</summary>
        public double VillagePotential;

        /// <summary>The peacetime rule's numbers (null when "villages" is off).</summary>
        public FoodSplit Split;

        public double HerdFill;
        public double RefugeeFood;

        /// <summary>The day's plan this machine knows; null when there is none or (authority) it is stale.</summary>
        public DayPlan Plan;

        public FoodView View;

        /// <summary>Food from the villages today, after raids and sieges.</summary>
        public double VillageFood
        {
            get
            {
                var sum = 0.0;
                foreach (var v in Villages) sum += v.Today;
                return sum;
            }
        }

        /// <summary>Food the villages send when all of them work and none is raided.</summary>
        public double PeaceVillages
        {
            get
            {
                if (Split != null && !Split.KeepVanilla) return Split.Villages;
                var sum = 0.0;
                foreach (var v in Villages) sum += v.VanillaWorking;
                return sum;
            }
        }

        public double Market => MarketVanilla * MarketFactor;

        public static FoodTerms Compute(Town town, FoodRules r, bool includeMarket)
        {
            var terms = new FoodTerms { View = FoodView.For(town), Besieged = town.IsUnderSiege };
            terms.Plan = CurrentPlan(terms.View);
            var now = FoodGame.Now();
            var vanillaWorking = 0.0;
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
                        VanillaGame = village.VillageState == Village.VillageStates.Normal ? WorldFood.GamesVillage(village) : 0,
                        VanillaWorking = WorldFood.Village(village),
                        Potential = FoodMath.VillageFood(village.Hearth, kind.Food, r),
                    };
                    var record = terms.View.Village(village.Settlement?.StringId);
                    if (record != null && !double.IsNaN(record.LootDay))
                    {
                        term.DaysSinceLoot = Math.Max(0, now - record.LootDay);
                        if (r.RaidRecovery) term.Factor = FoodMath.RaidFactor(term.DaysSinceLoot, r);
                    }

                    if (!terms.Besieged && term.Working && r.Livestock)
                        terms.HerdFill += FoodMath.HerdFill(village.Hearth, term.Herd, term.Factor, r);

                    vanillaWorking += term.VanillaWorking;
                    terms.VillagePotential += term.Potential;
                    terms.Villages.Add(term);
                }
            }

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

            // The peacetime rule: worked out as if every village worked and nothing were besieged, so a raid or a
            // siege loses the villages' whole share instead of moving it back to the lands and the market.
            var landsPeace = WorldFood.Lands(town);
            if (r.Villages)
            {
                var upkeep = r.Livestock && terms.Plan != null ? terms.Plan.Fodder : 0;
                terms.Split = FoodMath.Split(vanillaWorking, landsPeace, terms.MarketVanilla, terms.VillagePotential, terms.Villages.Count > 0,
                    upkeep, r);
            }

            var split = terms.Split != null && !terms.Split.KeepVanilla ? terms.Split : null;
            foreach (var term in terms.Villages)
            {
                if (!term.Working || terms.Besieged) continue;
                term.Full = split != null ? term.Potential * split.VillageScale : term.Vanilla;
            }

            terms.LandsVanilla = terms.Besieged ? 0 : landsPeace;
            terms.LandsGame = terms.Besieged ? 0 : WorldFood.GamesLands(town);
            terms.Lands = terms.Besieged ? 0 : split != null ? split.Lands : landsPeace;

            // The market keeps only its own part in a siege too: the part counted as the villages' is lost with them.
            terms.MarketFactor = split != null ? split.MarketFactor : 1;
            if (r.Refugees && town.IsTown) terms.RefugeeFood = FoodMath.RefugeeFood(terms.View.Town.RefugeeTotal, r);
            return terms;
        }

        /// <summary>
        /// The day's plan (worked out by the authority right after the town's daily tick, applied by its next tick).
        /// On the authority a plan older than that means the step failed for this town: it is not applied again day
        /// after day. Players' games use the latest plan they know of.
        /// </summary>
        private static DayPlan CurrentPlan(FoodView view)
        {
            var plan = view.Town.Plan;
            if (plan == null) return null;
            if (view.Source == FoodDataSource.Live && plan.Day >= 0 && plan.Day < FoodGame.Today() - 2) return null;
            return plan;
        }
    }

    /// <summary>
    /// The settlement food model, decorated (lead design 1-5): in peacetime the bound villages grow most of a town's
    /// or castle's own food (part of the lands' and market's food is counted as theirs; the total never falls below
    /// the game's, see <see cref="FoodMath.Split"/>), only while working and not besieged; looted villages recover
    /// slowly; the day's refugees, fodder, meat spoiling and hoarding show and apply as their own lines. The game's
    /// consumption terms (prosperity, garrison, perks, buildings) are kept.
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
        private static SnsSettlementFoodModel _active;

        public SnsSettlementFoodModel()
        {
            _active = this;
        }

        /// <summary>The food model below this one: the world's own rules.</summary>
        internal static SettlementFoodModel World => _active?.BaseModel;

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
                var apart = terms.LandsVanilla - terms.LandsGame;
                foreach (var v in terms.Villages)
                {
                    Add(ref result, v.Full - v.VanillaGame, describe ? v.Village.Name : null);
                    apart += v.Vanilla - v.VanillaGame;
                }

                Add(ref result, terms.Lands - terms.LandsGame, describe ? LandsText() : null);

                // What TAOM adds in a line of its own is shared out in the lines above.
                Add(ref result, -apart, describe ? WorldFood.LineText : null);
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

            var plan = terms.Plan;
            if (plan == null) return;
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
