using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Army
{
    /// <summary>How choosy an AI commander is at a recruiting stop.</summary>
    public enum RecruitMode
    {
        /// <summary>Well below full strength: take whatever can be found.</summary>
        Free = 0,

        /// <summary>At war: take recruits that fill the template's gaps when any are on offer, otherwise anything.</summary>
        Prefer = 1,

        /// <summary>In peace: only take recruits that fill the template's gaps.</summary>
        Strict = 2
    }

    /// <summary>
    /// Template preferences for AI recruiting and upgrading (spec section 5). Compositions are role counts indexed by
    /// <see cref="TroopRole"/>; a troop counts by its role vector (see <see cref="TroopGraph"/>), so a recruit is
    /// valued by what it can become.
    /// </summary>
    public static class RecruitPreference
    {
        /// <summary>
        /// Free below the fill ratio threshold (troops / party size limit), which is lower in peace than at war; above it,
        /// Prefer at war and Strict in peace.
        /// </summary>
        public static RecruitMode ModeFor(double fill, bool atWar, double warFreeFill, double peaceFreeFill)
        {
            var threshold = atWar ? warFreeFill : peaceFreeFill;
            if (fill < threshold) return RecruitMode.Free;
            return atWar ? RecruitMode.Prefer : RecruitMode.Strict;
        }

        /// <summary>Per role: how many troops short of the template the party is once it has <c>total + extra</c> troops.</summary>
        public static double[] Deficits(IReadOnlyList<double> templateShares, IReadOnlyList<double> counts, double extra)
        {
            var total = 0d;
            for (var r = 0; r < ArmyTemplates.RoleCount; r++) total += Math.Max(0, counts[r]);
            var d = new double[ArmyTemplates.RoleCount];
            for (var r = 0; r < d.Length; r++) d[r] = templateShares[r] * (total + extra) - Math.Max(0, counts[r]);
            return d;
        }

        /// <summary>Share of a recruit's role vector that falls on roles the party is short of (0..1).</summary>
        public static double FitShare(IReadOnlyList<double> deficits, IReadOnlyList<double> roles)
        {
            var fit = 0d;
            for (var r = 0; r < ArmyTemplates.RoleCount; r++)
            {
                if (deficits[r] > 1e-9) fit += roles[r];
            }

            return fit;
        }

        /// <summary>True when a recruit mostly becomes something the party lacks.</summary>
        public static bool Fits(IReadOnlyList<double> deficits, IReadOnlyList<double> roles, double minFitShare)
            => FitShare(deficits, roles) >= minFitShare - 1e-9;

        /// <summary>Weighted gap a role vector fills: sum of role share times deficit.</summary>
        public static double Score(IReadOnlyList<double> deficits, IReadOnlyList<double> roles)
        {
            var s = 0d;
            for (var r = 0; r < ArmyTemplates.RoleCount; r++) s += roles[r] * deficits[r];
            return s;
        }

        /// <summary>
        /// Index of the upgrade branch that best fills the gaps, or -1 when no branch is clearly better (by more than
        /// <paramref name="margin"/>) than the others, in which case the game's own preference stands.
        /// </summary>
        public static int BestBranch(IReadOnlyList<double> deficits, IReadOnlyList<IReadOnlyList<double>> branchRoles, double margin)
        {
            if (branchRoles == null || branchRoles.Count < 2) return -1;
            var best = -1;
            var bestScore = double.NegativeInfinity;
            var second = double.NegativeInfinity;
            for (var b = 0; b < branchRoles.Count; b++)
            {
                if (branchRoles[b] == null) continue;
                var s = Score(deficits, branchRoles[b]);
                if (s > bestScore)
                {
                    second = bestScore;
                    bestScore = s;
                    best = b;
                }
                else if (s > second)
                {
                    second = s;
                }
            }

            if (best < 0 || double.IsNegativeInfinity(second)) return -1;
            return bestScore - second > margin ? best : -1;
        }
    }
}
