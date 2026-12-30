using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Tactics;
using Xunit;
using Foe = ScarcityAndSteel.Core.Tactics.HorseArcherRules.Foe;

namespace ScarcityAndSteel.Tests.Tactics
{
    public class HorseArcherRulesTests
    {
        private static readonly Func<double, double, bool> Anywhere = (_, __) => true;

        private static HorseArcherRules.Order Decide(double x, double y, List<Foe> foes, bool withdrawing = false, bool shelter = false, Func<double, double, bool> inBounds = null)
            => HorseArcherRules.Decide(x, y, 10, foes, 55, 70, withdrawing, 1, shelter, 0, 0, inBounds ?? Anywhere);

        private static double Away(HorseArcherRules.Order order, double x, double y) => Math.Sqrt((order.X - x) * (order.X - x) + (order.Y - y) * (order.Y - y));

        [Fact]
        public void They_ride_round_dense_foot_at_shooting_distance()
        {
            var foes = new List<Foe> { new Foe { X = 200, Radius = 15 } };
            var order = Decide(120, 0, foes);
            Assert.Equal(HorseArcherRules.Move.Circle, order.Move);
            Assert.Equal(80, Away(order, 200, 0), 3); // 55 between the edges
            Assert.NotEqual(0, order.Y, 1);
        }

        [Fact]
        public void Too_near_they_get_away_from_the_foot_again()
        {
            var foes = new List<Foe> { new Foe { X = 30, Radius = 15 } };
            Assert.Equal(80, Away(Decide(0, 0, foes), 30, 0), 3);
        }

        [Fact]
        public void They_turn_the_other_way_before_they_ride_into_a_second_formation()
        {
            var first = new Foe { X = 200, Radius = 15 };
            var free = Decide(120, 0, new List<Foe> { first });
            var blocked = Decide(120, 0, new List<Foe> { first, new Foe { X = 150, Y = Math.Sign(free.Y) * 90, Radius = 15 } });
            Assert.Equal(-free.Turn, blocked.Turn);
            Assert.True(Away(blocked, 150, Math.Sign(free.Y) * 90) > 55 + 25 - 0.1);
        }

        [Fact]
        public void They_fall_back_behind_their_foot_before_cavalry_is_on_them_and_return_later()
        {
            var foes = new List<Foe> { new Foe { X = 300, Radius = 15 }, new Foe { X = 130, Radius = 10, VelocityX = -10, Cavalry = true } };
            var order = Decide(20, 0, foes, shelter: true);
            Assert.Equal(HorseArcherRules.Move.Withdraw, order.Move);
            Assert.Equal(-30, order.X, 3);

            var further = new List<Foe> { foes[0], new Foe { X = 130, Radius = 10, VelocityX = -1, Cavalry = true } };
            Assert.Equal(HorseArcherRules.Move.Withdraw, Decide(20, 0, further, withdrawing: true).Move);
            Assert.Equal(HorseArcherRules.Move.Circle, Decide(20, 0, further).Move);
        }

        [Fact]
        public void Cavalry_busy_elsewhere_does_not_drive_them_off()
        {
            var foes = new List<Foe> { new Foe { X = 200, Radius = 15 }, new Foe { X = 120, Y = 70, Radius = 10, VelocityY = 6, Cavalry = true } };
            Assert.Equal(HorseArcherRules.Move.Circle, Decide(120, 0, foes).Move);
            foes[1] = new Foe { X = 120, Y = 70, Radius = 10, VelocityY = -6, Cavalry = true };
            Assert.Equal(HorseArcherRules.Move.Withdraw, Decide(120, 0, foes).Move);
        }

        [Fact]
        public void With_the_foot_far_away_they_shoot_at_the_riders_near_them()
        {
            var foes = new List<Foe> { new Foe { X = 500, Radius = 15 }, new Foe { X = 0, Y = 130, Radius = 10, VelocityY = -1, Cavalry = true } };
            var order = Decide(0, 0, foes);
            Assert.Equal(HorseArcherRules.Move.Circle, order.Move);
            Assert.Equal(75, Away(order, 0, 127), 3);
        }

        [Fact]
        public void Foot_already_in_the_melee_is_no_shelter()
        {
            var foes = new List<Foe> { new Foe { X = -30, Radius = 15 }, new Foe { X = 70, Y = 60, Radius = 10, VelocityX = -5, VelocityY = -5, Cavalry = true } };
            var order = Decide(20, 0, foes, shelter: true);
            Assert.Equal(HorseArcherRules.Move.Withdraw, order.Move);
            Assert.True(Away(order, -30, 0) > 60);
            Assert.True(Away(order, 70, 60) > 60);
        }

        [Fact]
        public void Without_foot_they_ride_away_and_never_off_the_field()
        {
            var foes = new List<Foe> { new Foe { X = 50, Radius = 10, VelocityX = -5, Cavalry = true } };
            var order = Decide(0, 0, foes, inBounds: (x, _) => x > -20);
            Assert.Equal(HorseArcherRules.Move.Withdraw, order.Move);
            Assert.True(order.X > -20);
            Assert.True(Away(order, 50, 0) > 60);
        }

        [Fact]
        public void The_distance_stays_within_their_range()
        {
            Assert.Equal(55, HorseArcherRules.Distance(55, 120, 10), 6);
            Assert.Equal(40, HorseArcherRules.Distance(55, 60, 10), 6);
            Assert.Equal(20, HorseArcherRules.Distance(55, 10, 10), 6);
        }

        [Fact]
        public void Nobody_there_leaves_it_to_the_game() => Assert.Equal(HorseArcherRules.Move.None, Decide(0, 0, new List<Foe>()).Move);
    }
}
