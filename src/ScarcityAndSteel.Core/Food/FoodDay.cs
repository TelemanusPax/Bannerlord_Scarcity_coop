using System;
using System.Collections.Generic;
using System.Linq;

namespace ScarcityAndSteel.Core.Food
{
    /// <summary>What the daily plan needs to know about a town or castle (read from the game on the authority).</summary>
    public sealed class TownDayInputs
    {
        public long Day;
        public bool IsTown;

        /// <summary>Food in the stores now (meat included).</summary>
        public double Stocks;

        /// <summary>Approval (the game's loyalty), 0-100.</summary>
        public double Approval;

        /// <summary>Animals the bound villages send today (0 while besieged).</summary>
        public double HerdFill;

        public double HerdCap;

        /// <summary>Food the people, garrison and refugees eat a day: the meat goes first.</summary>
        public double DailyEating;
    }

    /// <summary>Where a day's settling refugees go.</summary>
    public sealed class SettleResult
    {
        /// <summary>People going back to each village (by StringId), in id order.</summary>
        public readonly List<KeyValuePair<string, double>> Home = new List<KeyValuePair<string, double>>();

        /// <summary>People joining the town.</summary>
        public double JoinTown;

        /// <summary>People turned away because the town holds more refugees than it can take (prosperity fell).</summary>
        public double TurnedAway;

        public double HomeTotal => Home.Sum(kv => kv.Value);
    }

    /// <summary>The daily step of one town or castle, and the refugees' arrival and settling. Pure.</summary>
    public static class FoodDay
    {
        /// <summary>Refugees below this many people from one village settle all at once.</summary>
        public const double LastFewPeople = 1;

        /// <summary>
        /// Works out today's plan (fodder, meat spoiling, hoarding) and updates the town's own state for it (herd, meat,
        /// hoard). The food stocks change by the plan in the game's town tick, through the food model.
        /// </summary>
        public static DayPlan Plan(TownFood town, TownDayInputs inputs, FoodRules r)
        {
            var plan = new DayPlan { Day = inputs.Day };
            var stocks = Math.Max(0, inputs.Stocks);

            if (r.Livestock)
            {
                var before = Math.Max(0, town.Herd);
                var cap = Math.Max(0, inputs.HerdCap);
                // Above the cap (the town shrank) the herd stops growing but keeps its animals.
                var herd = before >= cap ? before : Math.Min(before + Math.Max(0, inputs.HerdFill), cap);
                plan.HerdAdded = Math.Max(0, herd - before);
                var fodder = FoodMath.Fodder(herd, r);
                if (fodder > 0 && stocks < fodder)
                {
                    plan.HerdLost = herd * FoodMath.Clamp01(r.HerdStarveLoss);
                    herd -= plan.HerdLost;
                    fodder = 0;
                }

                plan.Fodder = fodder;
                town.Herd = Math.Max(0, herd);

                var meat = Math.Min(Math.Max(0, town.Meat), stocks);
                var spoiled = FoodMath.MeatSpoil(meat, r);
                var eaten = Math.Min(meat - spoiled, Math.Max(0, inputs.DailyEating));
                plan.Spoiled = spoiled;
                town.Meat = Math.Max(0, meat - spoiled - eaten);
            }

            if (r.Hoarding && inputs.IsTown)
            {
                plan.Hoarded = FoodMath.Hoarded(stocks, inputs.Approval, r);
                plan.Returned = FoodMath.HoardReturn(town.Hoard, inputs.Approval, r);
                town.Hoard = Math.Max(0, town.Hoard + plan.Hoarded - plan.Returned);
            }

            town.Plan = plan;
            return plan;
        }

        /// <summary>
        /// Takes in people fleeing from <paramref name="villageId"/>, up to the town's room
        /// (<paramref name="cap"/> minus the refugees already there). Returns how many were taken in.
        /// </summary>
        public static double Admit(TownFood town, string villageId, double people, double cap)
        {
            if (town == null || string.IsNullOrEmpty(villageId) || !(people > 0)) return 0;
            var room = Math.Max(0, cap - town.RefugeeTotal);
            var taken = Math.Min(people, room);
            if (taken <= 0) return 0;
            town.Refugees.TryGetValue(villageId, out var already);
            town.Refugees[villageId] = already + taken;
            return taken;
        }

        /// <summary>
        /// A day of settling: refugees beyond <paramref name="cap"/> are turned away (from every village alike), then
        /// the settle rate of each village's refugees settles, the home share going back to the village and the rest
        /// joining the town. The last few people of a village settle all at once.
        /// </summary>
        public static SettleResult Settle(TownFood town, double cap, FoodRules r)
        {
            var result = new SettleResult();
            if (town == null || town.Refugees.Count == 0) return result;

            var total = town.RefugeeTotal;
            var keep = total > cap ? Math.Max(0, cap) / total : 1;
            var rate = FoodMath.Clamp01(r.RefugeeSettleRate);
            var homeShare = FoodMath.Clamp01(r.RefugeeHomeShare);
            foreach (var origin in town.Refugees.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList())
            {
                var people = town.Refugees[origin];
                if (keep < 1)
                {
                    result.TurnedAway += people * (1 - keep);
                    people *= keep;
                }

                var settling = people * rate;
                if (rate > 0 && people - settling < LastFewPeople) settling = people;
                var home = settling * homeShare;
                if (home > 0) result.Home.Add(new KeyValuePair<string, double>(origin, home));
                result.JoinTown += settling - home;
                people -= settling;
                if (people <= 1e-9) town.Refugees.Remove(origin);
                else town.Refugees[origin] = people;
            }

            return result;
        }
    }
}
