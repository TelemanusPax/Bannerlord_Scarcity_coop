using System;

namespace ScarcityAndSteel.Core.CampaignAi
{
    /// <summary>What the war-goal rule knows about an option's target, as seen by one realm.</summary>
    public struct GoalFacts
    {
        /// <summary>
        /// The target is held by a faction at war with the realm, and the realm claims it (for a village: claims the
        /// town or castle it belongs to).
        /// </summary>
        public bool ClaimedByUs;

        /// <summary>The target is the realm's own and a faction at war with the realm claims it (or its town).</summary>
        public bool OwnClaimedByEnemy;

        /// <summary>
        /// The target is held by a faction at war with the realm, the realm does not claim it, and it lies further
        /// than the overextension depth from every settlement of the realm.
        /// </summary>
        public bool Deep;
    }

    /// <summary>
    /// War goals for the campaign AI (docs/features/campaign-ai.md, "war goals"): claimed towns and their villages are
    /// preferred siege and raid targets, own towns an enemy claims are defended first, and deep targets nobody claims
    /// are held back. Claims arrive as a bit mask per settlement: bit g set = faction group g claims it.
    /// </summary>
    public static class AiGoalRules
    {
        /// <summary>Highest faction group a claim mask can carry.</summary>
        public const int MaxGroups = 64;

        public static bool HasClaim(ulong mask, int group) => group >= 0 && group < MaxGroups && (mask & (1UL << group)) != 0;

        public static ulong Bit(int group) => group >= 0 && group < MaxGroups ? 1UL << group : 0UL;

        /// <summary>Whether a faction at war with <paramref name="ownGroup"/> has its bit in <paramref name="mask"/>.</summary>
        public static bool ClaimedByEnemyOf(ulong mask, bool[] war, int groupCount, int ownGroup)
        {
            if (mask == 0) return false;
            var limit = Math.Min(MaxGroups, groupCount);
            for (var b = 0; b < limit; b++)
            {
                if ((mask & (1UL << b)) != 0 && AiRules.IsAtWar(war, groupCount, ownGroup, b)) return true;
            }

            return false;
        }

        /// <summary>
        /// The goal facts of a target settlement held by <paramref name="targetGroup"/>, for a party of
        /// <paramref name="ownGroup"/>. <paramref name="depth"/> is the distance from the target to the realm's nearest
        /// settlement; it is only read for enemy targets.
        /// </summary>
        public static GoalFacts Facts(ulong targetMask, int ownGroup, int targetGroup, bool[] war, int groupCount, float depth,
            float overextension)
        {
            var g = new GoalFacts();
            if (ownGroup < 0 || targetGroup < 0) return g;
            if (targetGroup == ownGroup)
            {
                g.OwnClaimedByEnemy = ClaimedByEnemyOf(targetMask, war, groupCount, ownGroup);
                return g;
            }

            if (!AiRules.IsAtWar(war, groupCount, ownGroup, targetGroup)) return g;
            g.ClaimedByUs = HasClaim(targetMask, ownGroup);
            g.Deep = !g.ClaimedByUs && depth > overextension;
            return g;
        }

        /// <summary>Score multiplier of the war-goal rule for one option (1 when it does not apply or is off).</summary>
        public static float Multiplier(AiOptionKind kind, in GoalFacts g, AiTuning t)
        {
            if (t == null || !t.Goals) return 1f;
            switch (kind)
            {
                case AiOptionKind.Besiege:
                    if (g.ClaimedByUs) return t.ClaimSiegeMult;
                    return g.Deep ? t.OverextensionMult : 1f;
                case AiOptionKind.Raid:
                    if (g.ClaimedByUs) return t.ClaimRaidMult;
                    return g.Deep ? t.OverextensionMult : 1f;
                case AiOptionKind.Defend:
                case AiOptionKind.Patrol:
                    return g.OwnClaimedByEnemy ? t.DefendClaimedMult : 1f;
                default:
                    return 1f;
            }
        }

        /// <summary>
        /// Applies a multiplier to an army-gathering option: penalties always apply, and a boost never lifts it above
        /// the best gathering score the game gave, so the rule steers which target an army gathers for without making
        /// army gathering itself more likely.
        /// </summary>
        public static float ApplyToGather(float score, float multiplier, float bestGatherScore)
        {
            if (score <= 0f || Math.Abs(multiplier - 1f) < 1e-6f) return score;
            var result = score * multiplier;
            if (multiplier > 1f && bestGatherScore > 0f) result = Math.Max(score, Math.Min(result, bestGatherScore));
            return result;
        }
    }
}
