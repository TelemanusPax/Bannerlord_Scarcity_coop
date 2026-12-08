using System.Collections.Generic;
using ScarcityAndSteel.Core.Army;
using Xunit;

namespace ScarcityAndSteel.Tests.Army
{
    public class RecruitPreferenceTests
    {
        [Fact]
        public void Commanders_take_anything_when_well_below_strength_and_are_stricter_in_peace()
        {
            Assert.Equal(RecruitMode.Free, RecruitPreference.ModeFor(0.3, true, 0.5, 0.25));
            Assert.Equal(RecruitMode.Prefer, RecruitPreference.ModeFor(0.6, true, 0.5, 0.25));
            Assert.Equal(RecruitMode.Strict, RecruitPreference.ModeFor(0.3, false, 0.5, 0.25));
            Assert.Equal(RecruitMode.Free, RecruitPreference.ModeFor(0.2, false, 0.5, 0.25));
        }

        [Fact]
        public void Deficits_and_fit_follow_the_template()
        {
            var horde = ArmyTemplates.Find("khuzait_horde");
            var deficits = RecruitPreference.Deficits(horde.Shares, new double[] { 0, 0, 0, 10, 10 }, 1);
            Assert.Equal(new[] { 0, 0, 0, 4.2 - 10, 16.8 - 10 }, deficits, new Close());

            var g = VanillaLines.Graph();
            Assert.Equal(0.25, RecruitPreference.FitShare(deficits, g.RoleVector("khuzait_nomad")), 9);
            Assert.False(RecruitPreference.Fits(deficits, g.RoleVector("khuzait_nomad"), 0.5));
            Assert.True(RecruitPreference.Fits(deficits, g.RoleVector("khuzait_noble_son"), 0.5));

            // An empty party is short of everything its template has.
            var empty = RecruitPreference.Deficits(horde.Shares, new double[5], 1);
            Assert.Equal(1.0, RecruitPreference.FitShare(empty, g.RoleVector("khuzait_raider")), 9);
            Assert.Equal(0.0, RecruitPreference.FitShare(empty, g.RoleVector("khuzait_spearman")), 9);
        }

        [Fact]
        public void Upgrades_go_to_the_branch_that_fills_the_gap_when_it_is_clearly_better()
        {
            var deficits = new[] { 5, 0, 0, -2, 3.0 };
            var branches = new List<IReadOnlyList<double>>
            {
                new[] { 0, 0, 0, 0.5, 0.5 }, // horseman / raider line: 0.5
                new[] { 0.5, 0.5, 0, 0, 0 } // footman line: 2.5
            };
            Assert.Equal(1, RecruitPreference.BestBranch(deficits, branches, 0.5));
            Assert.Equal(-1, RecruitPreference.BestBranch(deficits, branches, 3));
            Assert.Equal(-1, RecruitPreference.BestBranch(deficits, branches.GetRange(0, 1), 0));
        }

        private sealed class Close : IEqualityComparer<double>
        {
            public bool Equals(double x, double y) => System.Math.Abs(x - y) < 1e-9;

            public int GetHashCode(double obj) => 0;
        }
    }
}
