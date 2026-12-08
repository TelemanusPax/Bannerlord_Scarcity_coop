using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Army
{
    /// <summary>
    /// Recruit rarities (spec section 5): which of a culture's two recruit types a notable offers, and how often.
    /// Every main culture has a basic recruit line (e.g. Khuzait Nomad) and an elite one (e.g. Noble's Son); in
    /// vanilla only rural notables of castle villages offer the elite line, which is what makes a Horse Archer Horde
    /// hard to raise. Here the elite share is chosen so the culture's recruit pool matches the average of its two
    /// templates as closely as possible; only the type mix changes, never the number of recruits.
    /// </summary>
    public static class RecruitMix
    {
        /// <summary>Average shares of a culture's templates (null if it has none).</summary>
        public static double[] TemplateMean(string cultureId)
        {
            var templates = ArmyTemplates.ForCulture(cultureId);
            if (templates.Count == 0) return null;
            var mean = new double[ArmyTemplates.RoleCount];
            foreach (var t in templates)
            {
                for (var r = 0; r < mean.Length; r++) mean[r] += t.Shares[r];
            }

            for (var r = 0; r < mean.Length; r++) mean[r] /= templates.Count;
            return mean;
        }

        /// <summary>
        /// Elite share p in [min, max] (steps of 0.01) that brings (1-p)*basic + p*elite closest (L1) to the target
        /// role shares; ties go to the smaller p.
        /// </summary>
        public static double OptimalEliteShare(IReadOnlyList<double> basicRoles, IReadOnlyList<double> eliteRoles, IReadOnlyList<double> target,
            double min, double max)
        {
            if (basicRoles == null || eliteRoles == null || target == null) throw new ArgumentNullException();
            min = Clamp01(min);
            max = Math.Max(min, Clamp01(max));
            var lo = (int)Math.Ceiling(min * 100 - 1e-9);
            var hi = (int)Math.Floor(max * 100 + 1e-9);
            if (hi < lo) return min;
            var best = lo / 100d;
            var bestDistance = double.MaxValue;
            for (var step = lo; step <= hi; step++)
            {
                var p = step / 100d;
                var d = 0d;
                for (var r = 0; r < ArmyTemplates.RoleCount; r++)
                {
                    d += Math.Abs((1 - p) * basicRoles[r] + p * eliteRoles[r] - target[r]);
                }

                if (d < bestDistance - 1e-12)
                {
                    bestDistance = d;
                    best = p;
                }
            }

            return best;
        }

        /// <summary>
        /// Keeps vanilla's geography (castle villages are where noble recruits come from) while reaching the elite
        /// share: castle-village rural notables offer the elite line first, the remaining elite share is spread over
        /// everyone else. <paramref name="castleVillageFraction"/> is the share of the culture's recruit-giving
        /// notables that sit in castle villages.
        /// </summary>
        public static void SplitByCastleVillages(double eliteShare, double castleVillageFraction, out double castleVillageChance, out double otherChance)
        {
            eliteShare = Clamp01(eliteShare);
            var v = Clamp01(castleVillageFraction);
            if (v <= 0)
            {
                castleVillageChance = eliteShare;
                otherChance = eliteShare;
                return;
            }

            if (v >= 1)
            {
                castleVillageChance = eliteShare;
                otherChance = eliteShare;
                return;
            }

            if (eliteShare <= v)
            {
                castleVillageChance = eliteShare / v;
                otherChance = 0;
            }
            else
            {
                castleVillageChance = 1;
                otherChance = (eliteShare - v) / (1 - v);
            }
        }

        /// <summary>Linear blend from the vanilla chance (strength 0) to the template chance (strength 1).</summary>
        public static double Blend(double vanillaChance, double templateChance, double strength)
        {
            strength = Clamp01(strength);
            return Clamp01(vanillaChance + (templateChance - vanillaChance) * strength);
        }

        /// <summary>Deterministic roll: true with the given probability for this key (same key, same answer everywhere).</summary>
        public static bool Roll(string key, double probability)
        {
            if (probability <= 0) return false;
            if (probability >= 1) return true;
            return Unit(key) < probability;
        }

        /// <summary>A number in [0, 1) from a key: stable hash with a final avalanche so similar keys spread evenly.</summary>
        public static double Unit(string key)
        {
            var h = ArmyTemplates.StableHash(key ?? string.Empty);
            h ^= h >> 16;
            h *= 0x85ebca6bu;
            h ^= h >> 13;
            h *= 0xc2b2ae35u;
            h ^= h >> 16;
            return h / 4294967296.0;
        }

        private static double Clamp01(double value) => double.IsNaN(value) ? 0 : value < 0 ? 0 : value > 1 ? 1 : value;
    }
}
