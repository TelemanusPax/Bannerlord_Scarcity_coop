using System;

namespace ScarcityAndSteel.Core.CampaignAi
{
    /// <summary>What an AI option does, reduced to the cases the campaign AI rules care about.</summary>
    public enum AiOptionKind
    {
        Other = 0,

        /// <summary>Go to a settlement (resupply, recruit, sell loot, rest).</summary>
        Visit,

        /// <summary>Patrol around a settlement or point.</summary>
        Patrol,

        Raid,
        Besiege,

        /// <summary>Ride to the aid of a raided village or a besieged fortification.</summary>
        Defend,

        /// <summary>Go after a party.</summary>
        Engage,

        /// <summary>Follow a party.</summary>
        Escort
    }

    /// <summary>The situation at one place (an option's target or the party's own position) as seen by one party.</summary>
    public struct PlaceFacts
    {
        /// <summary>The place is in the territory of a faction at war with the party.</summary>
        public bool EnemyLand;

        /// <summary>Healthy troops of enemy lords and armies within the safe depth of the place.</summary>
        public int EnemyTroops;

        /// <summary>Healthy troops of friendly lords and armies (not counting the party) at or heading to the place.</summary>
        public int FriendTroops;

        /// <summary>A friendly army or non-small party is at or heading to the place (small-party support).</summary>
        public bool StrongFriendNear;

        /// <summary>The place is an own settlement on the front line.</summary>
        public bool OwnBorder;

        /// <summary>The place is a village.</summary>
        public bool IsVillage;
    }

    /// <summary>
    /// The campaign AI rules as pure functions. The game side measures the facts (<see cref="Survey"/>) and turns
    /// the results into option score changes; nothing here touches game state.
    /// </summary>
    public static class AiRules
    {
        /// <summary>
        /// Tie-break margin, not a tuning value: an option we boost or add stays this fraction of the best
        /// army-gathering option's score below it, so a lord about to gather an army still does.
        /// </summary>
        public const float GatherMargin = 0.99f;

        /// <summary>Score used as the base for added options when the party has no other option at all (the vanilla "certain" score).</summary>
        public const float NeutralScore = 1f;

        public static bool IsSmall(int healthyTroops, int threshold) => threshold > 0 && healthyTroops < threshold;

        /// <summary>The game's troop power of an ordinary soldier (tier 2 is 0.96, tier 3 is 1.3).</summary>
        public const float OrdinaryPower = 1.1f;

        /// <summary>
        /// A party's strength as a number of ordinary soldiers. Used instead of its heads where peoples differ a lot
        /// (Middle-earth: 80 elves are worth 200 men and 100 orcs of Mordor 130), so that "outnumbered" means "weaker".
        /// </summary>
        public static int OrdinarySoldiers(float strength) =>
            float.IsNaN(strength) || strength <= 0 ? 0 : (int)Math.Round(Math.Min(strength, 1e6f) / OrdinaryPower);

        public static bool IsContested(in PlaceFacts f) => f.EnemyLand || f.EnemyTroops > 0;

        public static bool IsOutnumbered(int enemyTroops, int ownTroops, int friendTroops, float ratio)
        {
            if (enemyTroops <= 0) return false;
            return enemyTroops > ratio * Math.Max(0, ownTroops + friendTroops);
        }

        /// <summary>Kinds of option the cohesion rule judges: field actions, and recruiting trips to villages.</summary>
        public static bool CohesionApplies(AiOptionKind kind, bool targetIsVillage)
        {
            switch (kind)
            {
                case AiOptionKind.Patrol:
                case AiOptionKind.Raid:
                case AiOptionKind.Besiege:
                case AiOptionKind.Defend:
                    return true;
                case AiOptionKind.Visit:
                    return targetIsVillage;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Cohesion: safe places (not enemy land, no enemy lord within the safe depth) are left alone, so lords
        /// split up freely there. In contested places a lord who would be outnumbered is held back, company is
        /// rewarded, and going into enemy land alone is held back too.
        /// </summary>
        public static float CohesionFactor(in PlaceFacts f, int ownTroops, AiTuning t)
        {
            if (!IsContested(f)) return 1f;
            if (IsOutnumbered(f.EnemyTroops, ownTroops, f.FriendTroops, t.DangerRatio)) return t.AlonePenalty;
            if (f.FriendTroops > 0) return t.TogetherBonus;
            return f.EnemyLand ? t.AlonePenalty : 1f;
        }

        /// <summary>
        /// Combined score multiplier of the three rules for one option. All rules are wartime rules: at peace the
        /// result is always 1. Gathering-an-army options are never passed here.
        /// </summary>
        public static float OptionMultiplier(AiOptionKind kind, in PlaceFacts target, int ownTroops, bool small, bool atWar,
            AiTuning t)
        {
            if (!atWar || t == null) return 1f;
            var m = 1f;
            if (t.Frontline)
            {
                if (kind == AiOptionKind.Defend && target.IsVillage) m *= t.DefendVillageMult;
                else if (kind == AiOptionKind.Patrol && target.OwnBorder) m *= t.BorderPatrolMult;
            }

            if (t.Cohesion && CohesionApplies(kind, target.IsVillage)) m *= CohesionFactor(target, ownTroops, t);

            if (t.SmallParty && small && kind != AiOptionKind.Escort && target.EnemyLand && !target.StrongFriendNear)
                m *= t.EnemyLandPenalty;

            return m;
        }

        /// <summary>
        /// Applies a multiplier to an option score. Penalties always apply. A boost never lifts an option that
        /// scored below the best army-gathering option above it ("unless they are gathering into an army").
        /// </summary>
        public static float Apply(float score, float multiplier, float bestGatherScore)
        {
            if (score <= 0f || Math.Abs(multiplier - 1f) < 1e-6f) return score;
            var result = score * multiplier;
            if (multiplier > 1f && bestGatherScore > 0f && score < bestGatherScore)
                result = Math.Max(score, Math.Min(result, bestGatherScore * GatherMargin));
            return result;
        }

        /// <summary>
        /// Score of an option the rules add (follow an army, regroup): <paramref name="weight"/> times the party's
        /// best field score, kept below the best army-gathering option unless the field option already beat it.
        /// 0 means "do not add".
        /// </summary>
        public static float AddedScore(float bestFieldScore, float weight, float bestGatherScore)
        {
            if (weight <= 0f) return 0f;
            var baseScore = bestFieldScore > 0f ? bestFieldScore : NeutralScore;
            var s = baseScore * weight;
            if (bestGatherScore > 0f && baseScore < bestGatherScore) s = Math.Min(s, bestGatherScore * GatherMargin);
            return s;
        }

        /// <summary>
        /// Whether a party should ride to a friendly group: it is outnumbered where it stands, or alone in enemy land.
        /// </summary>
        public static bool NeedsRegroup(in PlaceFacts here, int ownTroops, AiTuning t)
        {
            if (t == null || !t.Cohesion || t.RegroupWeight <= 0f) return false;
            return IsOutnumbered(here.EnemyTroops, ownTroops, here.FriendTroops, t.DangerRatio) ||
                   (here.EnemyLand && here.FriendTroops <= 0);
        }

        /// <summary>
        /// Measures the situation at (x, y) for a party of faction <paramref name="ownGroup"/>.
        /// <paramref name="anchors"/> holds every lord party and army leader (weight = healthy troops, army leaders
        /// carry their whole army); <paramref name="war"/> is the faction war matrix. <paramref name="self"/> (the
        /// asking party's index, or -1) is never counted. <paramref name="enemyLand"/>, <paramref name="ownBorder"/>
        /// and <paramref name="isVillage"/> are passed through. <paramref name="strongThreshold"/> is the smallest
        /// weight that counts as support for a small party.
        /// </summary>
        public static PlaceFacts Survey(PointSet anchors, bool[] war, int groupCount, int ownGroup, int self, float x, float y,
            in AiRanges r, int strongThreshold, bool enemyLand, bool ownBorder, bool isVillage)
        {
            var f = new PlaceFacts
            {
                EnemyLand = enemyLand,
                OwnBorder = ownBorder,
                IsVillage = isVillage,
                EnemyTroops = Proximity.SumWeightInRelation(anchors, war, groupCount, ownGroup, x, y, r.SafeDepth, self),
                FriendTroops = Proximity.SumWeightInGroup(anchors, ownGroup, x, y, r.Company, true, self)
            };
            f.StrongFriendNear = Proximity.AnyInGroup(anchors, ownGroup, Math.Max(1, strongThreshold), x, y, r.Support, true, self);
            return f;
        }

        /// <summary>
        /// Whether (x, y) is enemy land for faction <paramref name="ownGroup"/>: the nearest settlement belongs to a
        /// faction at war with it.
        /// </summary>
        public static bool IsEnemyLand(PointSet settlements, bool[] war, int groupCount, int ownGroup, float x, float y)
        {
            var i = Proximity.Nearest(settlements, x, y);
            if (i < 0) return false;
            return IsAtWar(war, groupCount, ownGroup, settlements.Group[i]);
        }

        public static bool IsAtWar(bool[] war, int groupCount, int a, int b)
        {
            if (war == null || a < 0 || b < 0 || a >= groupCount || b >= groupCount) return false;
            return war[a * groupCount + b];
        }
    }
}
