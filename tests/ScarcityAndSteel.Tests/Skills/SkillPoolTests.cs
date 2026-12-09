using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Skills;
using Xunit;

namespace ScarcityAndSteel.Tests.Skills
{
    public class SkillPoolTests
    {
        private const int Max = 2332;

        private static double Req(int level) => SkillXpCurve.XpRequired(level, false);

        private static SkillSlot Slot(string id, int level, double extra) => new SkillSlot(id, level, Req(level) + extra);

        private static double TotalXp(IEnumerable<SkillSlot> slots) => slots.Sum(s => s.Xp);

        [Fact]
        public void Pool_is_the_sum_of_xp_above_each_current_level()
        {
            var slots = new[] { Slot("riding", 50, 400), Slot("trade", 20, 0), Slot("twohanded", 30, 150) };
            Assert.Equal(550, SkillPool.Total(slots, Req), 6);
        }

        [Fact]
        public void A_deficit_is_not_counted_as_negative_pool()
        {
            var slots = new[] { new SkillSlot("a", 50, Req(50) - 500), Slot("b", 10, 100) };
            Assert.Equal(100, SkillPool.Total(slots, Req), 6);
        }

        [Fact]
        public void Riding_and_two_handed_xp_can_buy_trade()
        {
            var step = Req(21) - Req(20);
            var slots = new List<SkillSlot> { Slot("riding", 50, step * 0.7), Slot("trade", 20, 0), Slot("twohanded", 30, step * 0.6) };
            var before = TotalXp(slots);
            var pool = SkillPool.Total(slots, Req);

            Assert.Equal(1, SkillPool.Raise(slots, 1, 1, Req, Max));

            Assert.Equal(21, slots[1].Level);
            Assert.Equal(Req(21), slots[1].Xp, 6);
            Assert.Equal(before, TotalXp(slots), 6); // XP is moved, never created or destroyed
            Assert.Equal(pool - step, SkillPool.Total(slots, Req), 6);
            // Largest excess (riding) paid first, then two-handed.
            Assert.Equal(Req(50), slots[0].Xp, 6);
            Assert.Equal(Req(30) + step * 0.3, slots[2].Xp, 6);
        }

        [Fact]
        public void Own_excess_is_used_before_other_skills()
        {
            var step = Req(41) - Req(40);
            var slots = new List<SkillSlot> { Slot("bow", 40, step + 5), Slot("trade", 10, 1000) };
            Assert.Equal(1, SkillPool.Raise(slots, 0, 1, Req, Max));
            Assert.Equal(41, slots[0].Level);
            Assert.Equal(Req(40) + step + 5, slots[0].Xp, 6); // nothing moved, the level just caught up with its XP
            Assert.Equal(Req(10) + 1000, slots[1].Xp, 6);
        }

        [Fact]
        public void Raise_stops_when_the_pool_runs_dry_and_leaves_skills_untouched()
        {
            var slots = new List<SkillSlot> { Slot("a", 100, 10), Slot("b", 100, 10) };
            var copy = slots.Select(s => s.Clone()).ToList();
            Assert.False(SkillPool.CanRaise(slots, 0, Req, Max));
            Assert.Equal(0, SkillPool.Raise(slots, 0, 3, Req, Max));
            for (var i = 0; i < slots.Count; i++)
            {
                Assert.Equal(copy[i].Level, slots[i].Level);
                Assert.Equal(copy[i].Xp, slots[i].Xp, 9);
            }
        }

        [Fact]
        public void Multi_level_raise_pays_each_step()
        {
            var cost = Req(15) - Req(10);
            var slots = new List<SkillSlot> { Slot("a", 10, 0), Slot("b", 200, cost + 1) };
            Assert.Equal(5, SkillPool.Raise(slots, 0, 5, Req, Max));
            Assert.Equal(15, slots[0].Level);
            Assert.Equal(1, SkillPool.Total(slots, Req), 6);
        }

        [Fact]
        public void A_deficit_is_forgiven_not_charged()
        {
            var slots = new List<SkillSlot> { new SkillSlot("a", 50, 0), Slot("b", 10, Req(51) - Req(50)) };
            Assert.Equal(1, SkillPool.Raise(slots, 0, 1, Req, Max));
            Assert.Equal(51, slots[0].Level);
            Assert.Equal(Req(51), slots[0].Xp, 6);
            Assert.Equal(0, SkillPool.Total(slots, Req), 6);
        }

        [Fact]
        public void Max_level_is_respected()
        {
            var slots = new List<SkillSlot> { Slot("a", 300, 0), Slot("b", 10, 1e9) };
            Assert.Equal(2, SkillPool.Raise(slots, 0, 10, Req, 302));
            Assert.Equal(302, slots[0].Level);
            Assert.False(SkillPool.CanRaise(slots, 0, Req, 302));
        }

        [Fact]
        public void Best_skills_mode_feeds_the_three_highest_skills_lowest_first()
        {
            var slots = new List<SkillSlot>
            {
                Slot("trade", 10, 400000), // all the XP was earned here, but it is not among the best skills
                Slot("onehanded", 60, 0),
                Slot("riding", 50, 0),
                Slot("athletics", 40, 0),
                Slot("bow", 39, 0)
            };
            var raised = SkillPool.AutoInvest(slots, Req, Max, AutoInvestMode.BestSkills);
            Assert.True(raised > 0);
            Assert.Equal(10, slots[0].Level); // only paid
            Assert.Equal(39, slots[4].Level); // fourth best: nothing
            Assert.True(slots[3].Level > 40); // the lowest of the three got levels first
            var nextTarget = SkillPool.PickBestSkillsTarget(slots, Max, SkillPool.BestSkillsCount);
            Assert.Contains(nextTarget, new[] { 1, 2, 3 });
            Assert.False(SkillPool.CanRaise(slots, nextTarget, Req, Max)); // stopped because the next pick is unaffordable
        }

        [Fact]
        public void Best_skills_ties_go_to_the_catalogue_order_and_capped_skills_drop_out()
        {
            var slots = new List<SkillSlot> { Slot("a", 30, 0), Slot("b", 50, 0), Slot("c", 30, 0), Slot("d", 30, 0) };
            // Best three: b (50), then a and c (30, lower indexes first); the lowest of them: a.
            Assert.Equal(0, SkillPool.PickBestSkillsTarget(slots, Max, 3));
            // b at the cap: the best three below the cap are a, c, d.
            Assert.Equal(0, SkillPool.PickBestSkillsTarget(slots, 50, 3));
            Assert.Equal(-1, SkillPool.PickBestSkillsTarget(slots, 30, 3));
            Assert.Equal(1, SkillPool.PickBestSkillsTarget(slots, Max, 1));
        }

        [Fact]
        public void Earning_skill_mode_never_moves_xp()
        {
            var slots = new List<SkillSlot> { Slot("onehanded", 20, Req(22) - Req(20)), Slot("trade", 20, 10) };
            var before = slots.Select(s => s.Xp).ToArray();
            Assert.Equal(2, SkillPool.AutoInvest(slots, Req, Max, AutoInvestMode.EarningSkill));
            Assert.Equal(22, slots[0].Level);
            Assert.Equal(20, slots[1].Level);
            Assert.Equal(before, slots.Select(s => s.Xp).ToArray());
        }

        [Fact]
        public void Earning_skill_is_the_default_mode()
        {
            Assert.Equal(0, (int)AutoInvestMode.EarningSkill);
            Assert.Equal(AutoInvestMode.EarningSkill, default(AutoInvestMode));
        }

        [Theory]
        [InlineData(AutoInvestMode.EarningSkill)]
        [InlineData(AutoInvestMode.BestSkills)]
        public void Auto_invest_is_deterministic(AutoInvestMode mode)
        {
            List<SkillSlot> Make() => new List<SkillSlot> { Slot("a", 5, 50000), Slot("b", 7, 1234), Slot("c", 1, 99) };
            var x = Make();
            var y = Make();
            SkillPool.AutoInvest(x, Req, Max, mode);
            SkillPool.AutoInvest(y, Req, Max, mode);
            Assert.Equal(x.Select(s => s.Level), y.Select(s => s.Level));
            Assert.Equal(x.Select(s => s.Xp), y.Select(s => s.Xp));
        }

        [Fact]
        public void Cost_to_reach_a_level_matches_what_raising_moves()
        {
            var slots = new List<SkillSlot> { Slot("a", 40, 100), Slot("b", 200, 1e7) };
            var before = TotalXp(slots);
            var cost = SkillPool.CostToReach(slots[0], 45, Req);
            Assert.Equal(Req(45) - (Req(40) + 100), cost, 6);
            Assert.True(SkillPool.CanReach(slots, 0, 45, Req, Max));
            var poolBefore = SkillPool.Total(slots, Req);

            Assert.Equal(5, SkillPool.Raise(slots, 0, 5, Req, Max));
            Assert.Equal(before, TotalXp(slots), 3);
            Assert.Equal(poolBefore - 100 - cost, SkillPool.Total(slots, Req), 3);
            Assert.Equal(0, SkillPool.CostToReach(slots[0], 45, Req));
            Assert.Equal(0, SkillPool.CostToReach(slots[0], 10, Req));
        }

        [Fact]
        public void Can_reach_needs_the_whole_amount_and_respects_the_cap()
        {
            var cost = Req(20) - Req(10);
            var slots = new List<SkillSlot> { Slot("a", 10, 0), Slot("b", 100, cost - 1) };
            Assert.True(SkillPool.CanReach(slots, 0, 19, Req, Max));
            Assert.False(SkillPool.CanReach(slots, 0, 20, Req, Max));
            Assert.False(SkillPool.CanReach(slots, 0, 10, Req, Max)); // not above the current level
            Assert.False(SkillPool.CanReach(slots, 0, 15, Req, 14)); // above the cap
            Assert.True(SkillPool.CanRaise(slots, 0, Req, Max));
        }

        [Fact]
        public void Cost_of_next_level_counts_own_excess()
        {
            var step = Req(31) - Req(30);
            Assert.Equal(step - 40, SkillPool.CostOfNextLevel(Slot("a", 30, 40), Req), 6);
            Assert.Equal(0, SkillPool.CostOfNextLevel(Slot("a", 30, step + 1), Req), 6);
            Assert.Equal(step, SkillPool.StepOfNextLevel(Slot("a", 30, 40), Req), 6);
        }
    }
}
