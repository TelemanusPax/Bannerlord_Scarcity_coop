using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ViewModelCollection.CharacterDeveloper;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// HeroDeveloper.GetFocusFactor (called by AddSkillXp for every skill XP gain) computes the learning rate without
    /// telling the model which hero it is for; note the hero so "no learning-rate decay" can apply to player-like
    /// heroes only. Postfix-free: the result itself is untouched.
    /// </summary>
    [HarmonyPatch(typeof(HeroDeveloper), nameof(HeroDeveloper.GetFocusFactor))]
    internal static class GetFocusFactorContextPatch
    {
        private static void Prefix(HeroDeveloper __instance, out Hero __state)
        {
            __state = SkillContext.LearningHero;
            try
            {
                SkillContext.LearningHero = __instance?.Hero;
            }
            catch
            {
                // never let context bookkeeping break XP gains
            }
        }

        private static Exception Finalizer(Exception __exception, Hero __state)
        {
            SkillContext.LearningHero = __state;
            return __exception;
        }
    }

    /// <summary>
    /// HeroDeveloper.ChangeSkillLevel is "+N levels" (character creation, child education, cheats). It works by adding
    /// XP through AddSkillXp, which would (a) be multiplied by the clan XP boost and (b) for pooled heroes either be
    /// swallowed by the pool or eat the XP the pool already holds. While it runs no boost applies; for pooled heroes
    /// the levels are granted directly at the curve's cost on top of the XP the skill holds (via the same synchronised
    /// primitives vanilla uses). The original is skipped only in that pooled case.
    /// </summary>
    [HarmonyPatch(typeof(HeroDeveloper), nameof(HeroDeveloper.ChangeSkillLevel))]
    internal static class ChangeSkillLevelPatch
    {
        private static bool Prefix(HeroDeveloper __instance, SkillObject skill, int changeAmount, bool shouldNotify)
        {
            SkillContext.EnterLevelGrant();
            try
            {
                if (changeAmount <= 0 || skill == null || __instance?.Hero == null) return true;
                if (!Settings.On(K.SkillsPool) || !PlayerHeroes.IsPlayerLike(__instance.Hero)) return true;
                return !SkillPoolService.GrantLevels(__instance, skill, changeAmount, shouldNotify);
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "ChangeSkillLevel");
                return true;
            }
        }

        private static Exception Finalizer(Exception __exception)
        {
            SkillContext.ExitLevelGrant();
            return __exception;
        }
    }

    /// <summary>Character screen: the learning rate shown for player-like heroes must match the one used.</summary>
    [HarmonyPatch(typeof(SkillVM), nameof(SkillVM.RefreshWithCurrentValues))]
    internal static class SkillVmLearningRatePatch
    {
        private static readonly AccessTools.FieldRef<SkillVM, CharacterDeveloperHeroItemVM> HeroItem =
            AccessTools.FieldRefAccess<SkillVM, CharacterDeveloperHeroItemVM>("_heroItem");

        private static void Prefix(SkillVM __instance, out Hero __state)
        {
            __state = SkillContext.LearningHero;
            try
            {
                SkillContext.LearningHero = HeroItem(__instance)?.Hero;
            }
            catch
            {
                // display only
            }
        }

        private static Exception Finalizer(Exception __exception, Hero __state)
        {
            SkillContext.LearningHero = __state;
            return __exception;
        }
    }

    /// <summary>
    /// Character screen cosmetics for skills past vanilla's range: a pooled skill can hold more XP than its next level
    /// needs (the bar would pass 100 %), and the skill bar's scale is fixed at 300.
    /// </summary>
    [HarmonyPatch(typeof(SkillVM), nameof(SkillVM.InitializeValues))]
    internal static class SkillVmDisplayPatch
    {
        private static void Postfix(SkillVM __instance)
        {
            try
            {
                if (__instance == null) return;
                if (__instance.ProgressPercentage > 100) __instance.ProgressPercentage = 100;
                if (__instance.ProgressPercentage < 0) __instance.ProgressPercentage = 0;
                if (__instance.Level > __instance.MaxLevel) __instance.MaxLevel = __instance.Level;
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "SkillVM.InitializeValues");
            }
        }
    }
}
