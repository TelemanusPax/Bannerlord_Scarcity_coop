using ScarcityAndSteel.Core.CampaignAi;
using Xunit;

namespace ScarcityAndSteel.Tests.CampaignAi
{
    public class SelfPreservationTests
    {
        [Fact]
        public void A_fast_enemy_is_near_from_further_off_than_a_slow_one()
        {
            Assert.True(CautionRules.HoursToReach(30, 6) < CautionRules.HoursToReach(30, 3));
            Assert.Equal(CautionRules.HoursToReach(30, CautionRules.LeastSpeed), CautionRules.HoursToReach(30, 0));
        }

        [Fact]
        public void One_who_comes_counts_for_the_whole_warning_time_one_who_passes_for_a_part()
        {
            Assert.True(CautionRules.IsNear(4, true, 5));
            Assert.False(CautionRules.IsNear(4, false, 5));
            Assert.True(CautionRules.IsNear(2, false, 5));
            Assert.True(CautionRules.ComesAt(1, 0, 10, 3));
            Assert.False(CautionRules.ComesAt(1, 0, -10, 3));
        }

        [Theory]
        [InlineData(100, 100, false)]
        [InlineData(114, 100, false)]
        [InlineData(116, 100, true)]
        [InlineData(0, 0, false)]
        [InlineData(1, 0, true)]
        public void Outmatched_above_the_danger_ratio(double enemy, double own, bool expected)
            => Assert.Equal(expected, CautionRules.IsOutmatched(enemy, own, 1.15));

        [Fact]
        public void The_slower_lord_runs_earlier()
        {
            var faster = CautionRules.FlightDistance(9, 5, 7, 4);
            var even = CautionRules.FlightDistance(9, 5, 5, 4);
            var slower = CautionRules.FlightDistance(9, 6, 4, 4);
            Assert.Equal(9, faster, 6);
            Assert.True(even > faster);
            Assert.Equal(24, slower, 6);
        }

        [Fact]
        public void Lords_wait_further_off_from_a_faster_enemy_and_never_nearer_than_the_game()
        {
            Assert.Equal(12, CautionRules.WaitingDistance(2.4, 6, 2), 6);
            Assert.Equal(2.4, CautionRules.WaitingDistance(2.4, 6, 0), 6);
        }

        private static PointSet Places(params float[] xs)
        {
            var set = new PointSet();
            foreach (var x in xs) set.Add(x, 0, 1, 0, 1);
            return set;
        }

        [Fact]
        public void The_rally_point_is_the_nearest_fortress_out_of_the_enemys_reach()
        {
            // enemy at 0 with speed 5: 4 hours are 17.4 units
            Assert.Equal(1, CautionRules.RallyPoint(Places(5, 20, 60), _ => true, 0, 0, 0, 0, 5, 4));
            Assert.Equal(2, CautionRules.RallyPoint(Places(5, 20, 60), i => i != 1, 0, 0, 0, 0, 5, 4));
            Assert.Equal(1, CautionRules.RallyPoint(Places(5, 10), _ => true, 0, 0, 0, 0, 5, 4)); // none far enough: the furthest
            Assert.Equal(-1, CautionRules.RallyPoint(Places(5), _ => false, 0, 0, 0, 0, 5, 4));
        }

        [Fact]
        public void A_faster_enemy_moves_the_rally_point_back()
        {
            var places = Places(5, 20, 60);
            Assert.Equal(1, CautionRules.RallyPoint(places, _ => true, 0, 0, 0, 0, 5, 4));
            Assert.Equal(2, CautionRules.RallyPoint(places, _ => true, 0, 0, 0, 0, 8, 4));
        }

        [Fact]
        public void The_fewer_lords_a_realm_has_the_longer_the_odds_it_takes_for_a_friend()
        {
            Assert.Equal(0.6, CautionRules.RatioToHelp(2, 30, 0.6, 1), 6);
            Assert.Equal(0.8, CautionRules.RatioToHelp(16, 30, 0.6, 1), 6);
            Assert.Equal(1, CautionRules.RatioToHelp(50, 30, 0.6, 1), 6);

            // The same battle: two parties of a realm of two go in together, in a realm of fifty the second stays away.
            Assert.True(CautionRules.ShouldHelp(40, 30, 100, 80, CautionRules.RatioToHelp(2, 30, 0.6, 1)));
            Assert.False(CautionRules.ShouldHelp(40, 30, 100, 80, CautionRules.RatioToHelp(50, 30, 0.6, 1)));
        }

        [Fact]
        public void A_friend_with_a_handful_of_recruits_is_left_unless_the_battle_is_won_without_him()
        {
            Assert.False(CautionRules.ShouldHelp(2, 70, 100, 8, 0.6));
            Assert.True(CautionRules.ShouldHelp(2, 110, 100, 8, 0.6));
        }

        [Fact]
        public void Deep_garrisons_give_all_but_what_is_kept_others_only_what_the_game_does_not_want()
        {
            Assert.Equal(475, MusterRules.Surplus(600, 125, 400, true));
            Assert.Equal(200, MusterRules.Surplus(600, 125, 400, false));
            Assert.Equal(0, MusterRules.Surplus(100, 125, 0, true));
            Assert.True(MusterRules.IsSafe(100, 50, 0, 300));
            Assert.False(MusterRules.IsSafe(40, 50, 0, 300));
            Assert.False(MusterRules.IsSafe(100, 50, 100, 300));
        }

        [Fact]
        public void A_lord_takes_no_more_than_he_can_lead_and_feed()
        {
            Assert.Equal(600, MusterRules.Room(100, 1000, 70, int.MaxValue));
            Assert.Equal(200, MusterRules.Room(100, 1000, 70, 300));
            Assert.Equal(0, MusterRules.Room(800, 1000, 70, int.MaxValue));
        }

        [Fact]
        public void He_leaves_no_more_than_a_share_and_only_where_men_are_missing()
        {
            Assert.Equal(150, MusterRules.LeaveBehind(50, 400, 600, 100, 0.25));
            Assert.Equal(0, MusterRules.LeaveBehind(400, 400, 600, 100, 0.25));
            Assert.Equal(0, MusterRules.LeaveBehind(50, 400, 90, 100, 0.25));
        }

        [Fact]
        public void One_army_for_one_front_two_for_two_serious_ones()
        {
            Assert.Equal(1, MusterRules.ArmiesWanted(new double[0], 0, 0.5, 3));
            Assert.Equal(1, MusterRules.ArmiesWanted(new[] { 100d, 20 }, 2, 0.5, 3));
            Assert.Equal(2, MusterRules.ArmiesWanted(new[] { 100d, 60 }, 2, 0.5, 3));
            Assert.Equal(3, MusterRules.ArmiesWanted(new[] { 100d, 90, 80, 70 }, 4, 0.5, 3));
            Assert.Equal(16, MusterRules.LordsForArmies(20, 80));
        }

        [Fact]
        public void Troop_xp_grows_with_the_lord_and_shrinks_with_the_tier()
        {
            var plain = AiTroopXp.PerSoldier(20, 0, 0, 0, 1, 0.6, 1);
            Assert.Equal(20, plain, 6);
            Assert.Equal(44.2, AiTroopXp.PerSoldier(20, 100, 100, 3, 1, 0.6, 1), 6);
            Assert.Equal(20 * 0.36, AiTroopXp.PerSoldier(20, 0, 0, 0, 3, 0.6, 1), 6);
            Assert.Equal(30, AiTroopXp.PerSoldier(20, 0, 0, 0, 1, 0.6, 1.5), 6);
            Assert.Equal(200, AiTroopXp.ForStack(plain, 10));
            Assert.Equal(2, AiTroopXp.Difficulty(0, 2));
            Assert.Equal(0, AiTroopXp.Difficulty(1, 2));
        }

        [Fact]
        public void A_visit_to_leave_men_counts_an_overfull_party_as_full()
        {
            Assert.Equal(1f, MusterRules.VisitToLeave(1f, 3f));
            Assert.Equal(20f, MusterRules.VisitToLeave(20f, 0.8f));
            Assert.Equal(11f, MusterRules.VisitToLeave(51f, 3f), 4);
        }
    }
}
