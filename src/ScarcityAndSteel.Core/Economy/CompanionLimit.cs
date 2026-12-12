using System;

namespace ScarcityAndSteel.Core.Economy
{
    /// <summary>
    /// Companion limit of a player's clan (1.5.0, DECISIONS RE41).
    ///
    /// Vanilla (DefaultClanTierModel.GetCompanionLimit, v1.5.7 IL): clan tier + 3, plus the clan leader's Leadership
    /// perk We Pledge Our Swords and Charm perk Camaraderie. The mod multiplies that whole limit, so at 5 every clan tier
    /// adds 5 companions instead of 1: 15 at tier 0, 20 at tier 1 ... 45 at tier 6, perks included.
    /// </summary>
    public static class CompanionLimit
    {
        /// <summary>The scaled limit: never below vanilla; a multiplier that is not a number of at least 1 keeps vanilla.</summary>
        public static int Scaled(int vanilla, double multiplier)
        {
            if (vanilla <= 0) return vanilla;
            if (double.IsNaN(multiplier) || double.IsInfinity(multiplier) || multiplier <= 1) return vanilla;
            var scaled = Math.Round(vanilla * multiplier, MidpointRounding.AwayFromZero);
            return scaled >= int.MaxValue ? int.MaxValue : Math.Max(vanilla, (int)scaled);
        }
    }
}
