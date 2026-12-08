using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Culture;
using Xunit;

namespace ScarcityAndSteel.Tests.Culture
{
    public class CultureDriftTests
    {
        [Fact]
        public void Realm_wins_eventually_even_surrounded_by_its_old_culture()
        {
            // A village of culture a ringed by six towns of culture a, all held by realm a, is conquered by realm b.
            var w = new DriftWorld();
            for (var k = 0; k < 6; k++)
            {
                var angle = k * Math.PI / 3;
                w.Add("town_" + k, SettlementKind.Town, 15 * Math.Cos(angle), 15 * Math.Sin(angle), "a", realm: "a");
            }

            w.Add("village", SettlementKind.Village, 0, 0, "a", realm: "b", bound: "town_0");
            w.Build();

            var turnedOn = -1;
            var previous = 0d;
            for (var day = 1; day <= 6000 && turnedOn < 0; day++)
            {
                w.Step();
                var share = w.Share("village", "b");
                if (day > 30) Assert.True(share >= previous - 1e-6, "the realm's share keeps rising under uninterrupted tenure (day " + day + ")");
                previous = share;
                if (w.Entry("village").Leader() == "b") turnedOn = day;
            }

            Assert.True(turnedOn > 0, "the realm's culture never took over");
            Assert.True(turnedOn > 168, "a village deep in foreign land should take years, not months (turned on day " + turnedOn + ")");
            Assert.Equal(turnedOn, w.Entry("village").TenureDays);
            Assert.Equal("a", w.Entry("town_3").Leader());
        }

        [Fact]
        public void Contested_border_never_turns_but_a_held_border_does()
        {
            DriftWorld Border()
            {
                return new DriftWorld()
                    .Add("castle", SettlementKind.Castle, 0, 0, "a", realm: "b")
                    .Add("town_a1", SettlementKind.Town, -20, 0, "a", realm: "a")
                    .Add("town_a2", SettlementKind.Town, 0, 20, "a", realm: "a")
                    .Add("town_b", SettlementKind.Town, 25, 0, "b", realm: "b")
                    .Build();
            }

            // Changes hands every half year for ten years.
            var contested = Border();
            var maxB = 0d;
            for (var day = 0; day < 840; day++)
            {
                if (day % 42 == 0) contested.SetRealm("castle", (day / 42) % 2 == 0 ? "b" : "a");
                contested.Step();
                maxB = Math.Max(maxB, contested.Share("castle", "b"));
                Assert.Equal("a", contested.Entry("castle").Leader());
            }

            Assert.True(maxB < 0.5, "max b share " + maxB);
            Assert.True(maxB > 0.05, "the border should still feel the other side (max b share " + maxB + ")");

            // The same castle held by b without interruption turns within the same ten years.
            var held = Border();
            var turned = false;
            for (var day = 0; day < 840 && !turned; day++)
            {
                held.Step();
                turned = held.Entry("castle").Leader() == "b";
            }

            Assert.True(turned);
        }

        [Fact]
        public void Town_pulls_harder_than_village()
        {
            double Pulled(SettlementKind neighbourKind)
            {
                var w = new DriftWorld()
                    .Add("target", SettlementKind.Village, 0, 0, "a")
                    .Add("neighbour", neighbourKind, 10, 0, "b")
                    .Build();
                w.Step(30);
                return w.Share("target", "b");
            }

            var byTown = Pulled(SettlementKind.Town);
            var byCastle = Pulled(SettlementKind.Castle);
            var byVillage = Pulled(SettlementKind.Village);
            Assert.True(byTown > byCastle && byCastle > byVillage && byVillage > 0, byTown + " / " + byCastle + " / " + byVillage);
        }

        [Fact]
        public void Inertia_slows_drift()
        {
            double Pulled(double villageInertia)
            {
                var w = new DriftWorld()
                    .Add("target", SettlementKind.Village, 0, 0, "a")
                    .Add("neighbour", SettlementKind.Town, 10, 0, "b");
                w.P.VillageInertia = villageInertia;
                w.Build();
                w.Step(30);
                return w.Share("target", "b");
            }

            var light = Pulled(1);
            var heavy = Pulled(3);
            Assert.True(heavy < light && heavy > 0, light + " / " + heavy);
        }

        [Fact]
        public void Closer_neighbours_pull_harder_and_none_beyond_the_radius()
        {
            double Pulled(double distance)
            {
                var w = new DriftWorld()
                    .Add("target", SettlementKind.Village, 0, 0, "a")
                    .Add("neighbour", SettlementKind.Town, distance, 0, "b")
                    .Build();
                w.Step(10);
                return w.Share("target", "b");
            }

            Assert.True(Pulled(5) > Pulled(25));
            Assert.True(Pulled(25) > Pulled(45));
            Assert.Equal(0, Pulled(60));
        }

        [Fact]
        public void A_settlement_strongly_of_one_culture_radiates_more_of_it()
        {
            double Gain(bool mixedNeighbour)
            {
                var w = new DriftWorld()
                    .Add("target", SettlementKind.Village, 0, 0, "a")
                    .Add("neighbour", SettlementKind.Village, 10, 0, "b")
                    .Build();
                if (mixedNeighbour) w.SetMixture("neighbour", ("b", 500000), ("c", 500000));
                w.Step();
                return w.Share("target", "b");
            }

            var pure = Gain(false);
            var mixed = Gain(true);

            // Half the share radiates a quarter of the culture: per unit of share, the mixed neighbour gives less.
            Assert.True(mixed > 0);
            Assert.True(mixed < pure * 0.5 * 0.75, pure + " / " + mixed);
        }

        [Fact]
        public void Governor_pulls_his_fief_and_more_weakly_its_villages()
        {
            DriftWorld World(string governor)
            {
                return new DriftWorld()
                    .Add("castle", SettlementKind.Castle, 0, 0, "a", realm: "a", governor: governor)
                    .Add("village", SettlementKind.Village, 5, 0, "a", realm: "a", bound: "castle")
                    .Build();
            }

            var with = World("b");
            with.Step(84);
            var castle = with.Share("castle", "b");
            var village = with.Share("village", "b");
            Assert.True(castle > village && village > 0, castle + " / " + village);

            var without = World(null);
            without.Step(84);
            Assert.Equal(0, without.Share("castle", "b"));
        }

        [Fact]
        public void Bound_village_and_fortification_pull_each_other()
        {
            var w = new DriftWorld()
                .Add("castle", SettlementKind.Castle, 0, 0, "a")
                .Add("village", SettlementKind.Village, 200, 0, "b", bound: "castle")
                .Build();
            w.Step(20);
            Assert.True(w.Share("village", "a") > 0);
            Assert.True(w.Share("castle", "b") > 0);
            Assert.True(w.Share("village", "a") > w.Share("castle", "b"), "the castle is heavier and pulls harder");
        }

        [Fact]
        public void Shares_stay_normalised_on_a_random_map()
        {
            var rng = new Random(12345);
            var cultures = new[] { "a", "b", "c", "d" };
            var w = new DriftWorld();
            var forts = new List<string>();
            for (var i = 0; i < 40; i++)
            {
                var kind = (SettlementKind)rng.Next(3);
                var id = "s" + i;
                string bound = null;
                if (kind == SettlementKind.Village && forts.Count > 0) bound = forts[rng.Next(forts.Count)];
                if (kind != SettlementKind.Village) forts.Add(id);
                var culture = cultures[rng.Next(cultures.Length)];
                w.Add(id, kind, rng.NextDouble() * 200, rng.NextDouble() * 200, culture,
                    realm: cultures[rng.Next(cultures.Length)], bound: bound,
                    governor: kind != SettlementKind.Village && rng.Next(2) == 0 ? cultures[rng.Next(cultures.Length)] : null);
            }

            w.Build();
            for (var day = 0; day < 400; day++)
            {
                if (day % 30 == 0)
                {
                    for (var k = 0; k < 5; k++) w.SetRealm("s" + rng.Next(40), rng.Next(6) == 0 ? null : cultures[rng.Next(cultures.Length)]);
                }

                w.Step();
                foreach (var entry in w.State.Entries.Values)
                {
                    Assert.True(entry.IsValid());
                    Assert.All(entry.Parts.Values, v => Assert.True(v > 0));
                    Assert.InRange(entry.MovedToday, 0, CultureDrift.Million);
                }
            }
        }

        [Fact]
        public void Step_is_deterministic_and_independent_of_site_order()
        {
            DriftWorld World(bool reverse)
            {
                var rng = new Random(7);
                var w = new DriftWorld();
                var cultures = new[] { "a", "b", "c" };
                for (var i = 0; i < 30; i++)
                {
                    var kind = (SettlementKind)(i % 3);
                    w.Add("s" + i.ToString("00"), kind, rng.NextDouble() * 150, rng.NextDouble() * 150, cultures[rng.Next(3)],
                        realm: cultures[rng.Next(3)], bound: kind == SettlementKind.Village ? "s" + (i + 1).ToString("00") : null,
                        governor: kind == SettlementKind.Town ? cultures[rng.Next(3)] : null);
                }

                return w.Build(reverseOrder: reverse);
            }

            var first = World(false);
            var second = World(true);
            for (var day = 0; day < 300; day++)
            {
                if (day == 100)
                {
                    first.SetRealm("s05", "c");
                    second.SetRealm("s05", "c");
                }

                first.Step();
                second.Step();
                Assert.Equal(first.State.Fingerprint(), second.State.Fingerprint());
            }

            Assert.Equal(MixtureSerializer.Write(first.State), MixtureSerializer.Write(second.State));
        }

        [Fact]
        public void Tenure_clock_runs_for_the_realm_culture_and_restarts_on_a_change()
        {
            var w = new DriftWorld()
                .Add("own", SettlementKind.Town, 0, 0, "a", realm: "a")
                .Add("conquered", SettlementKind.Town, 100, 0, "a", realm: "b")
                .Add("unowned", SettlementKind.Town, 200, 0, "a")
                .Build(initialTenureDays: 840);

            // Land held by its own culture starts with the history; land held by another culture starts fresh.
            Assert.Equal(840, w.Entry("own").TenureDays);
            Assert.Equal(0, w.Entry("conquered").TenureDays);
            Assert.Equal(0, w.Entry("unowned").TenureDays);

            w.Step(10);
            Assert.Equal(850, w.Entry("own").TenureDays);
            Assert.Equal(10, w.Entry("conquered").TenureDays);
            Assert.Equal(0, w.Entry("unowned").TenureDays);

            // A new governor (or a regrant inside a realm of the same culture) does not touch the clock.
            w.SetGovernor("own", "b");
            w.Step(5);
            Assert.Equal(855, w.Entry("own").TenureDays);

            // Passing to a realm of another culture restarts it, and so does passing back.
            w.SetRealm("own", "c");
            w.Step();
            Assert.Equal(0, w.Entry("own").TenureDays);
            Assert.Equal("c", w.Entry("own").RealmCulture);
            w.Step(3);
            w.SetRealm("own", "a");
            w.Step();
            Assert.Equal(0, w.Entry("own").TenureDays);
        }

        [Fact]
        public void Leader_prefers_the_current_culture_on_an_exact_tie()
        {
            var entry = new MixtureEntry("a");
            entry.Parts["a"] = 500000;
            entry.Parts["b"] = 500000;
            Assert.Equal("a", entry.Leader());
            Assert.Equal("b", entry.Leader("b"));
            Assert.Equal("a", entry.Leader("c"));
        }

        [Fact]
        public void Apportion_always_adds_up_exactly()
        {
            Assert.Equal(new[] { 333334, 333333, 333333 }, CultureDrift.Apportion(new[] { 1 / 3d, 1 / 3d, 1 / 3d }, CultureDrift.Million));
            var rng = new Random(3);
            for (var t = 0; t < 500; t++)
            {
                var n = 1 + rng.Next(8);
                var raw = Enumerable.Range(0, n).Select(_ => rng.NextDouble()).ToArray();
                var sum = raw.Sum();
                var shares = raw.Select(v => v / sum).ToArray();
                var parts = CultureDrift.Apportion(shares, CultureDrift.Million);
                Assert.Equal(CultureDrift.Million, parts.Sum());
                for (var k = 0; k < n; k++) Assert.True(Math.Abs(parts[k] - shares[k] * CultureDrift.Million) < 1.0001);
            }
        }

        [Fact]
        public void New_entries_start_pure_and_built_by_their_culture()
        {
            var w = new DriftWorld()
                .Add("town", SettlementKind.Town, 0, 0, "vlandia", realm: "vlandia")
                .Build();
            var entry = w.Entry("town");
            Assert.Equal("vlandia", entry.BuilderCulture);
            Assert.Equal(CultureDrift.Million, entry.PartsOf("vlandia"));
            Assert.Single(entry.Parts);

            // A second pass adds nothing and keeps what is there.
            w.Step(3);
            var before = w.State.Fingerprint();
            Assert.Equal(0, CultureDrift.EnsureEntries(w.Map, w.State, new Dictionary<string, string> { ["town"] = "empire" },
                w.Inputs, 840));
            Assert.Equal(before, w.State.Fingerprint());
        }
    }
}
