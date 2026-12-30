using System;

namespace ScarcityAndSteel.Core.CampaignAi
{
    /// <summary>
    /// How AI lords look after themselves (ai.caution.*, ai.help.*, DECISIONS CA21 to CA24). Distances count in hours of the
    /// enemy's travel, so a fast enemy is feared from further off than a slow one. Pure functions; the game side measures.
    /// </summary>
    public static class CautionRules
    {
        /// <summary>A road on the map is about this much longer than the straight line.</summary>
        public const double RoadDetour = 1.15;

        /// <summary>An enemy who isn't coming nearer counts only within this share of the warning time.</summary>
        public const double PassingShare = 0.4;

        /// <summary>An enemy comes at a place when he moves within 45 degrees of the way to it.</summary>
        public const double ComesAtCosine = 0.7;

        /// <summary>Speed assumed for a party that stands still and has no other known (map units an hour).</summary>
        public const double LeastSpeed = 2;

        /// <summary>Share of the besieged garrison's strength that counts on in a battle against the besiegers.</summary>
        public const double GarrisonShare = 0.5;

        /// <summary>Hours the enemy needs to be there.</summary>
        public static double HoursToReach(double distance, double speed) => Math.Max(0, distance) * RoadDetour / Math.Max(LeastSpeed, speed);

        /// <summary>Whether somebody moving in a direction (a unit vector) comes at a place this far away (dx, dy from him to it).</summary>
        public static bool ComesAt(double directionX, double directionY, double dx, double dy)
        {
            var distance = Math.Sqrt(dx * dx + dy * dy);
            return distance < 0.01 || directionX * dx + directionY * dy >= ComesAtCosine * distance;
        }

        /// <summary>The enemy can be there within the warning time: all of it when he is coming, a part of it when he only passes.</summary>
        public static bool IsNear(double hours, bool approaching, double warningHours) => hours <= warningHours * (approaching ? 1 : PassingShare);

        /// <summary>The enemy would probably win.</summary>
        public static bool IsOutmatched(double enemy, double own, double ratio) => enemy > 0 && enemy > Math.Max(0.01, ratio) * Math.Max(0, own);

        /// <summary>
        /// How far off (map units) a lord runs from a stronger enemy who comes at him. The game's own distance is enough when he
        /// is faster; the slower he is next to the enemy, the earlier he has to start, up to <paramref name="mostHours"/> of the
        /// enemy's travel.
        /// </summary>
        public static double FlightDistance(double gameDistance, double enemySpeed, double ownSpeed, double mostHours)
        {
            var enemy = Math.Max(LeastSpeed, enemySpeed);
            var pace = enemy / Math.Max(0.1, ownSpeed);
            var haste = Math.Max(0, Math.Min(1, (pace - 0.9) / 0.3));
            var most = enemy * Math.Max(0, mostHours);
            return Math.Max(gameDistance, gameDistance + (most - gameDistance) * haste);
        }

        /// <summary>The distance from the enemy at which lords wait for each other: so many hours of his travel, never less than the game's.</summary>
        public static double WaitingDistance(double gameDistance, double enemySpeed, double hours)
            => Math.Max(gameDistance, Math.Max(LeastSpeed, enemySpeed) * Math.Max(0, hours));

        /// <summary>
        /// The own fortress where lords gather against an enemy at a place: of those the enemy needs at least
        /// <paramref name="hours"/> to reach, the one nearest to the place; without one, the furthest from the enemy. Everybody
        /// who asks for the same place and enemy gets the same answer. -1 when the realm has none.
        /// <paramref name="usable"/> says which points count (own fortresses not under attack).
        /// </summary>
        public static int RallyPoint(PointSet places, Func<int, bool> usable, double placeX, double placeY, double enemyX, double enemyY, double enemySpeed, double hours)
        {
            if (places == null || usable == null) return -1;
            var best = -1;
            var bestDistance = double.MaxValue;
            var furthest = -1;
            double furthestHours = -1;
            for (var i = 0; i < places.Count; i++)
            {
                if (!usable(i)) continue;
                var away = HoursToReach(Distance(places.X[i], places.Y[i], enemyX, enemyY), enemySpeed);
                if (away > furthestHours)
                {
                    furthestHours = away;
                    furthest = i;
                }

                if (away < hours) continue;
                var distance = Distance(places.X[i], places.Y[i], placeX, placeY);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = i;
            }

            return best >= 0 ? best : furthest;
        }

        /// <summary>
        /// The share of the enemy's strength at which a lord joins a friend who has been caught (everybody on the friend's side,
        /// the lord himself included). A realm with a couple of parties can't spare any, so he goes even into a losing battle;
        /// with many it is better to leave him and come back with the others, so only an even battle or better will do.
        /// </summary>
        public static double RatioToHelp(int partiesOfTheRealm, int many, double ratioWhenFew, double ratioWhenMany)
        {
            const int few = 2;
            if (partiesOfTheRealm <= few) return ratioWhenFew;
            if (many <= few || partiesOfTheRealm >= many) return ratioWhenMany;
            return ratioWhenFew + (ratioWhenMany - ratioWhenFew) * (partiesOfTheRealm - few) / (many - few);
        }

        /// <summary>A friend with fewer men than this and hardly any strength is not worth a battle that isn't won without him.</summary>
        public const int FewMen = 20;

        /// <summary>
        /// Whether to join. <paramref name="friends"/> is what already fights on the friend's side, <paramref name="helpers"/> the
        /// lord with whoever goes along, <paramref name="friendsMen"/> the friend's healthy men.
        /// </summary>
        public static bool ShouldHelp(double friends, double helpers, double enemy, int friendsMen, double ratio)
        {
            if (!(enemy > 0) || !(helpers > 0)) return false;
            if (friendsMen < FewMen && friends < 0.1 * enemy) return helpers >= enemy;
            return friends + helpers >= ratio * enemy;
        }

        private static double Distance(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
    }
}
