using System;

namespace ScarcityAndSteel.Core.Governance
{
    public enum FoodState
    {
        /// <summary>Stocks are not falling, or last longer than the low-food mark.</summary>
        Fed,

        /// <summary>Stocks are falling and run out within the low-food mark.</summary>
        Low,

        /// <summary>The stores are empty.</summary>
        Starving,
    }

    public enum ApprovalZone
    {
        RebellionRisk,
        Unrest,
        Steady,
        Content,
    }

    /// <summary>The numbers of the approval model (settings, read at use time by the game layer).</summary>
    public sealed class ApprovalParams
    {
        /// <summary>
        /// The game's loyalty drifts 0.1 of the way to 50 each day, so a daily effect of +1 settles loyalty 10 points
        /// higher. Vanilla daily effects (policies, projects, notables) become target points at this rate times their
        /// strength.
        /// </summary>
        public const double DailyToPoints = 10;

        public double RateUp = 0.10;
        public double RateDown = 0.15;
        public double MaxDailyMove = 5;

        public double LivingPoor = 46;
        public double LivingRich = 78;
        public double TownPoorProsperity = 1500;
        public double TownRichProsperity = 7500;
        public double CastlePoorProsperity = 400;
        public double CastleRichProsperity = 1400;

        public double LowFoodDays = 14;
        public double LowFoodShare = 0.4;
        public double StarvingShare = 0.9;

        public double SecurityPivot = 50;
        public double SecurityLow = 10;
        public double SecurityHigh = 4;

        public double PolicyStrength = 0.5;
        public double OtherStrength = 0.5;
        public double PovertyHardship = 0.6;

        /// <summary>Approval points lost under fully foreign rule (none of the people of the realm's culture).</summary>
        public double ForeignRule = 10;

        public double TaxHighWeight = 30;
        public double TaxMinHardship = 0.15;
        public double TaxLowWeight = 10;
        public double TaxLowBaseShare = 0.3;
    }

    /// <summary>What the model reads about one town or castle (all synchronised game state).</summary>
    public struct ApprovalInputs
    {
        public bool IsCastle;
        public double Prosperity;
        public double FoodStocks;

        /// <summary>The settlement's food change per day (negative when the stores shrink).</summary>
        public double FoodChange;

        public double Security;
        public int TaxRatePercent;

        /// <summary>Sum of the game's daily loyalty effects of the realm's policies.</summary>
        public double PolicyDaily;

        /// <summary>Sum of the game's other daily loyalty effects (projects, issues, notables, governor perks).</summary>
        public double OtherDaily;

        /// <summary>
        /// How foreign the rule is: the share of the people not of the realm's culture (0 = all of it, 1 = none),
        /// times the culture area's penalty multiplier.
        /// </summary>
        public double ForeignWeight;
    }

    /// <summary>The approval target of one settlement, part by part (approval points).</summary>
    public sealed class ApprovalBreakdown
    {
        /// <summary>0 at the poor prosperity mark, 1 at the rich one.</summary>
        public double ProsperityShare;

        public double Living;
        public FoodState FoodState;

        /// <summary>Days until the stores run out at today's rate; infinity when they are not falling.</summary>
        public double DaysOfFood;

        /// <summary>Share of the living conditions lost to food (0 when fed).</summary>
        public double FoodShare;

        public double Food;
        public double Security;

        /// <summary>0 (rich and fed) to 1 (starving): how hard taxes bite.</summary>
        public double Hardship;

        public double Taxes;
        public double Policies;
        public double Others;

        /// <summary>Points lost to rule by a realm of another culture.</summary>
        public double ForeignRule;

        /// <summary>Sum of the parts before clamping.</summary>
        public double RawTarget;

        /// <summary>The target, 0 to 100.</summary>
        public double Target;
    }

    /// <summary>
    /// Population approval (the game's Town.Loyalty of towns and castles). Basic needs dominate: food first, then living
    /// conditions (prosperity on a scale per settlement type), with security, taxes (in proportion to hardship), foreign
    /// rule (fading as the people take the realm's culture) and the realm's policies as smaller parts. Each day
    /// approval moves toward the target by a share of the gap. Every lasting influence is a part of the target, never
    /// a fixed daily push: a push of x a day against a pull of 10% of the gap would move the resting point by 10x.
    /// </summary>
    public static class Approval
    {
        public static ApprovalBreakdown Target(ApprovalInputs input, ApprovalParams p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            var b = new ApprovalBreakdown();
            b.ProsperityShare = ProsperityShare(input.Prosperity, input.IsCastle, p);
            b.Living = p.LivingPoor + (p.LivingRich - p.LivingPoor) * b.ProsperityShare;

            b.FoodShare = FoodShareOf(input.FoodStocks, input.FoodChange, p, out var state, out var days);
            b.FoodState = state;
            b.DaysOfFood = days;
            b.Food = -b.Living * b.FoodShare;

            b.Security = SecurityEffect(input.Security, p);
            b.Hardship = Hardship(b.FoodShare, state, b.ProsperityShare, p);
            b.Taxes = TaxEffect(input.TaxRatePercent, b.Hardship, p);
            b.Policies = Finite(input.PolicyDaily) * ApprovalParams.DailyToPoints * p.PolicyStrength;
            b.Others = Finite(input.OtherDaily) * ApprovalParams.DailyToPoints * p.OtherStrength;
            b.ForeignRule = -Math.Max(0, p.ForeignRule) * Math.Max(0, Finite(input.ForeignWeight));

            b.RawTarget = b.Living + b.Food + b.Security + b.Taxes + b.Policies + b.Others + b.ForeignRule;
            b.Target = Clamp(b.RawTarget, 0, 100);
            return b;
        }

        /// <summary>
        /// Today's move from <paramref name="current"/> toward <paramref name="target"/>: a share of the gap (larger
        /// when falling), at most <see cref="ApprovalParams.MaxDailyMove"/>, never past the target.
        /// </summary>
        public static double Step(double current, double target, ApprovalParams p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (double.IsNaN(current) || double.IsNaN(target)) return 0;
            var gap = target - current;
            if (Math.Abs(gap) < 1e-9) return 0;
            var move = gap * (gap > 0 ? p.RateUp : p.RateDown);
            var cap = Math.Max(0, p.MaxDailyMove);
            if (move > cap) move = cap;
            if (move < -cap) move = -cap;
            if (gap > 0 && move > gap) move = gap;
            if (gap < 0 && move < gap) move = gap;
            return move;
        }

        /// <summary>
        /// The meter's zone. The lines compare "at or below", as the game does (Town.InRebelliousState is
        /// Loyalty &lt;= RebelliousStateStartLoyaltyThreshold; a rebellion needs Loyalty &lt;= RebellionStartLoyaltyThreshold).
        /// </summary>
        public static ApprovalZone Zone(double approval, double rebellionLine, double unrestLine, double contentFrom)
        {
            if (!(approval > rebellionLine)) return ApprovalZone.RebellionRisk;
            if (!(approval > unrestLine)) return ApprovalZone.Unrest;
            if (approval >= contentFrom) return ApprovalZone.Content;
            return ApprovalZone.Steady;
        }

        /// <summary>0 at or below the poor mark of the settlement's type, 1 at or above the rich mark.</summary>
        public static double ProsperityShare(double prosperity, bool isCastle, ApprovalParams p)
        {
            var poor = isCastle ? p.CastlePoorProsperity : p.TownPoorProsperity;
            var rich = isCastle ? p.CastleRichProsperity : p.TownRichProsperity;
            prosperity = Finite(prosperity);
            if (rich <= poor) return prosperity >= rich ? 1 : 0;
            return Clamp((prosperity - poor) / (rich - poor), 0, 1);
        }

        /// <summary>Share of the living conditions lost to food, the food state and the days of food left.</summary>
        public static double FoodShareOf(double stocks, double change, ApprovalParams p, out FoodState state, out double daysLeft)
        {
            stocks = Finite(stocks);
            change = Finite(change);
            if (stocks <= 0)
            {
                state = FoodState.Starving;
                daysLeft = 0;
                return Clamp(p.StarvingShare, 0, 1);
            }

            if (change >= 0)
            {
                state = FoodState.Fed;
                daysLeft = double.PositiveInfinity;
                return 0;
            }

            daysLeft = stocks / -change;
            if (p.LowFoodDays <= 0 || daysLeft >= p.LowFoodDays)
            {
                state = FoodState.Fed;
                return 0;
            }

            state = FoodState.Low;
            return Clamp(p.LowFoodShare, 0, 1) * (1 - daysLeft / p.LowFoodDays);
        }

        public static double SecurityEffect(double security, ApprovalParams p)
        {
            security = Clamp(Finite(security), 0, 100);
            var pivot = Clamp(p.SecurityPivot, 1, 99);
            if (security <= pivot) return -p.SecurityLow * (pivot - security) / pivot;
            return p.SecurityHigh * (security - pivot) / (100 - pivot);
        }

        /// <summary>
        /// 0 (rich and fed) to 1 (starving): food hardship (starving = 1, running out = part of it) combined with
        /// poverty (the poorest fed settlement has <see cref="ApprovalParams.PovertyHardship"/>).
        /// </summary>
        public static double Hardship(double foodShare, FoodState state, double prosperityShare, ApprovalParams p)
        {
            double food;
            if (state == FoodState.Starving) food = 1;
            else if (p.StarvingShare > 0) food = Clamp(foodShare / p.StarvingShare, 0, 1);
            else food = state == FoodState.Low ? 0.5 : 0;
            var poverty = Clamp((1 - Clamp(prosperityShare, 0, 1)) * p.PovertyHardship, 0, 1);
            return Clamp(1 - (1 - food) * (1 - poverty), 0, 1);
        }

        /// <summary>
        /// Approval points from the tax rate: 100% (the game's tax) never changes approval. Above it the penalty grows
        /// with the rate and with hardship (a little in a rich fed town, a lot in a starving or poor one); below it a
        /// small bonus, larger where people struggle.
        /// </summary>
        public static double TaxEffect(int ratePercent, double hardship, ApprovalParams p)
        {
            var r = ratePercent / 100.0;
            hardship = Clamp(Finite(hardship), 0, 1);
            if (r > 1)
            {
                var bite = Clamp(p.TaxMinHardship, 0, 1);
                return -p.TaxHighWeight * (r - 1) * (bite + (1 - bite) * hardship);
            }

            if (r < 1)
            {
                var floor = Clamp(p.TaxLowBaseShare, 0, 1);
                return p.TaxLowWeight * (1 - Math.Max(0, r)) * (floor + (1 - floor) * hardship);
            }

            return 0;
        }

        private static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;

        private static double Finite(double v) => double.IsNaN(v) || double.IsInfinity(v) ? 0 : v;
    }
}
