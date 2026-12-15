using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Skills;
using Xunit;

namespace ScarcityAndSteel.Tests.Skills
{
    public class SkillAwardsTests
    {
        private static double Req(int level) => SkillXpCurve.XpRequired(level, false);

        private static SkillSlot Slot(string id, int level, double extra) => new SkillSlot(id, level, Req(level) + extra);

        [Theory]
        [InlineData(60, 400, 24000)]
        [InlineData(0.5, 1, 1)]
        [InlineData(1.25, 2, 3)] // 2.5 rounds away from zero
        [InlineData(0, 400, 0)]
        [InlineData(-5, 400, 0)]
        [InlineData(60, 0, 0)]
        [InlineData(60, -1, 0)]
        [InlineData(double.NaN, 400, 0)]
        [InlineData(60, double.NaN, 0)]
        [InlineData(double.PositiveInfinity, 400, SkillAwards.MaxAward)]
        [InlineData(1e12, 400, SkillAwards.MaxAward)]
        public void Battle_xp_is_enemy_strength_times_the_setting(double strength, double perStrength, int expected)
        {
            Assert.Equal(expected, SkillAwards.BattleXp(strength, perStrength));
        }

        [Theory]
        [InlineData(45.1, 44.0, 11.0, 45.1)] // single-player: the game's total already holds the same men
        [InlineData(0, 44.0, 0, 44.0)] // co-op, fought by the players: only the recorded losses know
        [InlineData(0, 44.0, 11.0, 45.1)] // men who fled count a tenth
        [InlineData(10.0, 44.0, 0, 44.0)] // co-op, first simulated, then fought: never both added up
        [InlineData(0, 0, 0, 0)]
        [InlineData(double.NaN, 5.0, double.NaN, 5.0)]
        [InlineData(-3.0, -5.0, -1.0, 0)]
        public void Defeated_strength_is_the_games_total_or_the_recorded_losses(double counted, double lost, double routed, double expected)
        {
            Assert.Equal(expected, SkillAwards.DefeatedStrength(counted, lost, routed), 6);
        }

        [Fact]
        public void The_default_buys_a_few_levels_in_a_mid_level_skill_for_an_ordinary_battle()
        {
            // About 50 ordinary troops beaten: 40 killed or wounded at about 1.1 strength, 10 fled at a tenth of it.
            var strength = 40 * 1.1 + 10 * 0.11;
            var xp = SkillAwards.BattleXp(strength, 400);
            var slots = new List<SkillSlot> { Slot("onehanded", 100, 0), Slot("riding", 30, xp) };
            var levels = SkillPool.Raise(slots, 0, 100, Req, 2332);
            Assert.InRange(levels, 2, 5);
        }

        [Theory]
        [InlineData(-1, 0)]
        [InlineData(0, 0)]
        [InlineData(6000, 6000)]
        [InlineData(int.MaxValue, SkillAwards.MaxAward)]
        public void Flat_awards_are_clamped(int configured, int expected)
        {
            Assert.Equal(expected, SkillAwards.Flat(configured));
        }

        [Fact]
        public void Spreading_follows_the_levels_and_adds_up_exactly()
        {
            var slots = new[] { Slot("a", 10, 0), Slot("b", 20, 0), Slot("c", 30, 0) };
            Assert.Equal(new long[] { 100, 200, 300 }, SkillAwards.SpreadByLevel(slots, 600));
            var odd = SkillAwards.SpreadByLevel(slots, 1001);
            Assert.Equal(1001, odd.Sum());
            Assert.Equal(new long[] { 167, 334, 500 }, odd); // 166.83, 333.67, 500.5: the two largest remainders round up
        }

        [Fact]
        public void Skills_at_level_zero_get_nothing_unless_all_are_zero()
        {
            var some = new[] { Slot("a", 0, 0), Slot("b", 5, 0) };
            Assert.Equal(new long[] { 0, 1000 }, SkillAwards.SpreadByLevel(some, 1000));
            var none = new[] { Slot("a", 0, 0), Slot("b", 0, 0), Slot("c", 0, 0) };
            Assert.Equal(new long[] { 4, 3, 3 }, SkillAwards.SpreadByLevel(none, 10));
            Assert.Equal(new long[0], SkillAwards.SpreadByLevel(new SkillSlot[0], 10));
            Assert.Equal(new long[] { 0, 0 }, SkillAwards.SpreadByLevel(some, 0));
            Assert.Equal(new long[] { 0, 0 }, SkillAwards.SpreadByLevel(some, -5));
        }

        [Fact]
        public void Depositing_grows_the_pool_by_exactly_the_award()
        {
            var slots = new List<SkillSlot> { Slot("a", 40, 123), Slot("b", 80, 0), Slot("c", 5, 7) };
            var before = SkillPool.Total(slots, Req);
            var levels = slots.Select(s => s.Level).ToArray();
            Assert.Equal(25000, SkillAwards.Deposit(slots, 25000, Req));
            Assert.Equal(before + 25000, SkillPool.Total(slots, Req), 3);
            Assert.Equal(levels, slots.Select(s => s.Level).ToArray()); // nothing levels by itself
        }

        [Fact]
        public void A_deficit_is_forgiven_so_the_award_shows_in_full()
        {
            var slots = new List<SkillSlot> { new SkillSlot("a", 50, 0), Slot("b", 50, 0) };
            Assert.Equal(0, SkillPool.Total(slots, Req), 6);
            Assert.Equal(1000, SkillAwards.Deposit(slots, 1000, Req));
            Assert.Equal(1000, SkillPool.Total(slots, Req), 3);
            Assert.Equal(Req(50) + 500, slots[0].Xp, 3);
        }

        [Fact]
        public void A_full_skill_passes_its_share_on_and_nothing_is_lost_while_there_is_room()
        {
            var full = new SkillSlot("a", 100, SkillAwards.MaxSlotXp - 10);
            var slots = new List<SkillSlot> { full, Slot("b", 100, 0) };
            Assert.Equal(5000, SkillAwards.Deposit(slots, 5000, Req));
            Assert.Equal(SkillAwards.MaxSlotXp, slots[0].Xp, 3);
            Assert.Equal(Req(100) + 4990, slots[1].Xp, 3);
        }

        [Fact]
        public void Only_what_fits_nowhere_is_dropped()
        {
            var slots = new List<SkillSlot> { new SkillSlot("a", 1, SkillAwards.MaxSlotXp - 3), new SkillSlot("b", 1, SkillAwards.MaxSlotXp) };
            Assert.Equal(3, SkillAwards.Deposit(slots, 100, Req));
            Assert.True(slots.All(s => s.Xp <= SkillAwards.MaxSlotXp));
        }

        [Fact]
        public void Nothing_happens_for_nothing()
        {
            var slots = new List<SkillSlot> { Slot("a", 10, 5) };
            Assert.Equal(0, SkillAwards.Deposit(slots, 0, Req));
            Assert.Equal(0, SkillAwards.Deposit(slots, -10, Req));
            Assert.Equal(0, SkillAwards.Deposit(new List<SkillSlot>(), 10, Req));
            Assert.Equal(Req(10) + 5, slots[0].Xp, 6);
        }

        [Fact]
        public void Deposits_are_deterministic()
        {
            List<SkillSlot> Make() => new List<SkillSlot> { Slot("a", 33, 1), Slot("b", 17, 2), Slot("c", 71, 3), Slot("d", 0, 0) };
            var x = Make();
            var y = Make();
            SkillAwards.Deposit(x, 98765, Req);
            SkillAwards.Deposit(y, 98765, Req);
            Assert.Equal(x.Select(s => s.Xp), y.Select(s => s.Xp));
        }

        [Fact]
        public void The_cap_level_fits_below_the_slot_limit()
        {
            Assert.True(Req(SkillXpCurve.HighestRepresentableLevel) < SkillAwards.MaxSlotXp);
            Assert.True(SkillAwards.MaxSlotXp < int.MaxValue);
        }
    }
}
