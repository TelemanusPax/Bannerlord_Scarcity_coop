using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Tactics;
using Xunit;

namespace ScarcityAndSteel.Tests.Tactics
{
    public class VeteranCohesionTests
    {
        // Radius 5: a veteran running at 5 m/s, 8 m ahead of the centre of its formation's soldiers around it.
        private const double Ahead = 8;
        private const double Run = 5;

        private static bool Slow(int alliesNear, double groupX, double groupY, double velocityX, double velocityY,
            bool fighting = false)
            => VeteranCohesion.ShouldSlow(alliesNear, 2, true, groupX, groupY, 0, 0, velocityX, velocityY, 5, fighting);

        [Fact]
        public void Alone_and_leading_the_others_around_it_is_slowed()
        {
            Assert.True(Slow(1, Ahead, 0, Run, 0));
            Assert.True(Slow(0, 0, -Ahead, 0, -Run));
            Assert.True(Slow(0, 6, 6, Run, 0)); // ahead along its movement by 6 m, off to the side too
        }

        [Fact]
        public void With_enough_allies_it_charges_at_full_speed()
        {
            Assert.False(Slow(2, Ahead, 0, Run, 0));
            Assert.False(Slow(6, Ahead, 0, Run, 0));
        }

        [Fact]
        public void Fighting_standing_level_with_or_behind_the_others_is_never_slowed()
        {
            Assert.False(Slow(0, Ahead, 0, Run, 0, true)); // an enemy within reach
            Assert.False(Slow(0, Ahead, 0, 0.2, 0)); // standing
            Assert.False(Slow(0, 2, 0, Run, 0)); // ahead by less than half the radius
            Assert.False(Slow(0, Ahead, 0, -Run, 0)); // running back to the others
            Assert.False(Slow(0, -Ahead, 0, Run, 0)); // behind them, catching up
            Assert.False(Slow(0, 0, 12, Run, 0)); // on the flank of the others, running level with them
        }

        [Fact]
        public void With_none_of_its_formation_around_the_formation_middle_decides()
        {
            // 8 m from the formation's middle, nobody of the formation within four radii.
            Assert.True(VeteranCohesion.ShouldSlow(0, 2, false, 0, 0, Ahead, 0, Run, 0, 5, false)); // moving away
            Assert.False(VeteranCohesion.ShouldSlow(0, 2, false, 0, 0, Ahead, 0, -Run, 0, 5, false)); // moving back
            Assert.False(VeteranCohesion.ShouldSlow(0, 2, false, 0, 0, 3, 0, Run, 0, 5, false)); // within the middle
        }

        [Fact]
        public void Isolated_means_fewer_allies_than_needed_within_twice_the_radius()
        {
            Assert.True(VeteranCohesion.IsIsolated(1, 2));
            Assert.False(VeteranCohesion.IsIsolated(2, 2));
            Assert.True(VeteranCohesion.IsIsolated(0, 0)); // at least one ally is always needed
        }

        [Fact]
        public void Small_formations_are_left_alone()
        {
            Assert.True(VeteranCohesion.FormationLargeEnough(4, 2));
            Assert.False(VeteranCohesion.FormationLargeEnough(3, 2));
            Assert.True(VeteranCohesion.FormationLargeEnough(3, 0)); // at least one ally is always needed
        }

        [Fact]
        public void Limit_holds_the_share_unless_the_game_is_already_slower()
        {
            float speed = -1f;
            var multiplier = false;
            VeteranCohesion.Limit(0.35, ref speed, ref multiplier); // no limit from the game (a charge)
            Assert.Equal(0.35f, speed, 6);
            Assert.True(multiplier);

            speed = 1f;
            multiplier = true;
            VeteranCohesion.Limit(0.35, ref speed, ref multiplier);
            Assert.Equal(0.35f, speed, 6);

            speed = 0.2f;
            multiplier = true;
            VeteranCohesion.Limit(0.35, ref speed, ref multiplier); // the game's own share is lower: kept
            Assert.Equal(0.2f, speed, 6);

            speed = 3f;
            multiplier = false;
            VeteranCohesion.Limit(0.35, ref speed, ref multiplier); // an absolute pace (walking formation): kept
            Assert.Equal(3f, speed, 6);
            Assert.False(multiplier);

            speed = -1f;
            multiplier = false;
            VeteranCohesion.Limit(1, ref speed, ref multiplier); // share 1: no change
            Assert.Equal(-1f, speed, 6);
            Assert.False(multiplier);
        }

        [Fact]
        public void Defaults_match_the_request()
        {
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.TacticsCohesion));
            Assert.Equal(4, defaults.GetInt(K.TacticsCohesionMinTier));
            Assert.Equal(5.0, defaults.Get(K.TacticsCohesionRadius), 9);
            Assert.Equal(2, defaults.GetInt(K.TacticsCohesionAllies));
            Assert.Equal(0.35, defaults.Get(K.TacticsCohesionSlowSpeed), 9);
        }

        [Fact]
        public void Coop_siege_options_default_on()
        {
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.CoopSiegeBreakIn));
            Assert.True(defaults.GetBool(K.CoopSiegeFreeBesiegers));
        }

        [Fact]
        public void Counting_around_skips_the_veteran_and_sorts_soldiers_by_distance()
        {
            // Radius 5: near within 5 m, isolated within 10 m, group within 20 m. The veteran is index 0 at the origin.
            var xs = new[] { 0f, 3f, 0f, 8f, 15f, 25f };
            var ys = new[] { 0f, 0f, 4f, 0f, 0f, 0f };
            var around = VeteranCohesion.CountAround(xs, ys, xs.Length, 0, 0f, 0f, 5f);
            Assert.Equal(2, around.Near);
            Assert.Equal(3, around.WithinIsolated);
            Assert.Equal(4, around.Group);
            Assert.Equal(26f, around.SumX, 3);
            Assert.Equal(4f, around.SumY, 3);
        }

        [Fact]
        public void Counting_around_reads_only_the_filled_part_of_the_arrays()
        {
            var xs = new[] { 1f, 2f, 0f, 0f };
            var ys = new[] { 0f, 0f, 0f, 0f };
            var around = VeteranCohesion.CountAround(xs, ys, 2, -1, 0f, 0f, 5f);
            Assert.Equal(2, around.Near);
            Assert.Equal(3f, around.SumX, 3);
        }
    }
}
