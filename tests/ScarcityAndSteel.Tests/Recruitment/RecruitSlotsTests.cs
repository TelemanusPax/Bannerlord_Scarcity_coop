using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class RecruitSlotsTests
    {
        [Theory]
        [InlineData(true, 5, 30)]
        [InlineData(true, 1, 6)]
        [InlineData(false, 5, 6)]
        [InlineData(true, 0, 6)]
        [InlineData(true, 99, 60)]
        public void Slot_count_is_six_times_the_multiplier_in_force(bool enabled, int mult, int expected)
            => Assert.Equal(expected, RecruitSlots.SlotCount(enabled, mult));

        [Theory]
        [InlineData(0, 5, 0)]
        [InlineData(4, 5, 0)]
        [InlineData(5, 5, 1)]
        [InlineData(14, 5, 2)]
        [InlineData(29, 5, 5)]
        [InlineData(35, 5, 5)]
        [InlineData(3, 1, 3)]
        public void Each_slot_takes_the_chance_of_its_vanilla_slot(int index, int mult, int expected)
            => Assert.Equal(expected, RecruitSlots.VanillaSlotOf(index, mult));

        [Theory]
        [InlineData(-1, 5, -1)]
        [InlineData(0, 5, 4)]
        [InlineData(2, 5, 14)]
        [InlineData(5, 5, 29)]
        [InlineData(6, 5, 34)]
        [InlineData(3, 1, 3)]
        public void Inclusive_maximum_opens_whole_groups(int vanillaMax, int mult, int expected)
            => Assert.Equal(expected, RecruitSlots.ScaleInclusiveMax(vanillaMax, mult));

        [Theory]
        [InlineData(-1, 5, -1)]
        [InlineData(0, 5, 0)]
        [InlineData(3, 5, 15)]
        [InlineData(6, 5, 30)]
        [InlineData(3, 1, 3)]
        public void Exclusive_maximum_opens_whole_groups(int vanillaMax, int mult, int expected)
            => Assert.Equal(expected, RecruitSlots.ScaleExclusiveMax(vanillaMax, mult));

        [Fact]
        public void A_slot_is_open_exactly_when_vanilla_opens_its_vanilla_slot()
        {
            for (var mult = 1; mult <= RecruitSlots.MaxMult; mult++)
            {
                var slots = RecruitSlots.VanillaSlots * mult;
                for (var max = -3; max <= RecruitSlots.VanillaSlots + 1; max++)
                {
                    for (var index = 0; index < slots; index++)
                    {
                        var group = RecruitSlots.VanillaSlotOf(index, mult);
                        // Player screen (HeroHelper.HeroCanRecruitFromHero): open when index <= max.
                        Assert.Equal(group <= max, index <= RecruitSlots.ScaleInclusiveMax(max, mult));
                        // AI recruiting and garrisons: open when index < max.
                        Assert.Equal(group < max, index < RecruitSlots.ScaleExclusiveMax(max, mult));
                    }
                }
            }
        }

        [Fact]
        public void Every_group_has_the_same_number_of_slots()
        {
            const int mult = 5;
            var counts = new int[RecruitSlots.VanillaSlots];
            for (var index = 0; index < RecruitSlots.VanillaSlots * mult; index++) counts[RecruitSlots.VanillaSlotOf(index, mult)]++;
            Assert.All(counts, c => Assert.Equal(mult, c));
        }

        [Fact]
        public void Enlarge_keeps_the_recruits_and_never_shrinks()
        {
            var a = new object();
            var b = new object();
            var slots = new[] { a, null, b, null, null, null };
            var larger = RecruitSlots.Enlarge(slots, 30);
            Assert.Equal(30, larger.Length);
            Assert.Same(a, larger[0]);
            Assert.Same(b, larger[2]);
            for (var i = 6; i < 30; i++) Assert.Null(larger[i]);

            Assert.Same(larger, RecruitSlots.Enlarge(larger, 12));
            Assert.Same(larger, RecruitSlots.Enlarge(larger, 30));
            Assert.Null(RecruitSlots.Enlarge<object>(null, 30));
        }

        [Theory]
        [InlineData(30, 30, 30)]
        [InlineData(30, 40, 30)]
        [InlineData(30, 12, 12)]
        [InlineData(30, 6, 6)]
        [InlineData(30, 3, 6)]
        [InlineData(6, 30, 6)]
        public void Loops_never_pass_the_shortest_array(int slotCount, int shortest, int expected)
            => Assert.Equal(expected, RecruitSlots.LoopSlots(slotCount, shortest));

        [Theory]
        [InlineData(4, 5, 20)]
        [InlineData(2, 5, 10)]
        [InlineData(4, 1, 4)]
        [InlineData(0, 5, 0)]
        public void Ai_visit_window_scales_with_the_slots(int window, int mult, int expected)
            => Assert.Equal(expected, RecruitSlots.ScaleWindow(window, mult));

        [Theory]
        [InlineData(5, 5)]
        [InlineData(1, 1)]
        [InlineData(0, 1)]
        public void Ai_takes_one_pass_per_slot_multiple(int mult, int expected)
            => Assert.Equal(expected, RecruitSlots.AiPasses(mult));
    }
}
