using System;
using HarmonyLib;
using SandBox.AdvancedStartOptions;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Starts
{
    /// <summary>
    /// Every start on the new-campaign screen can be picked (DECISIONS RE42). The game greys out the king, vassal and
    /// mercenary starts (and the naval DLC's fleet admiral) until a campaign has reached that stage once, a flag kept in
    /// the player's game config. <see cref="UnlockStartTypePatch"/> answers "not disabled" for the screen's start list
    /// instead; it never writes the config, so switching the feature off brings the game's locks back. The game applies
    /// the chosen start as usual and does not check the lock again. Single-player: Coop's joiners create their
    /// characters without this screen, and a Coop host's single-player hero is not the one the host plays.
    /// </summary>
    public sealed class UnlockStartsFeature : Feature
    {
        internal const string FeatureId = "economy.starts";

        public override string Id => FeatureId;

        public override string ToggleKey => K.EconomyStartsUnlock;

        public override string Describe() => "every sandbox start selectable on the new-campaign screen";
    }

    /// <summary>
    /// The new-campaign screen asks each list option whether an entry is disabled (true greys it out with a reason).
    /// For the "StartType" list the answer becomes "enabled"; every other list (world scenarios, kingdoms) keeps its
    /// own conditions.
    /// </summary>
    [HarmonyPatch(typeof(ListAdvancedStartOption), nameof(ListAdvancedStartOption.GetItemCondition))]
    internal static class UnlockStartTypePatch
    {
        internal const string StartTypeOptionId = "StartType";

        private static void Postfix(ListAdvancedStartOption __instance, ref bool __result, ref TextObject disabledText)
        {
            if (!__result) return;
            try
            {
                if (!Settings.On(K.EconomyStartsUnlock) || __instance == null || __instance.StringId != StartTypeOptionId) return;
                __result = false;
                disabledText = null;
            }
            catch (Exception ex)
            {
                Log.Error(UnlockStartsFeature.FeatureId, ex, "start list condition");
            }
        }
    }
}
