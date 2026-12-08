using System;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Cavalry;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Cavalry
{
    /// <summary>
    /// Charge impact: postfix on the game's horse-charge blow magnitude (private static
    /// MissionCombatMechanicsHelper.ComputeBlowMagnitudeFromHorseCharge, magnitude = speed² × squareness × charge
    /// damage). A galloping horse is treated as "speed factor" times faster, so the magnitude is multiplied by the
    /// factor squared, ramped in by the horse's own speed. Deterministic: depends only on the hit's inputs.
    /// The hit is computed on the machine that controls the horse (Coop routes the result to the victim's owner).
    /// </summary>
    [HarmonyPatch]
    internal static class ChargeImpactPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(MissionCombatMechanicsHelper), "ComputeBlowMagnitudeFromHorseCharge");
        }

        private static void Postfix(Vec2 attackerAgentVelocity, ref float baseMagnitude, ref float specialMagnitude)
        {
            try
            {
                if (!Settings.On(K.CavImpact)) return;
                var mult = ChargeImpact.MagnitudeMultiplier(attackerAgentVelocity.Length, Settings.Float(K.CavImpactSpeedFactor),
                    Settings.Float(K.CavImpactMinSpeed), Settings.Float(K.CavImpactGallopSpeed));
                if (mult == 1f) return;
                baseMagnitude *= mult;
                specialMagnitude *= mult;
            }
            catch (Exception ex)
            {
                Log.Error(CavalryIds.Impact, ex);
            }
        }
    }
}
