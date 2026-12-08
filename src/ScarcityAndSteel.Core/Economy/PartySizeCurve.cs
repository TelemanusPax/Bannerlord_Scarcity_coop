using System;

namespace ScarcityAndSteel.Core.Economy
{
    /// <summary>
    /// Party size by clan tier (spec 8).
    ///
    /// Vanilla (DefaultPartySizeLimitModel, v1.5.7 IL): a lord party's limit is 20 + clan-tier effect + steward skill
    /// + perks (+20 for a faction leader). The clan-tier effect is 25 per tier for the clan leader and 15 per tier for
    /// other clan members (0 below tier 1), i.e. 170 at tier 6, for a typical total of 250–300.
    ///
    /// The mod replaces only the clan-tier effect. A clan leader's base size (20 + tier effect) follows a geometric
    /// curve from 20 at tier 0 to the setting (3,250) exactly at the top tier: 20, 47, 109, 255, 596, 1391, 3250.
    /// It grows at every tier and is never below vanilla with the default settings. Other clan members get a share of
    /// the leader's effect (vanilla ratio 15/25 = 0.6). Steward skill, perks and the faction-leader bonus stay additive
    /// on top, so they still matter, but the clan tier dominates.
    /// </summary>
    public static class PartySizeCurve
    {
        public const int VanillaBaseSize = 20;
        public const double DefaultMemberShare = 0.6;

        /// <summary>Base party size of a clan leader at <paramref name="tier"/> (20 + clan-tier effect).</summary>
        public static int LeaderBaseSize(int tier, int maxTier, int topTierSize, int baseSize = VanillaBaseSize)
        {
            if (tier <= 0) return baseSize;
            if (maxTier <= 0 || tier >= maxTier) return Math.Max(baseSize, topTierSize);
            if (topTierSize <= baseSize) return baseSize;
            var size = baseSize * Math.Pow((double)topTierSize / baseSize, (double)tier / maxTier);
            return (int)Math.Round(size, MidpointRounding.AwayFromZero);
        }

        /// <summary>The clan-tier party size effect for a clan leader or another clan member.</summary>
        public static int TierEffect(int tier, int maxTier, int topTierSize, bool isClanLeader, double memberShare,
            int baseSize = VanillaBaseSize)
        {
            var leaderEffect = LeaderBaseSize(tier, maxTier, topTierSize, baseSize) - baseSize;
            if (leaderEffect <= 0) return 0;
            if (isClanLeader) return leaderEffect;
            var share = memberShare < 0 ? 0 : memberShare > 1 ? 1 : memberShare;
            return (int)Math.Round(leaderEffect * share, MidpointRounding.AwayFromZero);
        }

        /// <summary>Vanilla clan-tier effect, for comparison.</summary>
        public static int VanillaTierEffect(int tier, bool isClanLeader)
            => tier < 1 ? 0 : (isClanLeader ? 25 : 15) * tier;
    }
}
