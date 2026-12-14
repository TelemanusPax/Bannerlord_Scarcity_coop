using System;
using System.Collections.Generic;
using HarmonyLib;
using SandBox.GauntletUI;
using SandBox.View.Map;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.MountAndBlade.ViewModelCollection.EscapeMenu;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.SettingsUi
{
    /// <summary>
    /// The in-game settings screen and the ways in (all native, no MCM/UIExtender):
    ///  * main menu: a "Scarcity & Steel" entry (edits this machine's defaults),
    ///  * campaign: an entry in the map's Esc menu and hotkeys (default Ctrl+F10 settings, Ctrl+F9 skill tree,
    ///    Ctrl+F11 control-group presets; the last also works in the party screen).
    ///  * the settings hotkey also works on the main menu and on any campaign screen but a battle or scene (1.7.2): the
    ///    user's co-op client opened neither the Esc entry nor the window with Ctrl+F10, and the log could not say why,
    ///    so a key that does nothing now logs the reason, and every window opened and the Esc entry are logged.
    /// Purely local UI; campaign settings change only through SettingsService (authority only).
    /// </summary>
    public sealed class SettingsUiFeature : Feature
    {
        public const string MainMenuOptionId = "ScarcityAndSteelSettings";

        private static bool _partyHintShown;
        private static string _lastNote;
        private static int _lastNoteTicks;

        public override string Id => "settings-ui";

        public override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            var module = Module.CurrentModule;
            if (module == null || module.GetInitialStateOptionWithId(MainMenuOptionId) != null) return;
            module.AddInitialStateOption(new InitialStateOption(MainMenuOptionId, new TextObject("{=!}Scarcity & Steel"), 9990,
                () => ModScreens.Defer(ModScreens.OpenSettings), () => (false, TextObject.GetEmpty())));
        }

        public override void OnGameEnd(Game game)
        {
            OverlayHost.Close();
            _partyHintShown = false;
            MapEscapeMenuPatch.Logged = false;
        }

        public override void OnApplicationTick(float dt)
        {
            ModScreens.RunDeferred();
            OverlayHost.Tick();
            if (!NetworkRole.HasLocalPlayer) return;
            var top = ScreenManager.TopScreen;
            if (top == null) return;
            var map = top as MapScreen;
            var onMap = map != null && !map.IsEscapeMenuOpened;
            var onParty = top is GauntletPartyScreen;
            if (onParty) ShowPartyHint();
            if (!Hotkeys.Enabled) return;

            // The settings open from the main menu (this machine's settings) and from any campaign screen but a battle
            // or scene: the map, also with its Esc menu open, and the party, inventory, clan or kingdom screens.
            if (Hotkeys.Check(K.UiHotkeySettings, out var typingIn))
            {
                if (typingIn != null) Note("the settings hotkey did nothing: a text field has the keyboard, in " + typingIn);
                else if (OverlayHost.MovieName == ModScreens.SettingsMovie) OverlayHost.Close();
                else if (top is MissionScreen) Note("the settings hotkey did nothing in a battle or scene; it works on the campaign map and in the main menu");
                else if (map != null && map.IsEscapeMenuOpened)
                {
                    map.CloseEscapeMenu();
                    ModScreens.Defer(ModScreens.OpenSettings);
                }
                else
                {
                    ModScreens.OpenSettings();
                }

                return;
            }

            if (!onMap && !onParty) return;
            if (onMap && Hotkeys.Pressed(K.UiHotkeySkillPool)) ModScreens.Toggle(ModScreens.SkillTreeMovie, ModScreens.OpenSkillTree);
            else if (Hotkeys.Pressed(K.UiHotkeyControlGroups)) ModScreens.Toggle(ModScreens.ControlGroupsMovie, ModScreens.OpenControlGroups);
        }

        /// <summary>Logs why a key did nothing, the same reason at most once every 10 seconds.</summary>
        private static void Note(string text)
        {
            var now = Environment.TickCount;
            if (text == _lastNote && unchecked(now - _lastNoteTicks) < 10000) return;
            _lastNote = text;
            _lastNoteTicks = now;
            Log.Info("[settings-ui] " + text + " (screen " + ScreenManager.TopScreen?.GetType().Name + ").");
        }

        /// <summary>
        /// Once per campaign session: tell the player how to reach the presets from the party screen (not needed while
        /// the party screen shows its own "Control groups" button).
        /// </summary>
        private static void ShowPartyHint()
        {
            if (_partyHintShown) return;
            _partyHintShown = true;
            if (!Settings.On(K.ControlGroups) || Settings.On(K.ControlGroupsPartyButton)) return;
            var key = Hotkeys.KeyName(K.UiHotkeyControlGroups);
            if (key == null) return;
            InformationManager.DisplayMessage(new InformationMessage(
                "Scarcity & Steel: press " + key + " to give each troop type and tier its own battle control group."));
        }
    }

    /// <summary>Adds "Scarcity & Steel" to the campaign map's Esc menu (after "Return to the game").</summary>
    [HarmonyPatch(typeof(MapScreen), "GetEscapeMenuItems")]
    internal static class MapEscapeMenuPatch
    {
        /// <summary>Whether this campaign's first Esc menu was logged (reset when the campaign ends).</summary>
        internal static bool Logged;

        private static void Postfix(List<EscapeMenuItemVM> __result)
        {
            try
            {
                if (__result == null || !NetworkRole.HasLocalPlayer || !Hotkeys.Enabled)
                {
                    if (!Logged)
                    {
                        Logged = true;
                        Log.Info("[settings-ui] Esc menu without the Scarcity & Steel entry (" +
                                 (__result == null ? "no item list" : !Hotkeys.Enabled ? "ui.settings_screen.enabled is off" : "no local player") + ").");
                    }

                    return;
                }

                var item = new EscapeMenuItemVM(new TextObject("{=!}Scarcity & Steel"), _ => Open(), "ScarcityAndSteel",
                    () => new Tuple<bool, TextObject>(false, TextObject.GetEmpty()));
                __result.Insert(Math.Min(1, __result.Count), item);
                if (!Logged)
                {
                    Logged = true;
                    Log.Info("[settings-ui] Esc menu: the Scarcity & Steel entry is item 2 of " + __result.Count + " (role " + NetworkRole.Name + ").");
                }
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "Esc menu entry");
            }
        }

        private static void Open()
        {
            try
            {
                MapScreen.Instance?.CloseEscapeMenu();
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "closing the Esc menu");
            }

            ModScreens.Defer(ModScreens.OpenSettings);
        }
    }
}
