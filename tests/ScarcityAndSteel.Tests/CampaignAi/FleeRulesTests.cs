using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.CampaignAi;
using Xunit;
using Outlook = ScarcityAndSteel.Core.CampaignAi.FleeRules.Outlook;

namespace ScarcityAndSteel.Tests.CampaignAi
{
    /// <summary>Which way a lord runs from a player's army, and when he may go on with his journey.</summary>
    public class FleeRulesTests
    {
        private const double Own = 5.5;
        private const double Army = 4;
        private const double Reach = 0.5;
        private static readonly (double X, double Y) Origin = (0, 0);

        private static double Angle(int index) => FleeRules.Angles[index];

        /// <summary>A straight road from a lord <paramref name="distance"/> in front of the army, at that angle off "straight away".</summary>
        private static (double X, double Y)[] Road(double distance, double length, double angle)
            => new[] { (distance, 0.0), (distance + length * Math.Cos(angle * Math.PI / 180), length * Math.Sin(angle * Math.PI / 180)) };

        private static int Choose(double distance, double own, double army, Func<double, double> openGround, double? heading = null)
            => FleeRules.Choose(FleeRules.Angles.Select(a => openGround(a) < FleeRules.ShortestRun
                ? (Outlook?)null
                : FleeRules.Follow(Road(distance, openGround(a), a), own, Origin, army, Reach, FleeRules.HoursAhead, false)).ToList(), heading);

        [Theory]
        [InlineData(1, 5.5, 4)]
        [InlineData(8, 5.5, 4)]
        [InlineData(8, 4, 4)]
        [InlineData(8, 3.5, 4)]
        [InlineData(2, 3, 5)] // he is caught either way; straight away takes the army longest
        public void Open_ground_straight_away(double distance, double own, double army) => Assert.Equal(0, Angle(Choose(distance, own, army, _ => own * 3)));

        [Fact]
        public void No_direction_leads_towards_the_army() => Assert.All(FleeRules.Angles, a => Assert.InRange(a, -90, 90));

        [Fact]
        public void A_short_step_into_a_dead_end_is_worse_than_a_long_run_to_the_side()
        {
            // What the game did in the chase tests: 0.9 units straight away, again and again, until the army was there.
            Assert.Equal(90, Math.Abs(Angle(Choose(8, Own, Army, a => Math.Abs(a) < 90 ? 0.9 : 16))));
            // The sea two units behind him and on his left; open ground on his right.
            Assert.Equal(-60, Angle(Choose(5, Own, Army, a => a <= -60 ? 16 : 2)));
        }

        [Fact]
        public void He_keeps_to_the_side_he_already_runs_to()
        {
            Assert.Equal(60, Angle(Choose(5, Own, Army, a => Math.Abs(a) == 60 ? 16 : 1, 55)));
            Assert.Equal(-60, Angle(Choose(5, Own, Army, a => Math.Abs(a) == 60 ? 16 : 1, -55)));
            // Unless another way is clearly better.
            Assert.Equal(0, Angle(Choose(5, Own, Army, a => a == 60 ? 5 : 16, 60)));
        }

        [Fact]
        public void Cornered_there_is_no_way() => Assert.Equal(-1, Choose(5, Own, Army, _ => 0.4));

        [Fact]
        public void One_outlook_for_each_angle() => Assert.Throws<ArgumentException>(() => FleeRules.Choose(new Outlook?[2], null));

        [Fact]
        public void On_open_ground_the_other_directions_are_not_looked_at()
        {
            Outlook StraightAway(double length) => FleeRules.Follow(Road(8, length, 0), Own, Origin, Army, Reach, FleeRules.HoursAhead, false);
            Assert.True(FleeRules.IsOpen(StraightAway(16.5), 8, Own, Army));
            Assert.True(FleeRules.IsOpen(StraightAway(15), 8, Own, Army));
            Assert.False(FleeRules.IsOpen(StraightAway(12), 8, Own, Army));
            Assert.False(FleeRules.IsOpen(StraightAway(1), 8, Own, Army));
        }

        [Fact]
        public void What_comes_of_a_road()
        {
            // Straight away for three hours: 8 + 3 x 5.5 - 3 x 4.
            var open = FleeRules.Follow(Road(8, 30, 0), Own, Origin, Army, Reach, 3, false);
            Assert.False(open.Caught);
            Assert.Equal(8, open.Closest, 6);
            Assert.InRange(open.AtEnd, 12.0, 12.5);

            // A road that ends after an hour: the army needs (8 + 5.5 - 0.5) / 4 hours to the place where he waits.
            var end = FleeRules.Follow(Road(8, 5.5, 0), Own, Origin, Army, Reach, 5, false);
            Assert.True(end.Caught);
            Assert.Equal(13 / 4.0, end.Hours, 6);

            // The same road to a town's gate.
            Assert.False(FleeRules.Follow(Road(8, 5.5, 0), Own, Origin, Army, Reach, 5, true).Caught);

            // An army that stands still never comes.
            Assert.False(FleeRules.Follow(Road(8, 5.5, 0), Own, Origin, 0, Reach, 5, false).Caught);
            // One that is there already has him.
            Assert.Equal(0, FleeRules.Follow(Road(0.4, 5.5, 0), Own, Origin, Army, Reach, 5, false).Hours);
        }

        private static int ChooseWayPast(double distance, double own, double army, Func<double, double> openGround, double? heading = null)
            => FleeRules.ChooseWayPast(FleeRules.WaysPast.Select(a => (Outlook?)FleeRules.Follow(Road(distance, openGround(a), a), own, Origin, army, Reach, FleeRules.HoursAhead, false)).ToList(),
                heading, distance);

        [Theory]
        [InlineData(3, true)] // the army has him there
        [InlineData(6, true)] // he would wait two hours and see it two units away
        [InlineData(12, false)] // far enough for now
        [InlineData(16.5, false)]
        public void A_short_dead_end_is_a_corner(double length, bool corner)
            => Assert.Equal(corner, FleeRules.IsCorner(FleeRules.Follow(Road(8, length, 0), Own, Origin, Army, Reach, FleeRules.HoursAhead, false), 8));

        [Fact]
        public void From_a_corner_a_faster_party_slips_past_the_army()
        {
            Assert.Equal(120, Math.Abs(FleeRules.WaysPast[ChooseWayPast(8.5, 6, 4, _ => 18)]));
            // Only one side is open.
            Assert.Equal(-120, FleeRules.WaysPast[ChooseWayPast(8.5, 6, 4, a => a < 0 ? 18 : 2)]);
            // He goes on on the side he has chosen.
            Assert.Equal(-120, FleeRules.WaysPast[ChooseWayPast(8.5, 6, 4, _ => 18, -125)]);
        }

        [Theory]
        [InlineData(8.5, 4.2, 4, 18)] // hardly faster: the army cuts him off on either side
        [InlineData(1.2, 6, 4, 18)] // it is upon him
        [InlineData(8.5, 6, 4, 5)] // the ways past are dead ends too
        public void Otherwise_he_stays_in_the_corner(double distance, double own, double army, double length)
            => Assert.Equal(-1, ChooseWayPast(distance, own, army, _ => length));

        [Fact]
        public void One_outlook_for_each_way_past() => Assert.Throws<ArgumentException>(() => FleeRules.ChooseWayPast(new Outlook?[2], null, 8));

        private static readonly (double, double)[] StraightAway = { (9, 0), (25, 0) };
        private static readonly (double, double)[] PastTheArmy = { (9, 0), (5, 1), (-8, 2) };
        private static readonly (double, double)[] RoundTheMountain = { (9, 0), (4, 8), (-10, 12) };

        [Fact]
        public void A_refuge_behind_him_is_safe_even_from_an_army_as_fast() => Assert.True(FleeRules.ReachesRefuge(StraightAway, 5, Origin, 5, 0.5));

        [Fact]
        public void A_faster_army_catches_him_on_a_long_road_but_not_on_a_short_one()
        {
            Assert.False(FleeRules.ReachesRefuge(new[] { (4.0, 0.0), (40.0, 0.0) }, 4, Origin, 5, 0.5));
            Assert.True(FleeRules.ReachesRefuge(new[] { (4.0, 0.0), (8.0, 0.0) }, 4, Origin, 5, 0.5));
        }

        [Theory]
        [InlineData(6, 4)]
        [InlineData(5, 5)]
        [InlineData(20, 4)]
        public void A_refuge_beyond_the_army_is_none(double own, double army) => Assert.False(FleeRules.ReachesRefuge(PastTheArmy, own, (0, 1.5), army, 1));

        [Fact]
        public void A_refuge_round_the_army_is_for_a_much_faster_party_only()
        {
            Assert.False(FleeRules.ReachesRefuge(RoundTheMountain, 5, Origin, 5, 0.5));
            Assert.False(FleeRules.ReachesRefuge(RoundTheMountain, 6, Origin, 4, 0.5));
            Assert.True(FleeRules.ReachesRefuge(RoundTheMountain, 12, Origin, 3, 0.5));
        }

        [Fact]
        public void An_army_that_stands_still_blocks_only_what_it_reaches()
        {
            Assert.True(FleeRules.ReachesRefuge(RoundTheMountain, 5, Origin, 0, 1.5));
            Assert.False(FleeRules.ReachesRefuge(PastTheArmy, 5, (0, 1.5), 0, 1.5));
        }

        [Fact]
        public void Without_a_road_or_legs_there_is_no_way()
        {
            Assert.False(FleeRules.ReachesRefuge(null, 5, Origin, 5, 0.5));
            Assert.False(FleeRules.ReachesRefuge(new[] { (9.0, 0.0) }, 5, Origin, 5, 0.5));
            Assert.False(FleeRules.ReachesRefuge(StraightAway, 0, Origin, 5, 0.5));
            Assert.False(FleeRules.CanTravelOn(null, 5, Origin, 5, 0.5, true));
            Assert.False(FleeRules.CanSlipPast(null, 9, Origin, 3, 0.5));
        }

        [Fact]
        public void A_journey_goes_on_while_the_army_cannot_cut_it_off()
        {
            // Away from the army, or well to the side of a distant one.
            Assert.True(FleeRules.CanTravelOn(Road(8, 30, 30), Own, Origin, Army, Reach, false));
            Assert.True(FleeRules.CanTravelOn(Road(8, 30, 60), Own, Origin, 3, Reach, false));
            // Across its front, or a place in the field he would wait at.
            Assert.False(FleeRules.CanTravelOn(Road(8, 30, 120), Own, Origin, Army, Reach, false));
            Assert.False(FleeRules.CanTravelOn(Road(8, 3, 0), Own, Origin, Army, Reach, false));
            // A town three units on is another matter: he goes in.
            Assert.True(FleeRules.CanTravelOn(Road(8, 3, 0), Own, Origin, Army, Reach, true));
        }

        [Theory]
        [InlineData(8, 9, 3, 5, 120, true)] // a handful of riders and a slow army
        [InlineData(8, 5.5, 4, 5, 120, false)] // faster, but not by enough
        [InlineData(8, 9, 3, 0.3, 120, false)] // a short step says nothing about where it leads
        [InlineData(3.5, 9, 3, 5, 150, false)] // too near
        [InlineData(8, 9, 0, 5, 120, true)]
        public void Only_a_much_faster_party_slips_past_an_army(double distance, double own, double army, double step, double angle, bool can)
            => Assert.Equal(can, FleeRules.CanSlipPast(Road(distance, step, angle), own, Origin, army, Reach));

        [Theory]
        [InlineData(1.1)]
        [InlineData(1.3)]
        public void Chased_for_a_day_on_open_ground_a_faster_party_is_never_caught(double pace)
        {
            var lord = (X: 8.0, Y: 0.0);
            var army = (X: 0.0, Y: 0.0);
            for (var step = 0; step < 200; step++)
            {
                var away = Math.Atan2(lord.Y - army.Y, lord.X - army.X);
                var distance = Math.Sqrt((lord.X - army.X) * (lord.X - army.X) + (lord.Y - army.Y) * (lord.Y - army.Y));
                Assert.True(distance > 5, "caught up after " + step + " decisions");
                var outlooks = FleeRules.Angles.Select(a =>
                {
                    var direction = away + a * Math.PI / 180;
                    var road = new List<(double, double)> { lord, (lord.X + 3 * Army * pace * Math.Cos(direction), lord.Y + 3 * Army * pace * Math.Sin(direction)) };
                    return (Outlook?)FleeRules.Follow(road, Army * pace, army, Army, Reach, FleeRules.HoursAhead, false);
                }).ToList();
                var way = away + Angle(FleeRules.Choose(outlooks, null)) * Math.PI / 180;
                lord = (lord.X + 0.13 * Army * pace * Math.Cos(way), lord.Y + 0.13 * Army * pace * Math.Sin(way));
                army = (army.X + 0.13 * Army * Math.Cos(away), army.Y + 0.13 * Army * Math.Sin(away));
            }
        }
    }
}
