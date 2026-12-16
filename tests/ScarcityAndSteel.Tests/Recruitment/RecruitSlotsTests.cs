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

        private static string[] Slots(string text)
        {
            var slots = new string[text.Length];
            for (var i = 0; i < text.Length; i++) slots[i] = text[i] == '.' ? null! : text[i].ToString();
            return slots;
        }

        private static string Text(string[] slots) => string.Concat(System.Linq.Enumerable.Select(slots, s => s ?? "."));

        [Theory]
        [InlineData("aa.ab.x.a", 9, 6)]   // the first recruit who would desert, behind empty slots
        [InlineData("aa.ab.x.a", 5, 5)]   // out of reach: nothing is cut
        [InlineData("x........", 9, 0)]
        [InlineData("aabbaabb.", 9, 9)]
        [InlineData("aa", 20, 20)]         // never reads past the array
        public void Nobody_reaches_past_the_first_recruit_who_would_desert(string slots, int end, int expected)
            => Assert.Equal(expected, RecruitSlots.FirstRefused(Slots(slots), end, s => s == "x"));

        [Fact]
        public void Each_kind_of_recruit_is_asked_about_once()
        {
            var a = new object();
            var b = new object();
            var asked = 0;
            Assert.Equal(6, RecruitSlots.FirstRefused(new[] { a, b, a, a, b, a }, 6, _ =>
            {
                asked++;
                return false;
            }));
            Assert.Equal(2, asked);
            Assert.Equal(4, RecruitSlots.FirstRefused<object>(null, 4, _ => true));
        }

        [Theory]
        [InlineData("3.1.2", 5, "1.2.3")]
        [InlineData("..9.1", 5, "..1.9")]
        [InlineData("4321", 2, "3421")]   // only the slots in force
        [InlineData("123", 3, "123")]
        [InlineData("....", 4, "....")]
        public void Recruits_are_sorted_around_the_empty_slots(string slots, int count, string expected)
        {
            var array = Slots(slots);
            RecruitSlots.SortFilled(array, count, s => s[0]);
            Assert.Equal(expected, Text(array));
        }

        [Fact]
        public void Sorting_keeps_the_order_of_equals_and_matches_a_plain_sort()
        {
            var random = new System.Random(7);
            for (var round = 0; round < 200; round++)
            {
                var slots = new string[30];
                for (var i = 0; i < slots.Length; i++)
                    if (random.NextDouble() < 0.4) slots[i] = (char)('1' + random.Next(5)) + ":" + i.ToString("00");
                var expected = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.Where(slots, s => s != null), s => s[0]));
                var empty = System.Array.ConvertAll(slots, s => s == null);
                RecruitSlots.SortFilled(slots, slots.Length, s => s[0]);
                Assert.Equal(empty, System.Array.ConvertAll(slots, s => s == null));
                Assert.Equal(expected, System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(slots, s => s != null)));
            }
        }

        [Fact]
        public void A_converted_fief_gets_as_many_recruits_as_it_had_shared_by_its_notables()
        {
            var notables = new[] { Slots("......"), Slots("a....."), null!, Slots("......") };
            Assert.Equal(7, RecruitSlots.Spread(notables, 6, 7, i => "n" + i));
            Assert.Equal(new[] { "n0", "n0", "n0", null, null, null }, notables[0]);
            Assert.Equal(new[] { "a", "n1", "n1", null, null, null }, notables[1]);
            Assert.Equal(new[] { "n3", "n3", null, null, null, null }, notables[3]);
        }

        [Fact]
        public void Sharing_out_recruits_stops_when_there_is_no_room_or_nobody_comes()
        {
            var full = new[] { Slots("ab"), Slots("c.") };
            Assert.Equal(1, RecruitSlots.Spread(full, 2, 50, _ => "n"));
            Assert.Equal("cn", Text(full[1]));
            Assert.Equal(0, RecruitSlots.Spread(new[] { Slots("....") }, 4, 3, _ => (string)null!));
            Assert.Equal(0, RecruitSlots.Spread(new[] { Slots("....") }, 4, -2, _ => "n"));
            Assert.Equal(2, RecruitSlots.Spread(new[] { Slots("....") }, 2, 4, _ => "n"));
        }

        [Theory]
        [InlineData(200, 2, 0.0664)]
        [InlineData(100, 4, 0.0464)]
        [InlineData(3, 4, 0)]             // the game's logarithm is negative there
        [InlineData(0, 3, 0)]
        [InlineData(100, 0, 0)]
        public void A_notables_standing_moves_his_recruits_up_as_in_the_game(double power, int tier, double expected)
            => Assert.Equal(expected, RecruitSlots.UpgradeChance(power, tier), 4);
    }
}
