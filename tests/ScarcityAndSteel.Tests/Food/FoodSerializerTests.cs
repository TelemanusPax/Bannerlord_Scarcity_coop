using ScarcityAndSteel.Core.Food;
using Xunit;

namespace ScarcityAndSteel.Tests.Food
{
    public class FoodSerializerTests
    {
        private static FoodState Sample()
        {
            var state = new FoodState();
            var town = state.GetOrAddTown("town_EN1");
            town.Hoard = 12.5;
            town.Herd = 40.25;
            town.Meat = 3;
            town.LastRequisitionDay = 120;
            town.Plan = new DayPlan { Day = 130, Hoarded = 1.5, Returned = 0, Spoiled = 0.3, Fodder = 1.2, HerdAdded = 0.5, HerdLost = 0 };
            town.Refugees["village_EN1_1"] = 250;
            town.Refugees["village_EN1_2"] = 33.333;
            state.GetOrAddTown("castle_EN2");
            var looted = state.GetOrAddVillage("village_EN1_1");
            looted.LootDay = 101.75;
            var raided = state.GetOrAddVillage("village_EN1_3");
            raided.RaidStartHearth = 410;
            return state;
        }

        [Fact]
        public void State_round_trips()
        {
            var text = FoodSerializer.Write(Sample());
            var read = FoodSerializer.Read(text, out var problem);
            Assert.Null(problem);
            Assert.Equal(text, FoodSerializer.Write(read));

            var town = read.Town("town_EN1");
            Assert.Equal(12.5, town.Hoard, 6);
            Assert.Equal(40.25, town.Herd, 6);
            Assert.Equal(120, town.LastRequisitionDay);
            Assert.Equal(130, town.Plan.Day);
            Assert.Equal(1.2, town.Plan.Fodder, 6);
            Assert.Equal(283.333, town.RefugeeTotal, 6);
            Assert.Equal(-1, read.Town("castle_EN2").LastRequisitionDay);
            Assert.Equal(101.75, read.Village("village_EN1_1").LootDay, 6);
            Assert.True(double.IsNaN(read.Village("village_EN1_3").LootDay));
            Assert.Equal(410, read.Village("village_EN1_3").RaidStartHearth, 6);
        }

        [Fact]
        public void Empty_village_records_are_left_out()
        {
            var state = new FoodState();
            state.GetOrAddVillage("village_x");
            Assert.Equal(FoodSerializer.Header, FoodSerializer.Write(state));
            Assert.Empty(FoodSerializer.Read(FoodSerializer.Header, out _).Villages);
        }

        [Fact]
        public void Garbled_records_are_skipped_and_reported()
        {
            var text = FoodSerializer.Write(Sample()) + ";T,town_bad,x,1,1,1,1,1,1,1,1,1,1;V,village_y,1;Q,what";
            var read = FoodSerializer.Read(text, out var problem);
            Assert.NotNull(read);
            Assert.Equal("3 unreadable food records skipped", problem);
            Assert.NotNull(read.Town("town_EN1"));
            Assert.Null(read.Town("town_bad"));
        }

        [Fact]
        public void Unknown_formats_start_fresh()
        {
            Assert.Null(FoodSerializer.Read("food9;T,a", out var problem));
            Assert.NotNull(problem);
            Assert.Null(FoodSerializer.Read(null, out problem));
            Assert.NotNull(problem);
            Assert.Null(FoodSerializer.Read("", out _));
        }

        [Fact]
        public void Odd_ids_and_negative_amounts_are_refused()
        {
            Assert.False(FoodSerializer.IsValidId("town,1"));
            Assert.False(FoodSerializer.IsValidId("town;1"));
            Assert.False(FoodSerializer.IsValidId("town=1"));
            Assert.False(FoodSerializer.IsValidId(""));
            Assert.True(FoodSerializer.IsValidId("castle_village_K1-2.b"));
            var read = FoodSerializer.Read("food1;T,town_a,-5,0,0,-1,-1,0,0,0,0,0,0;T,town_b,1,1,1,-1,-1,0,0,0,0,0,0,village_a=-3", out var problem);
            Assert.Empty(read.Towns);
            Assert.Equal("2 unreadable food records skipped", problem);
        }

        [Fact]
        public void A_town_answer_carries_the_day_the_town_and_its_villages()
        {
            var state = Sample();
            var text = FoodSerializer.WriteTown(state.Town("town_EN1"), new[] { state.Village("village_EN1_1") }, 140);
            var read = FoodSerializer.Read(text, out var problem);
            Assert.Null(problem);
            Assert.Equal(140, read.Day);
            Assert.Single(read.Towns);
            Assert.Single(read.Villages);
            Assert.Equal(250, read.Town("town_EN1").Refugees["village_EN1_1"], 6);

            var none = FoodSerializer.Read(FoodSerializer.WriteTown(null, null, 3), out problem);
            Assert.Null(problem);
            Assert.Empty(none.Towns);
            Assert.Equal(3, none.Day);
        }
    }
}
