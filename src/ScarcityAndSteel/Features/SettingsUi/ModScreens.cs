using System;
using ScarcityAndSteel.Features.ControlGroups;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.SettingsUi
{
    /// <summary>
    /// Opens the mod's three windows (settings, skill tree, control groups: Gauntlet movies in module/ScarcityAndSteel/GUI/Prefabs) through
    /// <see cref="OverlayHost"/>. Opening from a menu click is deferred to the next frame so the menu that was
    /// clicked finishes its own event handling first.
    /// </summary>
    internal static class ModScreens
    {
        public const string SettingsMovie = "SnsSettings";
        public const string SkillTreeMovie = "SnsSkillTree";
        public const string ControlGroupsMovie = "SnsControlGroups";

        private static Action _deferred;

        public static void Defer(Action action) => _deferred = action;

        /// <summary>Runs the action queued by <see cref="Defer"/> (called every frame).</summary>
        public static void RunDeferred()
        {
            var action = _deferred;
            if (action == null) return;
            _deferred = null;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "opening a window");
            }
        }

        /// <summary>Closes the window if it is the one shown, otherwise opens it (hotkeys).</summary>
        public static void Toggle(string movieName, Action open)
        {
            if (OverlayHost.MovieName == movieName) OverlayHost.Close();
            else open();
        }

        public static void OpenSettings()
        {
            var screen = TaleWorlds.ScreenSystem.ScreenManager.TopScreen?.GetType().Name;
            var opened = false;
            try
            {
                opened = OverlayHost.Open(SettingsMovie, new SettingsVM(() => Defer(OpenSkillTree), () => Defer(OpenControlGroups)));
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "building the settings window");
            }

            Log.Info("[settings-ui] settings window " + (opened ? "opened" : "could not open") + " on " + (screen ?? "no screen") +
                     " (" + (SettingsService.InCampaign ? "campaign, role " + NetworkRole.Name : "main menu") + ").");
        }

        /// <summary>The skill tree (SkillTreeScreen opens it: perk icons, character alert, Classic view).</summary>
        public static void OpenSkillTree() => SkillTreeScreen.Open(null, false);

        public static void OpenControlGroups()
        {
            if (Campaign.Current == null || MobileParty.MainParty == null)
            {
                Tell("Control-group presets are available in a campaign.");
                return;
            }

            OverlayHost.Open(ControlGroupsMovie, new ControlGroupVM());
        }

        private static void Tell(string text)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage("Scarcity & Steel: " + text));
            }
            catch
            {
                // UI not ready
            }
        }
    }
}
