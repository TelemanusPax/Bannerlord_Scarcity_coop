using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.CampaignAi
{
    /// <summary>
    /// How a party gets away from a player's army on the map (DECISIONS CA19). It looks a few hours ahead on each road it
    /// could take, with the army going straight for the best spot to cut it off, and takes the one that leaves the army
    /// furthest behind: straight away on open ground; next to a coast or a mountain a longer run off to one side instead of a
    /// short one into a dead end. When all of them end in a corner it tries to get out past the army, while there is room.
    /// </summary>
    public static class FleeRules
    {
        /// <summary>The directions to try, in degrees off "straight away from the army". Never towards it.</summary>
        public static readonly double[] Angles = { 0, 30, -30, 60, -60, 90, -90 };

        /// <summary>The ways past the army, for a party that all of <see cref="Angles"/> lead into a corner.</summary>
        public static readonly double[] WaysPast = { 120, -120, 150, -150 };

        /// <summary>How far ahead a party looks (in-game hours). The game's own straight run is as long.</summary>
        public const double HoursAhead = 3;

        /// <summary>A road shorter than this (map units) counts as no way to go.</summary>
        public const double ShortestRun = 0.5;

        /// <summary>A party that goes on with its journey, or past an army, must keep this much further away than the army can reach.</summary>
        public const double PassingMargin = 1.5;

        /// <summary>What a party can count on of its speed there: woods, hills and the road's turns cost some.</summary>
        public const double SurePace = 0.85;

        /// <summary>Only a party this many times as fast as the army tries to get past it.</summary>
        public const double PassingPace = 1.5;

        /// <summary>A step past the army that is shorter than this doesn't show where it leads.</summary>
        public const double ShortestPass = 2;

        /// <summary>
        /// What another direction must be worth (map units after the hours looked ahead) before a party gives up the one it
        /// is already running in, so it doesn't zigzag from one decision to the next.
        /// </summary>
        private const double KeepGoing = 1;

        /// <summary>Straight away is taken without a look at the other directions when it is at most this much worse than open ground.</summary>
        private const double NearlyOpen = 2;

        /// <summary>The roads are checked at steps of this many map units.</summary>
        private const double RoadStep = 0.5;

        /// <summary>A road at whose end the party would wait this long or longer ends there for good.</summary>
        private const double DeadEndHours = 1;

        /// <summary>A dead end that the army would come this much nearer to is a corner (share of today's distance left).</summary>
        private const double CornerShare = 0.5;

        /// <summary>What comes of a road with the army after the party.</summary>
        public readonly struct Outlook
        {
            public Outlook(double hours, double closest, double atEnd, double waits = 0)
            {
                Hours = hours;
                Closest = closest;
                AtEnd = atEnd;
                Waits = waits;
            }

            /// <summary>Hours until the army could have the party; infinite when it can't within the time looked ahead.</summary>
            public double Hours { get; }

            /// <summary>The least distance that would ever be left if the army went straight for the best spot.</summary>
            public double Closest { get; }

            /// <summary>The distance that would be left at the end.</summary>
            public double AtEnd { get; }

            /// <summary>Of the hours looked ahead, those the party would spend waiting at the road's end.</summary>
            public double Waits { get; }

            public bool Caught => !double.IsPositiveInfinity(Hours);
        }

        private static readonly Outlook NoRoad = new Outlook(0, 0, 0);

        /// <summary>
        /// Follows a road for <paramref name="hours"/>. <paramref name="road"/> starts where the party is. At its end the party
        /// is safe (a town's gate) or, unless <paramref name="endsSafe"/>, waits there with the army still coming.
        /// </summary>
        public static Outlook Follow(IReadOnlyList<(double X, double Y)> road, double ownSpeed, (double X, double Y) army, double armySpeed, double reach,
            double hours, bool endsSafe)
        {
            if (road == null || road.Count < 2 || !(ownSpeed > 0)) return NoRoad;
            var closest = Left(road[0], army, armySpeed, 0);
            if (closest <= reach) return new Outlook(0, closest, closest);
            double walked = 0, left = closest;
            for (var i = 1; i < road.Count; i++)
            {
                var (fromX, fromY) = road[i - 1];
                var (toX, toY) = road[i];
                var length = Math.Sqrt((toX - fromX) * (toX - fromX) + (toY - fromY) * (toY - fromY));
                var steps = Math.Max(1, (int)Math.Ceiling(length / RoadStep));
                for (var step = 1; step <= steps; step++)
                {
                    var part = (double)step / steps;
                    var time = (walked + length * part) / ownSpeed;
                    if (time > hours) return new Outlook(double.PositiveInfinity, closest, left);
                    left = Left((fromX + (toX - fromX) * part, fromY + (toY - fromY) * part), army, armySpeed, time);
                    closest = Math.Min(closest, left);
                    if (left <= reach) return new Outlook(time, closest, left);
                }

                walked += length;
            }

            if (endsSafe) return new Outlook(double.PositiveInfinity, closest, left);
            var arrived = walked / ownSpeed;
            var atEnd = left - armySpeed * (hours - arrived);
            closest = Math.Min(closest, atEnd);
            return atEnd > reach
                ? new Outlook(double.PositiveInfinity, closest, atEnd, hours - arrived)
                : new Outlook(arrived + (left - reach) / armySpeed, closest, atEnd, hours - arrived);
        }

        private static double Left((double X, double Y) place, (double X, double Y) army, double armySpeed, double time)
            => Math.Sqrt((place.X - army.X) * (place.X - army.X) + (place.Y - army.Y) * (place.Y - army.Y)) - armySpeed * time;

        /// <summary>The party gets to the end of the road, a safe place, before the army can come within reach of it anywhere on the way.</summary>
        public static bool ReachesRefuge(IReadOnlyList<(double X, double Y)> road, double ownSpeed, (double X, double Y) army, double armySpeed, double reach)
            => !Follow(road, ownSpeed, army, armySpeed, reach, double.MaxValue, true).Caught;

        /// <summary>The party can go on with its journey: for the hours looked ahead the army can't get near it on its road.</summary>
        public static bool CanTravelOn(IReadOnlyList<(double X, double Y)> road, double ownSpeed, (double X, double Y) army, double armySpeed, double reach, bool endsSafe)
            => !Follow(road, ownSpeed * SurePace, army, armySpeed, reach + PassingMargin, HoursAhead, endsSafe).Caught;

        /// <summary>
        /// The party can take this step of the game's way round the army. The game lets it try as soon as it is faster at
        /// all; then every turn of the army and every patch of rough ground is enough to be caught.
        /// </summary>
        public static bool CanSlipPast(IReadOnlyList<(double X, double Y)> road, double ownSpeed, (double X, double Y) army, double armySpeed, double reach)
            => ownSpeed >= PassingPace * armySpeed && Length(road) >= ShortestPass &&
               !Follow(road, ownSpeed * SurePace, army, armySpeed, reach + PassingMargin, double.MaxValue, true).Caught;

        public static double Length(IReadOnlyList<(double X, double Y)> road)
        {
            double length = 0;
            for (var i = 1; road != null && i < road.Count; i++)
                length += Math.Sqrt((road[i].X - road[i - 1].X) * (road[i].X - road[i - 1].X) + (road[i].Y - road[i - 1].Y) * (road[i].Y - road[i - 1].Y));
            return length;
        }

        /// <summary>Straight away is as good as on open ground, so the other directions needn't be looked at.</summary>
        public static bool IsOpen(Outlook straightAway, double distance, double ownSpeed, double armySpeed)
            => !straightAway.Caught && straightAway.AtEnd >= distance + (ownSpeed - armySpeed) * HoursAhead - NearlyOpen;

        /// <summary>The way leads into a corner: the army has the party there, or the road ends and the army would soon be upon it.</summary>
        public static bool IsCorner(Outlook outlook, double distance)
            => outlook.Caught || outlook.Waits >= DeadEndHours && outlook.AtEnd < CornerShare * distance;

        /// <summary>
        /// The index of the best of <see cref="WaysPast"/>, or -1 when the army can cut them all off or they end in a corner
        /// too. The one that keeps furthest from the army counts, or the one the party already runs in.
        /// </summary>
        public static int ChooseWayPast(IReadOnlyList<Outlook?> outlooks, double? heading, double distance)
        {
            if (outlooks == null || outlooks.Count != WaysPast.Length) throw new ArgumentException("one outlook for each way", nameof(outlooks));
            var best = -1;
            var bestScore = double.MinValue;
            for (var i = 0; i < outlooks.Count; i++)
            {
                if (!(outlooks[i] is Outlook outlook) || IsCorner(outlook, distance)) continue;
                var score = outlook.Closest + (heading != null && Math.Abs(heading.Value - WaysPast[i]) <= 20 ? KeepGoing : 0);
                if (score <= bestScore) continue;
                best = i;
                bestScore = score;
            }

            return best;
        }

        /// <summary>
        /// The index of the best direction, or -1 when there is no way to go. <paramref name="outlooks"/> holds what comes of
        /// each of <see cref="Angles"/>, null where there is no road; <paramref name="heading"/> is the angle the party runs
        /// at now, or null when it stands still.
        /// </summary>
        public static int Choose(IReadOnlyList<Outlook?> outlooks, double? heading)
        {
            if (outlooks == null || outlooks.Count != Angles.Length) throw new ArgumentException("one outlook for each angle", nameof(outlooks));
            var best = -1;
            var bestScore = double.MinValue;
            for (var i = 0; i < outlooks.Count; i++)
            {
                if (!(outlooks[i] is Outlook outlook)) continue;
                // A way on which he gets away beats every way on which he is caught; of those, the one that lasts longest.
                var score = outlook.Caught ? outlook.Hours - 1e6 : outlook.AtEnd;
                if (heading != null && Math.Abs(heading.Value - Angles[i]) <= 20) score += outlook.Caught ? KeepGoing / 10 : KeepGoing;
                if (score <= bestScore) continue;
                best = i;
                bestScore = score;
            }

            return best;
        }
    }
}
