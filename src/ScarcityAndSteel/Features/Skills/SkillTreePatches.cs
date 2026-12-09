using System;
using HarmonyLib;
using SandBox.View.Map;
using SandBox.View.Map.Navigation.NavigationElements;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// The campaign map's C key (MapScreen.TickNavigationInput calls this) opens the skill tree instead of the game's
    /// character screen when skills.tree.replace_character_screen is on (<see cref="SkillTreeScreen.TryRedirect"/>).
    /// </summary>
    [HarmonyPatch(typeof(MapScreen), "OpenCharacterDevelopmentScreen")]
    internal static class MapCharacterKeyPatch
    {
        private static bool Prefix() => !SkillTreeScreen.TryRedirect(null);
    }

    /// <summary>
    /// The navigation bar's character button (map bar, and the party, inventory, clan ... screens with their C key):
    /// after the game's own checks (permission, unsaved changes) and its switch back to the map, this method pushes the
    /// character screen; the skill tree opens instead when skills.tree.replace_character_screen is on.
    /// </summary>
    [HarmonyPatch(typeof(CharacterDeveloperNavigationElement), "OpenCharacterDeveloperScreenAction", new Type[0])]
    internal static class NavigationCharacterPatch
    {
        private static bool Prefix() => !SkillTreeScreen.TryRedirect(null);
    }

    /// <summary>The same for a given hero (the navigation element opened with a hero parameter).</summary>
    [HarmonyPatch(typeof(CharacterDeveloperNavigationElement), "OpenCharacterDeveloperScreenAction", new[] { typeof(Hero) })]
    internal static class NavigationCharacterForHeroPatch
    {
        private static bool Prefix(Hero hero) => !SkillTreeScreen.TryRedirect(hero);
    }

    /// <summary>
    /// The character button's alert on a character level-up exists to say "attribute and focus points to spend".
    /// With the flat learning rate those points do nothing, so the level-up no longer raises it
    /// (skills.tree.hide_level_up_alert). The game's other reason for the alert, perks ready to pick
    /// (OnHeroGainedSkill), is untouched.
    /// </summary>
    [HarmonyPatch(typeof(ViewDataTrackerCampaignBehavior), "OnHeroLevelledUp")]
    internal static class LevelUpAlertPatch
    {
        private static bool Prefix(Hero hero)
        {
            try
            {
                return !(Settings.On(K.SkillsTreeHideLevelUpAlert) && hero != null && hero == Hero.MainHero
                         && SnsCharacterDevelopmentModel.FlatLearningFor(hero));
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "level-up alert");
                return true;
            }
        }
    }
}
