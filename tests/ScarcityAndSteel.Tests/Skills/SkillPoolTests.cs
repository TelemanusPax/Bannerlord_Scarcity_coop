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

        private static SkillSlot Slot(string id, int level, double extra, int focus = 0) => new SkillSlot(id, level, Req(level) + extra, focus);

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
        public void Auto_invest_by_focus_favours_focused_skills_in_proportion()
        {
            var slots = new List<SkillSlot>
            {
                Slot("onehanded", 20, 200000, 0), // all the XP was earned here
                Slot("trade", 20, 0, 1),
                Slot("riding", 20, 0, 3)
            };
            var raised = SkillPool.AutoInvest(slots, Req, Max, AutoInvestMode.ByFocus);
            Assert.True(raised > 0);
            Assert.Equal(20, slots[0].Level); // no focus: it only paid
            Assert.True(slots[2].Level > slots[1].Level); // three times the focus, more levels
            var nextTarget = SkillPool.PickFocusTarget(slots, Max);
            Assert.False(SkillPool.CanRaise(slots, nextTarget, Req, Max)); // stopped because the next pick is unaffordable
        }

        [Fact]
        public void Auto_invest_without_focus_falls_back_to_the_earning_skill()
        {
            var slots = new List<SkillSlot> { Slot("onehanded", 20, Req(23) - Req(20) + 5), Slot("trade", 20, 10) };
            var raised = SkillPool.AutoInvest(slots, Req, Max, AutoInvestMode.ByFocus);
            Assert.Equal(3, raised);
            Assert.Equal(23, slots[0].Level);
            Assert.Equal(20, slots[1].Level);
            Assert.Equal(Req(20) + 10, slots[1].Xp, 6);
        }

        [Fact]
        public void Earning_skill_mode_never_moves_xp()
        {
            var slots = new List<SkillSlot> { Slot("onehanded", 20, Req(22) - Req(20)), Slot("trade", 20, 10, 5) };
            var before = slots.Select(s => s.Xp).ToArray();
            Assert.Equal(2, SkillPool.AutoInvest(slots, Req, Max, AutoInvestMode.EarningSkill));
            Assert.Equal(22, slots[0].Level);
            Assert.Equal(20, slots[1].Level);
            Assert.Equal(before, slots.Select(s => s.Xp).ToArray());
        }

        [Fact]
        public void Auto_invest_is_deterministic()
        {
            List<SkillSlot> Make() => new List<SkillSlot> { Slot("a", 5, 50000, 2), Slot("b", 7, 1234, 2), Slot("c", 1, 99, 1) };
            var x = Make();
            var y = Make();
            SkillPool.AutoInvest(x, Req, Max, AutoInvestMode.ByFocus);
            SkillPool.AutoInvest(y, Req, Max, AutoInvestMode.ByFocus);
            Assert.Equal(x.Select(s => s.Level), y.Select(s => s.Level));
            Assert.Equal(x.Select(s => s.Xp), y.Select(s => s.Xp));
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
