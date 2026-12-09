using System;
using System.Collections.Generic;
using System.Linq;

namespace ScarcityAndSteel.Core.Food
{
    /// <summary>
    /// A day's flows that only this mod knows, worked out at the start of the day (on the authority) and shown and
    /// applied by the food model as lines of the town's daily food change. The mod's own side (hoard, meat, herd) is
    /// updated when the plan is made; the food stocks change by the same amounts in the game's daily town tick.
    /// </summary>
    public sealed class DayPlan
    {
        public long Day = -1;

        /// <summary>Food hidden by the townsfolk today.</summary>
        public double Hoarded;

        /// <summary>Hoarded food coming back today.</summary>
        public double Returned;

        /// <summary>Meat that spoils today.</summary>
        public double Spoiled;

        /// <summary>Food the herd eats today.</summary>
        public double Fodder;

        /// <summary>Animals added by the villages today (information only).</summary>
        public double HerdAdded;

        /// <summary>Animals lost today for lack of fodder (information only).</summary>
        public double HerdLost;

        public DayPlan Copy() => (DayPlan)MemberwiseClone();
    }

    /// <summary>The mod's state for one town or castle.</summary>
    public sealed class TownFood
    {
        public TownFood(string id)
        {
            Id = id ?? "";
        }

        public string Id { get; }

        /// <summary>Food the townsfolk have hidden (not in the stocks).</summary>
        public double Hoard;

        /// <summary>Animals in the herd.</summary>
        public double Herd;

        /// <summary>Part of the food stocks that is meat (spoils fast, eaten first).</summary>
        public double Meat;

        /// <summary>Day of the last requisition, -1 = never.</summary>
        public long LastRequisitionDay = -1;

        public DayPlan Plan = new DayPlan();

        /// <summary>Refugees by the StringId of the village they fled from.</summary>
        public readonly Dictionary<string, double> Refugees = new Dictionary<string, double>(StringComparer.Ordinal);

        public double RefugeeTotal => Refugees.Values.Sum();

        public TownFood Copy()
        {
            var copy = new TownFood(Id)
            {
                Hoard = Hoard,
                Herd = Herd,
                Meat = Meat,
                LastRequisitionDay = LastRequisitionDay,
                Plan = Plan?.Copy() ?? new DayPlan(),
            };
            foreach (var kv in Refugees) copy.Refugees[kv.Key] = kv.Value;
            return copy;
        }
    }

    /// <summary>The mod's state for one village.</summary>
    public sealed class VillageFood
    {
        public VillageFood(string id)
        {
            Id = id ?? "";
        }

        public string Id { get; }

        /// <summary>Campaign day (with fraction) the village was last looted; NaN = never (or long recovered).</summary>
        public double LootDay = double.NaN;

        /// <summary>Hearths when the current raid started; -1 = no raid going on (or not seen).</summary>
        public double RaidStartHearth = -1;

        public bool IsEmpty => double.IsNaN(LootDay) && RaidStartHearth < 0;

        public VillageFood Copy() => new VillageFood(Id) { LootDay = LootDay, RaidStartHearth = RaidStartHearth };
    }

    /// <summary>Everything the food area keeps, by StringId.</summary>
    public sealed class FoodState
    {
        public readonly Dictionary<string, TownFood> Towns = new Dictionary<string, TownFood>(StringComparer.Ordinal);
        public readonly Dictionary<string, VillageFood> Villages = new Dictionary<string, VillageFood>(StringComparer.Ordinal);

        /// <summary>Campaign day the state was written (answers to players' queries), -1 when unknown.</summary>
        public long Day = -1;

        public TownFood Town(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            Towns.TryGetValue(id, out var town);
            return town;
        }

        public TownFood GetOrAddTown(string id)
        {
            var town = Town(id);
            if (town != null || string.IsNullOrEmpty(id)) return town;
            town = new TownFood(id);
            Towns[id] = town;
            return town;
        }

        public VillageFood Village(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            Villages.TryGetValue(id, out var village);
            return village;
        }

        public VillageFood GetOrAddVillage(string id)
        {
            var village = Village(id);
            if (village != null || string.IsNullOrEmpty(id)) return village;
            village = new VillageFood(id);
            Villages[id] = village;
            return village;
        }
    }
}
