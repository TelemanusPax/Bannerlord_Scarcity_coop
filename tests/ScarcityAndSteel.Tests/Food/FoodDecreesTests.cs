using ScarcityAndSteel.Core.Food;
using Xunit;

namespace ScarcityAndSteel.Tests.Food
{
    public class FoodDecreesTests
    {
        private static readonly FoodRules R = new FoodRules();

        private static DecreeInputs Town(bool allowed = true) => new DecreeInputs
        {
            IsTown = true,
            Allowed = allowed,
            Stocks = 100,
            Limit = 300,
            Change = -5,
            Approval = 30,
            Hoard = 100,
            Herd = 40,
            Today = 200,
        };

        [Fact]
        public void Requisition_needs_the_owner_a_hoard_room_and_a_ready_decree()
        {
            Assert.Equal(DecreeRefusal.None, FoodDecrees.CheckRequisition(Town(), R));
            Assert.Equal(DecreeRefusal.NotAllowed, FoodDecrees.CheckRequisition(Town(allowed: false), R));
            var castle = Town();
            castle.IsTown = false;
            Assert.Equal(DecreeRefusal.NotTown, FoodDecrees.CheckRequisition(castle, R));
            var recent = Town();
            recent.LastRequisitionDay = 190;
            Assert.Equal(DecreeRefusal.Cooldown, FoodDecrees.CheckRequisition(recent, R));
            var empty = Town();
            empty.Hoard = 1;
            Assert.Equal(DecreeRefusal.NothingHoarded, FoodDecrees.CheckRequisition(empty, R));
            var full = Town();
            full.Stocks = 300;
            Assert.Equal(DecreeRefusal.NoRoom, FoodDecrees.CheckRequisition(full, R));
            Assert.Equal(DecreeRefusal.Off, FoodDecrees.CheckRequisition(Town(), new FoodRules { Requisition = false }));
            Assert.Equal(DecreeRefusal.Off, FoodDecrees.CheckRequisition(Town(), new FoodRules { Hoarding = false }));
        }

        [Fact]
        public void Slaughter_needs_a_siege_or_a_shortage()
        {
            var calm = Town();
            Assert.Equal(DecreeRefusal.NoEmergency, FoodDecrees.CheckSlaughter(calm, 25, R));
            var besieged = Town();
            besieged.Besieged = true;
            Assert.Equal(DecreeRefusal.None, FoodDecrees.CheckSlaughter(besieged, 25, R));
            var short_ = Town();
            short_.Change = -20;
            Assert.Equal(DecreeRefusal.None, FoodDecrees.CheckSlaughter(short_, 100, R));
            var starving = Town();
            starving.Starving = true;
            Assert.Equal(DecreeRefusal.None, FoodDecrees.CheckSlaughter(starving, 50, R));
        }

        [Fact]
        public void Slaughter_refusals()
        {
            var d = Town();
            d.Besieged = true;
            Assert.Equal(DecreeRefusal.BadAmount, FoodDecrees.CheckSlaughter(d, 0, R));
            Assert.Equal(DecreeRefusal.BadAmount, FoodDecrees.CheckSlaughter(d, 101, R));
            Assert.Equal(DecreeRefusal.Off, FoodDecrees.CheckSlaughter(d, 25, new FoodRules { Slaughter = false }));
            var stranger = Town(allowed: false);
            stranger.Besieged = true;
            Assert.Equal(DecreeRefusal.NotAllowed, FoodDecrees.CheckSlaughter(stranger, 25, R));
            var few = Town();
            few.Besieged = true;
            few.Herd = 1;
            Assert.Equal(DecreeRefusal.NoLivestock, FoodDecrees.CheckSlaughter(few, 25, R));
            var full = Town();
            full.Besieged = true;
            full.Stocks = 299;
            Assert.Equal(DecreeRefusal.NoRoom, FoodDecrees.CheckSlaughter(full, 25, R));
        }

        [Fact]
        public void AI_requisitions_large_hoards_in_trouble_while_approval_allows()
        {
            var calm = Town();
            Assert.False(FoodDecrees.AiRequisitions(calm, R));
            var besieged = Town(allowed: false);
            besieged.Besieged = true;
            Assert.True(FoodDecrees.AiRequisitions(besieged, R));
            besieged.Hoard = 49;
            Assert.False(FoodDecrees.AiRequisitions(besieged, R));
            besieged.Hoard = 100;
            besieged.Approval = 29;
            Assert.False(FoodDecrees.AiRequisitions(besieged, R));
            besieged.Approval = 30;
            besieged.LastRequisitionDay = 199;
            Assert.False(FoodDecrees.AiRequisitions(besieged, R));
            besieged.LastRequisitionDay = -1;
            Assert.False(FoodDecrees.AiRequisitions(besieged, new FoodRules { AiDecisions = false }));
        }

        [Fact]
        public void AI_slaughters_a_quarter_a_day_when_besieged_and_nearly_out()
        {
            var d = Town(allowed: false);
            d.Besieged = true;
            d.Change = -10;
            Assert.Equal(0, FoodDecrees.AiSlaughterPercent(d, R));
            d.Change = -25;
            Assert.Equal(25, FoodDecrees.AiSlaughterPercent(d, R));
            d.Besieged = false;
            Assert.Equal(0, FoodDecrees.AiSlaughterPercent(d, R));
            d.Besieged = true;
            d.Herd = 0;
            Assert.Equal(0, FoodDecrees.AiSlaughterPercent(d, R));
        }
    }
}
