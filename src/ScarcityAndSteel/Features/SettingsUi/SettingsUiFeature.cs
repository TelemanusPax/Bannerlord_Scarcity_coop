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
using TaleWorlds.MountAndBlade.ViewModelCollection.EscapeMenu;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.SettingsUi
{
    /// <summary>
    /// The in-game settings screen and the ways in (all native, no MCM/UIExtender):
    ///  * main menu: a "Scarcity & Steel" entry (edits this machine's defaults),
    ///  * campaign: an entry in the map's Esc menu and hotkeys (default Ctrl+F10 settings, Ctrl+F9 skill tree,
    ///    Ctrl+F11 control-group presets; the last also works in the party screen).
    /// Purely local UI; campaign settings change only through SettingsService (authority only).
    /// </summary>
    public sealed class SettingsUiFeature : Feature
    {
        public const string MainMenuOptionId = "ScarcityAndSteelSettings";

        private static bool _partyHintShown;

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
        }

        public override void OnApplicationTick(float dt)
        {
            ModScreens.RunDeferred();
            OverlayHost.Tick();
            if (!NetworkRole.HasLocalPlayer) return;
            var top = ScreenManager.TopScreen;
            if (top == null) return;
            var onMap = top is MapScreen map && !map.IsEscapeMenuOpened;
            var onParty = top is GauntletPartyScreen;
            if (!onMap && !onParty) return;
            if (onParty) ShowPartyHint();
            if (!Hotkeys.Enabled) return;

            if (onMap && Hotkeys.Pressed(K.UiHotkeySettings)) ModScreens.Toggle(ModScreens.SettingsMovie, ModScreens.OpenSettings);
            else if (onMap && Hotkeys.Pressed(K.UiHotkeySkillPool)) ModScreens.Toggle(ModScreens.SkillTreeMovie, ModScreens.OpenSkillTree);
            else if (Hotkeys.Pressed(K.UiHotkeyControlGroups)) ModScreens.Toggle(ModScreens.ControlGroupsMovie, ModScreens.OpenControlGroups);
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
        private static void Postfix(List<EscapeMenuItemVM> __result)
        {
            try
            {
                if (__result == null || !NetworkRole.HasLocalPlayer || !Hotkeys.Enabled) return;
                var item = new EscapeMenuItemVM(new TextObject("{=!}Scarcity & Steel"), _ => Open(), "ScarcityAndSteel",
                    () => new Tuple<bool, TextObject>(false, TextObject.GetEmpty()));
                __result.Insert(Math.Min(1, __result.Count), item);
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
