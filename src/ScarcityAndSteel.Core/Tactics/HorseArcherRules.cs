using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Tactics
{
    /// <summary>
    /// Where a formation of horse archers rides (tactics.horse_archers.*, DECISIONS AT38): round the nearest enemy foot at
    /// shooting distance, clear of every other enemy formation, and back behind its own foot when enemy cavalry comes at it.
    /// Pure geometry in metres; the game side measures.
    /// </summary>
    public static class HorseArcherRules
    {
        /// <summary>An enemy formation: its middle, its movement a second, the radius of the ground it covers.</summary>
        public struct Foe
        {
            public double X;
            public double Y;
            public double VelocityX;
            public double VelocityY;
            public double Radius;
            public bool Cavalry;
        }

        public enum Move
        {
            /// <summary>Nothing to shoot at: the game decides.</summary>
            None,
            Circle,
            Withdraw
        }

        public struct Order
        {
            public Move Move;
            public double X;
            public double Y;

            /// <summary>1 or -1: the way round, kept until it leads into another enemy.</summary>
            public int Turn;
        }

        /// <summary>Seconds ahead for which enemies' movement counts.</summary>
        public const double Ahead = 3;

        /// <summary>Cavalry that comes nearer by less than this a second is busy with somebody else.</summary>
        public const double Closing = 2;

        /// <summary>Cavalry nearer than this part of the distance is dangerous whatever it does.</summary>
        public const double AtHand = 0.35;

        /// <summary>How far they look for a free place when they ride away.</summary>
        private const double FlightLength = 80;

        /// <summary>With the enemy's foot further off than this, they shoot at cavalry that is nearer.</summary>
        public const double FootFar = 120;

        /// <summary>Withdrawing ends only when the cavalry is this many times the distance away.</summary>
        public const double Relief = 1.25;

        /// <summary>One step round the enemy.</summary>
        public const double Step = 35 * Math.PI / 180;

        /// <summary>Riders keep a little inside their range, so the rear ranks reach the enemy too.</summary>
        public static double Distance(double wanted, double range, double ownRadius)
            => Math.Max(20, Math.Min(wanted, Math.Max(0, range) - 10 - Math.Max(0, ownRadius)));

        public static Order Decide(double x, double y, double ownRadius, IList<Foe> foes, double distance, double cavalryDistance, bool withdrawing, int turn,
            bool hasShelter, double shelterX, double shelterY, Func<double, double, bool> inBounds)
        {
            var order = new Order { Turn = turn == 0 ? 1 : turn };
            var target = -1;
            var threat = -1;
            var far = -1;
            double nearest = double.MaxValue, nearestRider = double.MaxValue, anyRider = double.MaxValue;
            for (var i = 0; i < foes.Count; i++)
            {
                var gap = Gap(foes[i], x, y, ownRadius);
                if (foes[i].Cavalry)
                {
                    if (gap < anyRider)
                    {
                        anyRider = gap;
                        far = i;
                    }

                    if (gap >= cavalryDistance * AtHand && Approach(foes[i], x, y) < (withdrawing ? 0 : Closing)) continue;

                    if (gap < nearestRider)
                    {
                        nearestRider = gap;
                        threat = i;
                    }
                }
                else if (gap < nearest)
                {
                    nearest = gap;
                    target = i;
                }
            }

            if (threat >= 0 && nearestRider < cavalryDistance * (withdrawing ? Relief : 1))
            {
                order.Move = Move.Withdraw;
                Withdraw(ref order, x, y, ownRadius, foes, threat, distance, hasShelter, shelterX, shelterY, inBounds);
                return order;
            }

            if (far >= 0 && (target < 0 || nearest > FootFar && anyRider < nearest)) target = far; // riders far enough away to shoot at
            if (target < 0) return order;
            order.Move = Move.Circle;
            Circle(ref order, x, y, ownRadius, foes, target, distance, inBounds);
            return order;
        }

        private static void Withdraw(ref Order order, double x, double y, double ownRadius, IList<Foe> foes, int threat, double distance, bool hasShelter, double shelterX, double shelterY,
            Func<double, double, bool> inBounds)
        {
            var rider = foes[threat];
            if (hasShelter)
            {
                // Behind the own foot, seen from the riders, but not past the riders and not where the enemy's foot stands.
                var dx = Unit(shelterX - rider.X, shelterY - rider.Y, out var dy);
                var toX = Unit(shelterX - x, shelterY - y, out var toY);
                var riderX = Unit(rider.X - x, rider.Y - y, out var riderY);
                var past = toX * riderX + toY * riderY > 0.5 && Length(rider.X - x, rider.Y - y) < Length(shelterX - x, shelterY - y);
                for (var behind = 30; !past && behind <= 90; behind += 30)
                {
                    order.X = shelterX + dx * behind;
                    order.Y = shelterY + dy * behind;
                    if (inBounds(order.X, order.Y) && Room(foes, order.X, order.Y, ownRadius) >= distance) return;
                }
            }

            // Where the most room is, rather on than back past the riders.
            var fromX = Unit(x - rider.X, y - rider.Y, out var fromY);
            var best = double.MinValue;
            order.X = x;
            order.Y = y;
            for (var i = 0; i < 12; i++)
            {
                Turned(fromX, fromY, i * Math.PI / 6, out var dx, out var dy);
                var px = x + dx * FlightLength;
                var py = y + dy * FlightLength;
                if (!inBounds(px, py)) continue;
                var score = Math.Min(Room(foes, px, py, ownRadius), 3 * distance) + Math.Min(Room(foes, x + dx * 40, y + dy * 40, ownRadius), distance) + 0.3 * distance * (dx * fromX + dy * fromY);
                if (score <= best) continue;
                best = score;
                order.X = px;
                order.Y = py;
            }
        }

        /// <summary>Metres to the nearest enemy formation from a place.</summary>
        private static double Room(IList<Foe> foes, double x, double y, double ownRadius)
        {
            var room = double.MaxValue;
            for (var i = 0; i < foes.Count; i++) room = Math.Min(room, Gap(foes[i], x, y, ownRadius));
            return room;
        }

        /// <summary>Metres a second by which a formation comes nearer.</summary>
        private static double Approach(Foe foe, double x, double y)
        {
            var dx = Unit(x - foe.X, y - foe.Y, out var dy);
            return foe.VelocityX * dx + foe.VelocityY * dy;
        }

        private static void Circle(ref Order order, double x, double y, double ownRadius, IList<Foe> foes, int target, double distance, Func<double, double, bool> inBounds)
        {
            var foe = foes[target];
            var cx = foe.X + foe.VelocityX * Ahead;
            var cy = foe.Y + foe.VelocityY * Ahead;
            var fromX = Unit(x - cx, y - cy, out var fromY);
            var ring = foe.Radius + ownRadius + distance;
            var best = double.MinValue;
            var turn = order.Turn;
            for (var i = 0; i < 5; i++)
            {
                // On in the same direction, the other way, stay where they are, wider steps.
                var way = i == 0 ? turn : i == 1 ? -turn : i == 2 ? 0 : i == 3 ? 2 * turn : -2 * turn;
                Turned(fromX, fromY, way * Step, out var dx, out var dy);
                var px = cx + dx * ring;
                var py = cy + dy * ring;
                if (!inBounds(px, py)) continue;
                var room = double.MaxValue;
                for (var k = 0; k < foes.Count; k++)
                    if (k != target) room = Math.Min(room, Gap(foes[k], px, py, ownRadius));
                var score = Math.Min(room, distance) - i * 0.01;
                if (score <= best) continue;
                best = score;
                order.X = px;
                order.Y = py;
                if (way != 0) order.Turn = way > 0 ? 1 : -1;
            }

            if (best > double.MinValue) return;
            order.X = x;
            order.Y = y;
        }

        /// <summary>Metres between the edges of a formation (where it will be in a moment, if that is nearer) and ours.</summary>
        private static double Gap(Foe foe, double x, double y, double ownRadius)
        {
            var now = Length(foe.X - x, foe.Y - y);
            var soon = Length(foe.X + foe.VelocityX * Ahead - x, foe.Y + foe.VelocityY * Ahead - y);
            return Math.Min(now, soon) - foe.Radius - ownRadius;
        }

        private static double Length(double x, double y) => Math.Sqrt(x * x + y * y);

        private static double Unit(double x, double y, out double unitY)
        {
            var length = Length(x, y);
            unitY = length < 0.01 ? 1 : y / length;
            return length < 0.01 ? 0 : x / length;
        }

        private static void Turned(double x, double y, double angle, out double dx, out double dy)
        {
            var cos = Math.Cos(angle);
            var sin = Math.Sin(angle);
            dx = x * cos - y * sin;
            dy = x * sin + y * cos;
        }
    }
}
