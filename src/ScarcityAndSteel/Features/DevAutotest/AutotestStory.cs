using System;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_story: the run starts the game's story campaign instead of a sandbox one, with its tutorial skipped, for
    /// what is different there (the Merchant's Guild on the story's own training field). The mod has no reference to the
    /// StoryMode module, which co-op doesn't load, so its types are found by name.
    /// </summary>
    internal static class AutotestStory
    {
        internal static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_story");

        /// <summary>Presses the main menu's "Campaign": StoryMode loads its own data only for a campaign it started itself.</summary>
        internal static void Start()
        {
            var type = AccessTools.TypeByName("StoryMode.View.StoryModeViewSubModule") ?? throw new InvalidOperationException("the StoryMode module isn't loaded");
            var module = Module.CurrentModule.CollectSubModules().First(each => each.GetType() == type);
            AccessTools.Method(type, "StartGame").Invoke(module, null);
        }

        /// <summary>During character creation: the campaign then starts on the map and not in the training field's mission.</summary>
        internal static void SkipTutorialMission()
        {
            var type = AccessTools.TypeByName("StoryMode.GameComponents.CampaignBehaviors.TrainingFieldCampaignBehavior");
            foreach (var behavior in Campaign.Current.CampaignBehaviorManager.GetBehaviors<CampaignBehaviorBase>())
            {
                if (behavior.GetType() == type) AccessTools.Field(type, "SkipTutorialMission").SetValue(behavior, true);
            }
        }

        /// <summary>On the map: ends the tutorial as "Skip tutorial" does, which lifts its limits on where the party may go.</summary>
        internal static void EndTutorial()
        {
            var manager = AccessTools.Property(AccessTools.TypeByName("StoryMode.StoryModeManager"), "Current").GetValue(null);
            var line = AccessTools.Property(manager.GetType(), "MainStoryLine").GetValue(manager);
            AccessTools.Method(line.GetType(), "CompleteTutorialPhase").Invoke(line, new object[] { true });
            Log.Info("[autotest] story campaign: the tutorial is skipped.");
        }
    }
}
