using System.Collections.Generic;
using ScarcityAndSteel.Core.Army;

namespace ScarcityAndSteel.Core.Tactics
{
    /// <summary>What a commander knows about the battle, measured by the mission side.</summary>
    public struct TacticSituation
    {
        /// <summary>Seconds since the plan took over.</summary>
        public double ElapsedSeconds;

        /// <summary>Share (0..1) of the enemy troops that entered the battle and are now dead, unconscious or fled.</summary>
        public double EnemyLossFraction;

        /// <summary>Own active troops / enemy active troops now.</summary>
        public double OwnToEnemyRatio;

        /// <summary>The same ratio when the plan took over.</summary>
        public double StartOwnToEnemyRatio;
    }

    /// <summary>Thresholds from the settings, in plain units.</summary>
    public struct TacticThresholds
    {
        public double CommitEnemyLossPercent;
        public double CommitSeconds;
        public double AssaultEnemyLossPercent;
        public double AssaultSeconds;
        public double FallbackRatio;
    }

    /// <summary>
    /// Phase logic of a template plan. Opening -> Commit -> Assault, each step taken when the enemy has lost enough
    /// troops or enough time has passed (both scaled by the plan's CommitScale). Fallback (sticky) hands the team back
    /// to the vanilla tactics when it is clearly losing, so the game's own retreat logic can work.
    /// </summary>
    public static class TacticBrain
    {
        /// <summary>
        /// Weight returned to the vanilla tactic selection while a plan is active. Vanilla field-battle tactics weigh
        /// about 0..2 and a challenger must beat the current tactic by 50 %, so 5 keeps the plan in charge.
        /// </summary>
        public const float PlanWeight = 5f;

        public static TacticPhase NextPhase(TacticPlan plan, TacticPhase current, TacticSituation s, TacticThresholds t)
        {
            if (current == TacticPhase.Fallback) return TacticPhase.Fallback;
            if (s.OwnToEnemyRatio < t.FallbackRatio && s.OwnToEnemyRatio < s.StartOwnToEnemyRatio) return TacticPhase.Fallback;

            var scale = plan?.CommitScale ?? 1;
            var phase = current;
            if (phase == TacticPhase.Opening &&
                Reached(s, t.CommitEnemyLossPercent * scale, t.CommitSeconds * scale))
            {
                phase = TacticPhase.Commit;
            }

            if (phase == TacticPhase.Commit &&
                Reached(s, t.AssaultEnemyLossPercent * scale, t.AssaultSeconds * scale))
            {
                phase = TacticPhase.Assault;
            }

            return phase;
        }

        /// <summary>Weight for the vanilla tactic choice: the plan's weight while active, 0 otherwise.</summary>
        public static float Weight(bool planResolved, TacticPhase phase)
        {
            return planResolved && phase != TacticPhase.Fallback ? PlanWeight : 0f;
        }

        private static bool Reached(TacticSituation s, double lossPercent, double seconds)
        {
            var loss = lossPercent / 100;
            if (loss > 1) loss = 1;
            return s.EnemyLossFraction >= loss || s.ElapsedSeconds >= seconds;
        }
    }

    /// <summary>Which template a commander fights with.</summary>
    public static class TacticSelector
    {
        /// <summary>
        /// The commander's culture template closest (L1) to the army actually on the field; ties go to the first
        /// template in spec order. Cultures without templates get the closest template of any culture when
        /// <paramref name="allowOtherCultures"/> is true, otherwise null (vanilla tactics).
        /// </summary>
        public static ArmyTemplate Select(string cultureId, IReadOnlyList<double> composition, bool allowOtherCultures)
        {
            var own = ArmyTemplates.Closest(cultureId, composition);
            if (own != null || !allowOtherCultures) return own;

            ArmyTemplate best = null;
            var bestDistance = double.MaxValue;
            foreach (var t in ArmyTemplates.All)
            {
                var d = ArmyTemplates.Distance(t, composition);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = t;
                }
            }

            return best;
        }

        /// <summary>Role of one soldier for the composition count.</summary>
        public static TroopRole RoleOf(bool mounted, bool hasBow, bool hasCrossbow)
        {
            if (mounted) return hasBow || hasCrossbow ? TroopRole.HorseArcher : TroopRole.Cavalry;
            if (hasCrossbow) return TroopRole.Crossbow;
            return hasBow ? TroopRole.Archer : TroopRole.Infantry;
        }
    }
}
