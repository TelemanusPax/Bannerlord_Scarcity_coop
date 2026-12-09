using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ScarcityAndSteel.Core.Food
{
    /// <summary>
    /// Text form of <see cref="FoodState"/>, used for the save (one string under a versioned key) and for the answers
    /// to players' "food.state" queries. One line, records separated by ';', fields by ',':
    /// <c>food1;d,&lt;day&gt;;T,&lt;town&gt;,&lt;hoard&gt;,&lt;herd&gt;,&lt;meat&gt;,&lt;last requisition day&gt;,&lt;plan day&gt;,
    /// &lt;hoarded&gt;,&lt;returned&gt;,&lt;spoiled&gt;,&lt;fodder&gt;,&lt;herd added&gt;,&lt;herd lost&gt;[,&lt;village&gt;=&lt;refugees&gt;...];
    /// V,&lt;village&gt;,&lt;loot day or -&gt;,&lt;raid start hearth&gt;</c>.
    /// Numbers are invariant-culture; ids are game StringIds (letters, digits, '_', '-', '.').
    /// </summary>
    public static class FoodSerializer
    {
        public const string Header = "food1";
        private const int TownFixedFields = 13;

        public static string Write(FoodState state)
        {
            var sb = new StringBuilder(Header);
            if (state == null) return sb.ToString();
            if (state.Day >= 0) sb.Append(";d,").Append(state.Day.ToString(CultureInfo.InvariantCulture));
            foreach (var town in state.Towns.Values.OrderBy(t => t.Id, StringComparer.Ordinal)) AppendTown(sb, town);
            foreach (var village in state.Villages.Values.OrderBy(v => v.Id, StringComparer.Ordinal))
            {
                if (!village.IsEmpty) AppendVillage(sb, village);
            }

            return sb.ToString();
        }

        /// <summary>One town's state and its villages' (an answer to a player's query).</summary>
        public static string WriteTown(TownFood town, IEnumerable<VillageFood> villages, long day)
        {
            var state = new FoodState { Day = day };
            if (town != null && IsValidId(town.Id)) state.Towns[town.Id] = town;
            if (villages != null)
            {
                foreach (var village in villages)
                {
                    if (village != null && IsValidId(village.Id)) state.Villages[village.Id] = village;
                }
            }

            return Write(state);
        }

        /// <summary>
        /// Reads a state. Returns null (and a problem) when the text isn't in this format at all; otherwise the state,
        /// with unreadable records left out and counted in <paramref name="problem"/> (null when everything was read).
        /// </summary>
        public static FoodState Read(string text, out string problem)
        {
            problem = null;
            if (text == null)
            {
                problem = "no food data";
                return null;
            }

            var records = text.Split(';');
            if (records.Length == 0 || records[0].Trim() != Header)
            {
                problem = "food data in an unknown format";
                return null;
            }

            var state = new FoodState();
            var bad = 0;
            for (var i = 1; i < records.Length; i++)
            {
                var record = records[i].Trim();
                if (record.Length == 0) continue;
                var fields = record.Split(',');
                bool ok;
                switch (fields[0])
                {
                    case "d":
                        ok = fields.Length == 2 && long.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out state.Day);
                        break;
                    case "T":
                        ok = ReadTown(fields, state);
                        break;
                    case "V":
                        ok = ReadVillage(fields, state);
                        break;
                    default:
                        ok = false;
                        break;
                }

                if (!ok) bad++;
            }

            if (bad > 0) problem = bad + " unreadable food record" + (bad == 1 ? "" : "s") + " skipped";
            return state;
        }

        public static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 128) return false;
            foreach (var c in id)
            {
                var ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '.';
                if (!ok) return false;
            }

            return true;
        }

        private static void AppendTown(StringBuilder sb, TownFood town)
        {
            if (town == null || !IsValidId(town.Id)) return;
            var plan = town.Plan ?? new DayPlan();
            sb.Append(";T,").Append(town.Id)
                .Append(',').Append(Num(town.Hoard))
                .Append(',').Append(Num(town.Herd))
                .Append(',').Append(Num(town.Meat))
                .Append(',').Append(town.LastRequisitionDay.ToString(CultureInfo.InvariantCulture))
                .Append(',').Append(plan.Day.ToString(CultureInfo.InvariantCulture))
                .Append(',').Append(Num(plan.Hoarded))
                .Append(',').Append(Num(plan.Returned))
                .Append(',').Append(Num(plan.Spoiled))
                .Append(',').Append(Num(plan.Fodder))
                .Append(',').Append(Num(plan.HerdAdded))
                .Append(',').Append(Num(plan.HerdLost));
            foreach (var kv in town.Refugees.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                if (!IsValidId(kv.Key) || !(kv.Value > 0)) continue;
                sb.Append(',').Append(kv.Key).Append('=').Append(Num(kv.Value));
            }
        }

        private static void AppendVillage(StringBuilder sb, VillageFood village)
        {
            if (village == null || !IsValidId(village.Id)) return;
            sb.Append(";V,").Append(village.Id)
                .Append(',').Append(double.IsNaN(village.LootDay) ? "-" : Num(village.LootDay))
                .Append(',').Append(Num(village.RaidStartHearth < 0 ? -1 : village.RaidStartHearth));
        }

        private static bool ReadTown(string[] fields, FoodState state)
        {
            if (fields.Length < TownFixedFields || !IsValidId(fields[1])) return false;
            var town = new TownFood(fields[1]);
            var plan = new DayPlan();
            if (!TryNum(fields[2], out town.Hoard) || !TryNum(fields[3], out town.Herd) || !TryNum(fields[4], out town.Meat) ||
                !long.TryParse(fields[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out town.LastRequisitionDay) ||
                !long.TryParse(fields[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out plan.Day) ||
                !TryNum(fields[7], out plan.Hoarded) || !TryNum(fields[8], out plan.Returned) ||
                !TryNum(fields[9], out plan.Spoiled) || !TryNum(fields[10], out plan.Fodder) ||
                !TryNum(fields[11], out plan.HerdAdded) || !TryNum(fields[12], out plan.HerdLost))
                return false;

            if (town.Hoard < 0 || town.Herd < 0 || town.Meat < 0) return false;
            for (var i = TownFixedFields; i < fields.Length; i++)
            {
                var eq = fields[i].IndexOf('=');
                if (eq <= 0) return false;
                var origin = fields[i].Substring(0, eq);
                if (!IsValidId(origin) || !TryNum(fields[i].Substring(eq + 1), out var people) || people < 0) return false;
                town.Refugees[origin] = people;
            }

            town.Plan = plan;
            state.Towns[town.Id] = town;
            return true;
        }

        private static bool ReadVillage(string[] fields, FoodState state)
        {
            if (fields.Length != 4 || !IsValidId(fields[1])) return false;
            var village = new VillageFood(fields[1]);
            if (fields[2] != "-")
            {
                if (!TryNum(fields[2], out var lootDay)) return false;
                village.LootDay = lootDay;
            }

            if (!TryNum(fields[3], out var start)) return false;
            village.RaidStartHearth = start < 0 ? -1 : start;
            state.Villages[village.Id] = village;
            return true;
        }

        private static string Num(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) value = 0;
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static bool TryNum(string text, out double value)
        {
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
