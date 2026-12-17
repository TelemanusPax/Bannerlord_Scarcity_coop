using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Roster;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Two realms' men against each other (/sns_autotest_sides:mirkwood=150:empire_s=300;vlandia=300:isengard=300): field
    /// battles fought to the end by the AI on both sides, to see what the mod's rules make of one people's arms against
    /// another's. Each side is made up as that realm's lord parties are at the moment, so load a save that has them. A pair
    /// is fought twice in a row, the second time with the sides swapped, because the player's own side attacks and has the
    /// test's invulnerable hero. None of the feature checks run. /sns_autotest_set changes a setting for such a run.
    /// </summary>
    internal static class AutotestSides
    {
        private sealed class Force
        {
            internal string Realm;
            internal int Men;
            internal double Strength;

            public override string ToString() => Men + " of " + Realm + " (strength " + Strength.ToString("0", CultureInfo.InvariantCulture) + ")";
        }

        private static readonly List<Force[]> Pairs = Parse(DevFlags.Value("/sns_autotest_sides:"));

        public static readonly bool Enabled = DevFlags.Autotest && Pairs.Count > 0;

        private static Force _own;
        private static Force _enemy;
        private static readonly List<string> Results = new List<string>();

        /// <summary>Puts this battle's men into both parties; returns what went wrong, or null.</summary>
        public static string Prepare(int battle, TroopRoster own, TroopRoster enemies)
        {
            var pair = Pairs[(battle - 1) / 2 % Pairs.Count];
            _own = pair[(battle - 1) % 2];
            _enemy = pair[battle % 2];
            return Fill(_own, own) ?? Fill(_enemy, enemies);
        }

        private static string Fill(Force force, TroopRoster roster)
        {
            var realm = Kingdom.All.FirstOrDefault(k => k.StringId == force.Realm);
            if (realm == null) return "no realm " + force.Realm + " in this campaign";
            var troops = new Dictionary<CharacterObject, int>();
            foreach (var party in realm.AllParties.Where(p => p.IsLordParty))
            {
                foreach (var element in party.MemberRoster.GetTroopRoster())
                {
                    if (element.Character == null || element.Character.IsHero) continue;
                    troops.TryGetValue(element.Character, out var men);
                    troops[element.Character] = men + element.Number;
                }
            }

            var total = troops.Values.Sum();
            if (total == 0) return "the lords of " + force.Realm + " have no men";

            // Shares rounded down, then one more for those that lost most by it, until the number is right.
            var shares = troops.OrderBy(t => t.Key.StringId, StringComparer.Ordinal)
                .Select(t => (Troop: t.Key, Exact: (double)t.Value * force.Men / total)).ToList();
            var counts = shares.ToDictionary(s => s.Troop, s => (int)s.Exact);
            foreach (var share in shares.OrderByDescending(s => s.Exact - (int)s.Exact).Take(force.Men - counts.Values.Sum())) counts[share.Troop]++;
            var model = Campaign.Current.Models.MilitaryPowerModel;
            force.Strength = counts.Sum(c => c.Value * (double)model.GetDefaultTroopPower(c.Key));
            foreach (var count in counts.Where(c => c.Value > 0)) roster.AddToCounts(count.Key, count.Value);
            return null;
        }

        public static string Describe() => _own + " attack " + _enemy;

        /// <summary>One line on how the battle went, also kept for the table at the end.</summary>
        public static string Result(string outcome, AutotestBattleLogic.SideStats own, AutotestBattleLogic.SideStats enemies)
        {
            var line = Describe() + ": " + outcome + "; " + Losses(_own, own) + "; " + Losses(_enemy, enemies);
            Results.Add(line);
            return line;
        }

        private static string Losses(Force force, AutotestBattleLogic.SideStats side) =>
            force.Realm + " lost " + (side.Killed + side.Wounded) + " of " + side.Spawned + " (" + side.Killed + " killed), " + side.Routed + " fled";

        public static void LogTable() => Log.Info("[autotest] peoples against each other:" + Environment.NewLine + "  " + string.Join(Environment.NewLine + "  ", Results));

        private static List<Force[]> Parse(string text)
        {
            var pairs = new List<Force[]>();
            foreach (var pair in (text ?? string.Empty).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var forces = pair.Split(':').Select(f => f.Split('=')).Where(f => f.Length == 2 && int.TryParse(f[1], out var men) && men > 0)
                    .Select(f => new Force { Realm = f[0].Trim(), Men = int.Parse(f[1], CultureInfo.InvariantCulture) }).ToArray();
                if (forces.Length == 2) pairs.Add(forces);
            }

            return pairs;
        }
    }
}
