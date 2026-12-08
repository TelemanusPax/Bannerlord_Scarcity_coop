using System.Collections.Generic;
using ScarcityAndSteel.Core.Culture;
using Xunit;

namespace ScarcityAndSteel.Tests.Culture
{
    public class DisplayAndLoyaltyTests
    {
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["vlandia"] = "Vla",
            ["empire"] = "Emp",
            ["battania"] = "Bat"
        };

        private static string Describe(MixtureEntry entry) =>
            MixtureDisplay.Describe(entry, id => Names.TryGetValue(id, out var n) ? n : null, 3, 5000, 995000, 500);

        [Fact]
        public void Pure_quiet_settlements_keep_their_plain_name()
        {
            Assert.Equal(string.Empty, Describe(CultureDrift.Pure("vlandia")));
        }

        [Fact]
        public void Mixed_settlements_list_cultures_largest_first_with_the_days_movement()
        {
            var entry = new MixtureEntry("empire");
            entry.Parts["empire"] = 380000;
            entry.Parts["vlandia"] = 620000;
            Assert.Equal("Vla 62% Emp 38%", Describe(entry));

            entry.MovedToday = 4000;
            Assert.Equal("Vla 62% Emp 38%, moved 0.4% today", Describe(entry));

            // A tiny third culture is left out; a nearly pure settlement that moved still says so.
            entry.Parts["vlandia"] = 618000;
            entry.Parts["battania"] = 2000;
            Assert.Equal("Vla 62% Emp 38%, moved 0.4% today", Describe(entry));

            var nearlyPure = new MixtureEntry("vlandia") { MovedToday = 1200 };
            nearlyPure.Parts["vlandia"] = 998000;
            nearlyPure.Parts["empire"] = 2000;
            Assert.Equal("Vla 99%, moved 0.1% today", Describe(nearlyPure));
        }

        [Fact]
        public void Percent_never_rounds_an_intermediate_share_to_0_or_100()
        {
            Assert.Equal(0, MixtureDisplay.Percent(0));
            Assert.Equal(1, MixtureDisplay.Percent(1));
            Assert.Equal(63, MixtureDisplay.Percent(625000));
            Assert.Equal(99, MixtureDisplay.Percent(999999));
            Assert.Equal(100, MixtureDisplay.Percent(CultureDrift.Million));
            Assert.Equal("Vla", MixtureDisplay.Abbreviate("Vlandia"));
            Assert.Equal("Emp", MixtureDisplay.Abbreviate(" Empire "));
        }

        [Fact]
        public void Conquest_penalty_fades_with_the_realms_share()
        {
            Assert.Equal(-3, CultureLoyalty.Penalty(-3, 0, 1), 9);
            Assert.Equal(-1.5, CultureLoyalty.Penalty(-3, 0.5, 1), 9);
            Assert.Equal(0, CultureLoyalty.Penalty(-3, 1, 1), 9);
            Assert.Equal(-6, CultureLoyalty.Penalty(-3, -0.2, 2), 9);
            Assert.Equal(0, CultureLoyalty.Penalty(-3, 1.3, 1), 9);
            Assert.Equal(-3, CultureLoyalty.Penalty(-3, double.NaN, 1), 9);

            // Daily falls are small and smooth: no jump when the realm's culture takes the lead at 50%.
            var below = CultureLoyalty.Penalty(-3, 0.499, 1);
            var above = CultureLoyalty.Penalty(-3, 0.501, 1);
            Assert.True(above - below < 0.01);
        }
    }
}
