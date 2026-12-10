using System;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Ammunition
{
    /// <summary>
    /// Player-facing wording for Ammunition Supplies (messages, tooltips, sns.status). The unit is the supply: by
    /// default one supply is one soldier's full load. Pure and deterministic.
    /// </summary>
    public static class AmmoText
    {
        /// <summary>A number with at most two decimals, invariant culture: 1, 0.5, 2.25.</summary>
        public static string Number(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) value = 0;
            var rounded = Math.Round(value, 2, MidpointRounding.AwayFromZero);
            if (rounded == 0) rounded = 0; // no "-0"
            return rounded.ToString("0.##", CultureInfo.InvariantCulture);
        }

        /// <summary>"1 supply", "3 supplies", "0.5 supplies".</summary>
        public static string Supplies(double count)
        {
            var n = Number(count);
            return n == "1" ? "1 supply" : n + " supplies";
        }

        /// <summary>The item's description, for its tooltip: "One supply fills one soldier's quivers."</summary>
        public static string Description(double soldiersPerSupply)
        {
            if (double.IsNaN(soldiersPerSupply) || soldiersPerSupply <= 0) return "Fills soldiers' quivers.";
            var n = Number(soldiersPerSupply);
            return n == "1" ? "One supply fills one soldier's quivers." : "One supply fills the quivers of " + n + " soldiers.";
        }

        /// <summary>
        /// The after-battle message of the player's party: what was shot (in supplies), whether part came back, the
        /// whole supplies used up, what is left and the fraction carried over to the next battle.
        /// </summary>
        public static string BattleReport(double suppliesShot, bool measured, bool won, bool leftEarly, int usedUp, int left, double owed)
        {
            var sb = new StringBuilder("Ammunition: ");
            if (leftEarly) sb.Append("you left the battle before it ended; ");
            sb.Append("about ").Append(Supplies(suppliesShot)).Append(" shot");
            if (!measured) sb.Append(" (estimated)");
            sb.Append(won ? ", part recovered from the field" : ", nothing recovered");
            sb.Append("; ").Append(Supplies(Math.Max(0, usedUp))).Append(" used up, ").Append(Math.Max(0, left)).Append(" left");
            if (owed > 0) sb.Append(" (").Append(Number(owed)).Append(" of a supply carried over)");
            return sb.Append('.').ToString();
        }
    }
}
