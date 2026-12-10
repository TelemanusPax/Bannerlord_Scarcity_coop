using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Skills;
using Xunit;

namespace ScarcityAndSteel.Tests.Skills
{
    /// <summary>Taking both perks of a tier: the tree states, the host's check, the price and paying it from the pool.</summary>
    public class SecondPerkTests
    {
        private static double Req(int level) => SkillXpCurve.XpRequired(level, false);

        private static SkillSlot Slot(string id, int level, double extra) => new SkillSlot(id, level, Req(level) + extra);

        /// <summary>Tiers 25 (A or B), 50 (C or D) and a single perk at 75 (E).</summary>
        private static IReadOnlyList<PerkTier> Tiers() => SkillTree.BuildTiers(new[]
        {
            new PerkInfo("A", 25, "B"), new PerkInfo("B", 25, "A"), new PerkInfo("C", 50, "D"), new PerkInfo("D", 50, "C"),
            new PerkInfo("E", 75)
        });

        private static PerkInfo Perk(string id) => SkillTree.Find(Tiers(), id);

        // ---------------------------------------------------------------- states

        [Fact]
        public void The_other_perk_of_a_taken_pair_can_be_bought_when_second_perks_are_on()
        {
            var picked = new HashSet<string> { "A" };
            var tiers = Tiers();
            Assert.Equal(PerkState.SecondAvailable, SkillTree.StateOf(tiers, 0, Perk("B"), 30, picked.Contains, true));
            Assert.Equal(PerkState.OtherChosen, SkillTree.StateOf(tiers, 0, Perk("B"), 30, picked.Contains, false));
            Assert.Equal(PerkState.Picked, SkillTree.StateOf(tiers, 0, Perk("A"), 30, picked.Contains, true));
        }

        [Fact]
        public void Second_perks_change_no_other_state()
        {
            var picked = new HashSet<string> { "A" };
            var tiers = Tiers();
            Assert.Equal(PerkState.Available, SkillTree.StateOf(tiers, 1, Perk("C"), 60, picked.Contains, true));
            Assert.Equal(PerkState.Locked, SkillTree.StateOf(tiers, 1, Perk("C"), 40, picked.Contains, true));
            Assert.Equal(PerkState.NeedsEarlierPick, SkillTree.StateOf(tiers, 2, Perk("E"), 80, picked.Contains, true));
        }

        [Fact]
        public void A_skill_that_fell_below_the_tier_keeps_the_other_perk_closed()
        {
            var picked = new HashSet<string> { "A" };
            Assert.Equal(PerkState.OtherChosen, SkillTree.StateOf(Tiers(), 0, Perk("B"), 20, picked.Contains, true));
        }

        [Fact]
        public void Second_perks_are_not_counted_as_picks_waiting()
        {
            var picked = new HashSet<string> { "A", "C" };
            Assert.Equal(0, SkillTree.PicksWaiting(Tiers(), 60, picked.Contains));
            picked.Remove("C");
            Assert.Equal(1, SkillTree.PicksWaiting(Tiers(), 60, picked.Contains));
        }

        // ---------------------------------------------------------------- the host's check

        [Fact]
        public void A_second_pick_needs_the_partner_taken_and_the_skill_at_the_tier()
        {
            var picked = new HashSet<string>();
            var tiers = Tiers();
            Assert.Equal(PerkPickProblem.FirstPerkMissing, SkillTree.CheckSecondPick(tiers, "B", 30, picked.Contains));
            picked.Add("A");
            Assert.Equal(PerkPickProblem.None, SkillTree.CheckSecondPick(tiers, "B", 30, picked.Contains));
            Assert.Equal(PerkPickProblem.SkillTooLow, SkillTree.CheckSecondPick(tiers, "B", 24, picked.Contains));
            picked.Add("B");
            Assert.Equal(PerkPickProblem.AlreadyPicked, SkillTree.CheckSecondPick(tiers, "B", 30, picked.Contains));
            Assert.Equal(PerkPickProblem.AlreadyPicked, SkillTree.CheckSecondPick(tiers, "A", 30, picked.Contains));
        }

        [Fact]
        public void A_single_perk_has_no_second_pick_and_unknown_perks_are_unknown()
        {
            var picked = new HashSet<string> { "A", "C" };
            Assert.Equal(PerkPickProblem.FirstPerkMissing, SkillTree.CheckSecondPick(Tiers(), "E", 80, picked.Contains));
            Assert.Equal(PerkPickProblem.UnknownPerk, SkillTree.CheckSecondPick(Tiers(), "Z", 80, picked.Contains));
            Assert.Equal(PerkPickProblem.UnknownPerk, SkillTree.CheckSecondPick(null, "A", 80, picked.Contains));
            Assert.Equal(PerkPickProblem.UnknownPerk, SkillTree.CheckSecondPick(Tiers(), "A", 80, null));
        }

        [Fact]
        public void A_free_pick_is_still_refused_once_the_partner_is_taken()
        {
            var picked = new HashSet<string> { "A" };
            Assert.Equal(PerkPickProblem.OtherChosen, SkillTree.CheckPick(Tiers(), "B", 30, picked.Contains));
        }

        // ---------------------------------------------------------------- price

        [Theory]
        [InlineData(25, 10, 635)]
        [InlineData(275, 10, 385110)]
        [InlineData(25, 100, 6350)]
        [InlineData(50, 10, 3458)] // 34,575 XP to level 50, 3,457.5 rounds up
        [InlineData(25, 3, 191)] // 190.5 rounds up
        public void The_price_is_a_share_of_the_xp_to_the_tier(int required, int percent, long expected)
        {
            Assert.Equal(expected, SkillTree.SecondPerkCost(required, percent, Req));
        }

        [Fact]
        public void The_price_is_at_least_one_and_the_share_is_clamped()
        {
            Assert.Equal(1, SkillTree.SecondPerkCost(25, 0, Req));
            Assert.Equal(1, SkillTree.SecondPerkCost(0, 10, Req));
            Assert.Equal(1, SkillTree.SecondPerkCost(-5, 10, Req));
            Assert.Equal(6350, SkillTree.SecondPerkCost(25, 250, Req));
            Assert.Equal(1, SkillTree.SecondPerkCost(25, -10, Req));
            Assert.Throws<ArgumentNullException>(() => SkillTree.SecondPerkCost(25, 10, null));
        }

        [Fact]
        public void The_price_counts_from_level_zero_on_the_given_curve()
        {
            Assert.Equal(50, SkillTree.SecondPerkCost(10, 10, level => 100 + level * 50.0)); // (600 - 100) * 10%
        }

        // ---------------------------------------------------------------- paying from the pool

        [Fact]
        public void Spending_takes_the_preferred_skill_first_then_the_largest_excess()
        {
            var slots = new List<SkillSlot> { Slot("Riding", 30, 200), Slot("Trade", 10, 900), Slot("Bow", 5, 400) };
            Assert.True(SkillPool.Spend(slots, 0, 700, Req));
            Assert.Equal(0, SkillPool.Excess(slots[0], Req), 6);
            Assert.Equal(400, SkillPool.Excess(slots[1], Req), 6); // 900 - 500
            Assert.Equal(400, SkillPool.Excess(slots[2], Req), 6);
            Assert.Equal(new[] { 30, 10, 5 }, slots.Select(s => s.Level));
        }

        [Fact]
        public void Spending_drains_donors_evenly_and_never_below_their_level()
        {
            var slots = new List<SkillSlot> { Slot("Riding", 30, 0), Slot("Trade", 10, 300), Slot("Bow", 5, 300) };
            Assert.True(SkillPool.Spend(slots, 0, 600, Req));
            Assert.All(slots, s => Assert.True(s.Xp >= Req(s.Level) - 1e-6));
            Assert.Equal(0, SkillPool.Total(slots, Req), 6);
        }

        [Fact]
        public void Spending_more_than_the_pool_changes_nothing()
        {
            var slots = new List<SkillSlot> { Slot("Riding", 30, 100), Slot("Trade", 10, 100) };
            var before = slots.Select(s => s.Xp).ToArray();
            Assert.False(SkillPool.Spend(slots, 0, 200.5, Req));
            Assert.Equal(before, slots.Select(s => s.Xp).ToArray());
            Assert.True(SkillPool.Spend(slots, 1, 200, Req));
            Assert.Equal(0, SkillPool.Total(slots, Req), 6);
        }

        [Fact]
        public void Spending_nothing_or_without_a_preference_works()
        {
            var slots = new List<SkillSlot> { Slot("Riding", 30, 100), Slot("Trade", 10, 300) };
            Assert.True(SkillPool.Spend(slots, 0, 0, Req));
            Assert.Equal(400, SkillPool.Total(slots, Req), 6);
            Assert.True(SkillPool.Spend(slots, -1, 250, Req));
            Assert.Equal(100, SkillPool.Excess(slots[0], Req), 6); // the largest excess (Trade) pays first
            Assert.Equal(50, SkillPool.Excess(slots[1], Req), 6);
            Assert.False(SkillPool.Spend(slots, 0, double.NaN, Req));
            Assert.Throws<ArgumentNullException>(() => SkillPool.Spend(null, 0, 1, Req));
        }

        [Fact]
        public void A_skill_below_its_level_neither_pays_nor_is_charged()
        {
            var slots = new List<SkillSlot> { new SkillSlot("Riding", 30, Req(30) - 500), Slot("Trade", 10, 300) };
            Assert.True(SkillPool.Spend(slots, 0, 300, Req));
            Assert.Equal(Req(30) - 500, slots[0].Xp, 6);
            Assert.Equal(0, SkillPool.Excess(slots[1], Req), 6);
        }
    }
}
