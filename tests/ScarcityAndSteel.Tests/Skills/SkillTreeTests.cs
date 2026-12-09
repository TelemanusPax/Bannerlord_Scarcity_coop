using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Skills;
using Xunit;

namespace ScarcityAndSteel.Tests.Skills
{
    public class SkillTreeTests
    {
        /// <summary>Shaped like a v1.5.7 skill: pairs of alternatives every 25 levels from 25 to 275.</summary>
        private static IReadOnlyList<PerkTier> VanillaLike()
        {
            var perks = new List<PerkInfo>();
            for (var tier = 1; tier <= 11; tier++)
            {
                perks.Add(new PerkInfo("p" + tier + "a", tier * 25, "p" + tier + "b"));
                perks.Add(new PerkInfo("p" + tier + "b", tier * 25, "p" + tier + "a"));
            }

            return SkillTree.BuildTiers(perks);
        }

        [Fact]
        public void Tiers_group_perks_by_required_value_in_ascending_order()
        {
            var tiers = SkillTree.BuildTiers(new[]
            {
                new PerkInfo("late", 100, null), new PerkInfo("x1", 25, "x2"), new PerkInfo("y1", 50, "y2"), new PerkInfo("x2", 25, "x1"),
                new PerkInfo("y2", 50, "y1")
            });
            Assert.Equal(new[] { 25, 50, 100 }, tiers.Select(t => t.Required));
            Assert.Equal(new[] { "x1", "x2" }, tiers[0].Perks.Select(p => p.Id));
            Assert.Equal(new[] { "y1", "y2" }, tiers[1].Perks.Select(p => p.Id));
            Assert.Equal(new[] { "late" }, tiers[2].Perks.Select(p => p.Id));
        }

        [Fact]
        public void Alternatives_end_up_side_by_side()
        {
            var tiers = SkillTree.BuildTiers(new[]
            {
                new PerkInfo("a", 25, "b"), new PerkInfo("c", 25, "d"), new PerkInfo("b", 25, "a"), new PerkInfo("d", 25, "c")
            });
            Assert.Equal(new[] { "a", "b", "c", "d" }, tiers.Single().Perks.Select(p => p.Id));
        }

        [Fact]
        public void Repeated_and_empty_ids_are_left_out()
        {
            var tiers = SkillTree.BuildTiers(new[]
            {
                new PerkInfo("a", 25, "b"), new PerkInfo("a", 50, null), new PerkInfo("", 25, null), null, new PerkInfo("b", 25, "a")
            });
            Assert.Single(tiers);
            Assert.Equal(new[] { "a", "b" }, tiers[0].Perks.Select(p => p.Id));
            Assert.Empty(SkillTree.BuildTiers(null));
        }

        [Fact]
        public void An_empty_alternative_means_a_single_perk()
        {
            Assert.Null(new PerkInfo("a", 25, "").AlternativeId);
            Assert.Null(new PerkInfo("a", 25).AlternativeId);
        }

        [Fact]
        public void Finding_perks_and_tiers()
        {
            var tiers = VanillaLike();
            Assert.Equal(11, tiers.Count);
            Assert.Equal(0, SkillTree.TierOf(tiers, "p1b"));
            Assert.Equal(10, SkillTree.TierOf(tiers, "p11a"));
            Assert.Equal(-1, SkillTree.TierOf(tiers, "nope"));
            Assert.Equal(-1, SkillTree.TierOf(tiers, null));
            Assert.Equal(-1, SkillTree.TierOf(null, "p1a"));
            Assert.Equal(75, SkillTree.Find(tiers, "p3a").Required);
            Assert.Null(SkillTree.Find(tiers, "P3A")); // ids match exactly
        }

        [Fact]
        public void States_follow_the_vanilla_rules()
        {
            var tiers = VanillaLike();
            var picked = new HashSet<string> { "p1a" };
            PerkState State(string id, int level) => SkillTree.StateOf(tiers, SkillTree.TierOf(tiers, id), SkillTree.Find(tiers, id), level, picked.Contains);

            Assert.Equal(PerkState.Picked, State("p1a", 80));
            Assert.Equal(PerkState.OtherChosen, State("p1b", 80));
            Assert.Equal(PerkState.Available, State("p2a", 80));
            Assert.Equal(PerkState.Available, State("p2b", 80));
            Assert.Equal(PerkState.NeedsEarlierPick, State("p3a", 80)); // tier 50 has no pick yet
            Assert.Equal(PerkState.Locked, State("p4a", 80));
            Assert.Equal(PerkState.Locked, State("p2a", 49));

            // A picked perk stays picked even if the skill fell below it, and the other one stays taken.
            Assert.Equal(PerkState.Picked, State("p1a", 0));
            Assert.Equal(PerkState.OtherChosen, State("p1b", 0));
        }

        [Fact]
        public void The_first_tier_needs_no_earlier_pick()
        {
            var tiers = VanillaLike();
            Assert.Equal(PerkState.Available, SkillTree.StateOf(tiers, 0, tiers[0].Perks[0], 25, _ => false));
            Assert.Equal(PerkState.Locked, SkillTree.StateOf(tiers, 0, tiers[0].Perks[0], 24, _ => false));
        }

        [Fact]
        public void Checking_a_pick_names_the_reason()
        {
            var tiers = VanillaLike();
            var picked = new HashSet<string> { "p1a" };
            Assert.Equal(PerkPickProblem.None, SkillTree.CheckPick(tiers, "p2b", 50, picked.Contains));
            Assert.Equal(PerkPickProblem.AlreadyPicked, SkillTree.CheckPick(tiers, "p1a", 50, picked.Contains));
            Assert.Equal(PerkPickProblem.OtherChosen, SkillTree.CheckPick(tiers, "p1b", 50, picked.Contains));
            Assert.Equal(PerkPickProblem.SkillTooLow, SkillTree.CheckPick(tiers, "p2b", 49, picked.Contains));
            Assert.Equal(PerkPickProblem.EarlierTierFirst, SkillTree.CheckPick(tiers, "p3a", 300, picked.Contains));
            Assert.Equal(PerkPickProblem.UnknownPerk, SkillTree.CheckPick(tiers, "zzz", 300, picked.Contains));
            Assert.Equal(PerkPickProblem.UnknownPerk, SkillTree.CheckPick(tiers, "p2b", 300, null));
            Assert.Equal(PerkPickProblem.UnknownPerk, SkillTree.CheckPick(null, "p2b", 300, picked.Contains));
        }

        [Fact]
        public void Single_perks_have_no_other_choice()
        {
            var tiers = SkillTree.BuildTiers(new[] { new PerkInfo("solo", 25) });
            Assert.Equal(PerkPickProblem.None, SkillTree.CheckPick(tiers, "solo", 25, _ => false));
            Assert.Equal(PerkState.Picked, SkillTree.StateOf(tiers, 0, tiers[0].Perks[0], 25, id => id == "solo"));
        }

        [Fact]
        public void Picks_waiting_counts_tiers_not_perks()
        {
            var tiers = VanillaLike();
            Assert.Equal(1, SkillTree.PicksWaiting(tiers, 80, _ => false)); // only tier 25: the others need it first
            var picked = new HashSet<string> { "p1a" };
            Assert.Equal(1, SkillTree.PicksWaiting(tiers, 80, picked.Contains)); // tier 50
            picked.Add("p2b");
            picked.Add("p3a");
            Assert.Equal(0, SkillTree.PicksWaiting(tiers, 80, picked.Contains));
            Assert.Equal(1, SkillTree.PicksWaiting(tiers, 100, picked.Contains));
            Assert.Equal(0, SkillTree.PicksWaiting(null, 100, picked.Contains));
        }

        [Theory]
        [InlineData(0, 25, 50, 0.0)]
        [InlineData(25, 25, 50, 0.0)]
        [InlineData(30, 25, 50, 0.2)]
        [InlineData(50, 25, 50, 1.0)]
        [InlineData(900, 25, 50, 1.0)]
        [InlineData(10, 0, 25, 0.4)]
        [InlineData(50, 50, 50, 1.0)]
        [InlineData(49, 50, 50, 0.0)]
        public void Fill_is_the_share_of_the_path_covered(int level, int from, int to, double expected)
        {
            Assert.Equal(expected, SkillTree.Fill(level, from, to), 9);
        }

        [Fact]
        public void Milestones_step_up_to_the_cap()
        {
            Assert.Equal(new[] { 500, 750, 1000, 1250, 1500, 1750, 2000, 2250, 2332 }, SkillTree.Milestones(275, 2332, 250));
            Assert.Equal(new[] { 500, 750, 1000 }, SkillTree.Milestones(250, 1000, 250));
            Assert.Equal(new[] { 300, 330 }, SkillTree.Milestones(275, 330, 100));
            Assert.Equal(new[] { 2332 }, SkillTree.Milestones(275, 2332, 0));
            Assert.Empty(SkillTree.Milestones(275, 275, 250));
            Assert.Empty(SkillTree.Milestones(300, 275, 250));
        }

        [Fact]
        public void Next_node_is_the_lowest_tier_or_milestone_above()
        {
            var tiers = VanillaLike();
            var milestones = SkillTree.Milestones(275, 2332, 250);
            Assert.Equal(25, SkillTree.NextNode(0, tiers, milestones, 2332));
            Assert.Equal(50, SkillTree.NextNode(25, tiers, milestones, 2332));
            Assert.Equal(275, SkillTree.NextNode(260, tiers, milestones, 2332));
            Assert.Equal(500, SkillTree.NextNode(275, tiers, milestones, 2332));
            Assert.Equal(2332, SkillTree.NextNode(2300, tiers, milestones, 2332));
            Assert.Equal(-1, SkillTree.NextNode(2332, tiers, milestones, 2332));
            Assert.Equal(300, SkillTree.NextNode(280, tiers, null, 300));
            Assert.Equal(60, SkillTree.NextNode(10, null, null, 60));
        }
    }
}
