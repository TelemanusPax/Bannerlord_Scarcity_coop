using System.Collections.Generic;
using ScarcityAndSteel.Core.Culture;
using Xunit;

namespace ScarcityAndSteel.Tests.Culture
{
    public class NotableConversionTests
    {
        private static MixtureEntry Mixture(params (string culture, int parts)[] parts)
        {
            var entry = new MixtureEntry("a");
            foreach (var p in parts) entry.Parts[p.culture] = p.parts;
            return entry;
        }

        [Fact]
        public void Notables_come_over_one_by_one_least_powerful_first()
        {
            var notables = new List<NotableView>
            {
                new NotableView("n1", "a", 200),
                new NotableView("n2", "a", 100),
                new NotableView("n3", "a", 300),
                new NotableView("n4", "a", 50)
            };
            var half = Mixture(("a", 500000), ("b", 500000));

            var order = new List<string>();
            for (var day = 0; day < 10; day++)
            {
                var pick = NotableConversion.Choose(notables, half, 0.75, out var culture);
                if (pick < 0) break;
                Assert.Equal("b", culture);
                order.Add(notables[pick].Id);
                notables[pick] = new NotableView(notables[pick].Id, culture, notables[pick].Power);
            }

            Assert.Equal(new[] { "n4", "n2" }, order);
        }

        [Fact]
        public void On_the_frontier_the_old_families_keep_their_ways()
        {
            var notables = new List<NotableView> { new NotableView("n1", "a", 100), new NotableView("n2", "a", 20) };
            Assert.Equal(-1, NotableConversion.Choose(notables, Mixture(("a", 750000), ("b", 250000)), 0.75, out var culture));
            Assert.Null(culture);

            // Once the new culture holds most of the settlement, the weaker family comes over first.
            Assert.Equal(1, NotableConversion.Choose(notables, Mixture(("a", 600000), ("b", 400000)), 0.75, out culture));
            Assert.Equal("b", culture);
        }

        [Fact]
        public void A_converted_notable_does_not_flip_back_on_a_small_swing()
        {
            var notables = new List<NotableView> { new NotableView("n1", "a", 100) };
            Assert.Equal(0, NotableConversion.Choose(notables, Mixture(("a", 250000), ("b", 750000)), 0.75, out var culture));
            Assert.Equal("b", culture);
            notables[0] = new NotableView("n1", "b", 100);

            Assert.Equal(-1, NotableConversion.Choose(notables, Mixture(("a", 400000), ("b", 600000)), 0.75, out _));
            Assert.Equal(-1, NotableConversion.Choose(notables, Mixture(("a", 700000), ("b", 300000)), 0.75, out _));
            Assert.Equal(0, NotableConversion.Choose(notables, Mixture(("a", 760000), ("b", 240000)), 0.75, out culture));
            Assert.Equal("a", culture);
        }

        [Fact]
        public void Notables_of_a_culture_absent_from_the_mixture_go_first()
        {
            var notables = new List<NotableView> { new NotableView("strong_c", "c", 900), new NotableView("weak_a", "a", 1) };
            Assert.Equal(0, NotableConversion.Choose(notables, Mixture(("a", 1000000)), 0.75, out var culture));
            Assert.Equal("a", culture);
        }

        [Fact]
        public void Ties_are_broken_by_id_so_every_machine_picks_the_same_notable()
        {
            var notables = new List<NotableView> { new NotableView("n_b", "a", 10), new NotableView("n_a", "a", 10) };
            Assert.Equal(1, NotableConversion.Choose(notables, Mixture(("b", 1000000)), 0.75, out _));
            notables.Reverse();
            Assert.Equal(0, NotableConversion.Choose(notables, Mixture(("b", 1000000)), 0.75, out _));
        }

        [Fact]
        public void Nothing_happens_without_notables_or_mixture()
        {
            Assert.Equal(-1, NotableConversion.Choose(new List<NotableView>(), Mixture(("a", 1000000)), 0.75, out _));
            Assert.Equal(-1, NotableConversion.Choose(new List<NotableView> { new NotableView("n", "a", 1) }, new MixtureEntry("a"), 0.75, out _));
        }
    }
}
