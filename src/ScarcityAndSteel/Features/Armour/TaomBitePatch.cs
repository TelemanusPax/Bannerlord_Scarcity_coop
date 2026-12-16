using System;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Armour
{
    /// <summary>
    /// The wargs and spiders of Tales from the Age of Men bite with a rule of their own, made for the game's armour values: a point
    /// of armour takes a point off the bite. With this mod's armour a knight would not feel them at all, so a bite meets
    /// the armour TAOM reckons with (DECISIONS ME11). Only these two attacks ask TAOM's agent for armour this way.
    /// </summary>
    [HarmonyPatch]
    internal static class TaomBitePatch
    {
        private const string AgentAdapter = "TAOM.Adapters.AgentAdapter";
        private const string Without = "wargs and spiders hardly hurt men in good armour";

        private static MethodBase _target;
        private static MethodInfo _agent;

        private static bool Prepare()
        {
            if (!GameWorld.MiddleEarth) return false;
            if (_target == null) _target = TaomMethods.Find(AgentAdapter, "GetBaseArmorEffectivenessForBodyPart", Without);
            if (_agent == null) _agent = TaomMethods.Find(AgentAdapter, "GetUnderlyingAgent", Without) as MethodInfo;
            return _target != null && _agent != null;
        }

        private static MethodBase TargetMethod() => _target;

        private static void Postfix(object __instance, ref int __result)
        {
            try
            {
                if (__result <= 0 || !Settings.On(K.Armour)) return;
                if (_agent.Invoke(__instance, null) is Agent agent && agent.IsHuman)
                    __result = (int)(__result * ArmourApplier.VanillaBodyShare(agent.SpawnEquipment));
            }
            catch (Exception ex)
            {
                Log.Error(ArmourFeature.FeatureId, ex, "armour against a bite");
            }
        }
    }
}
