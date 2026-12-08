using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.InputSystem;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.SettingsUi
{
    /// <summary>
    /// The mod's hotkeys. Personal preferences, so they come from this machine's local defaults (main-menu settings),
    /// never from the campaign (in co-op that would be the host's choice).
    /// </summary>
    internal static class Hotkeys
    {
        public static bool Enabled => SettingsService.LocalDefaults.GetBool(K.UiSettingsScreen);

        /// <summary>True on the frame the configured key (with its modifier) goes down.</summary>
        public static bool Pressed(string settingKey)
        {
            try
            {
                if (!Enabled || !TryGetKey(settingKey, out var key)) return false;
                if (!Input.IsKeyPressed(key)) return false;
                if (ScreenManager.FocusedLayer != null && ScreenManager.FocusedLayer.IsFocusedOnInput()) return false; // typing
                return ModifierDown(SettingsService.LocalDefaults.GetInt(K.UiHotkeyModifier));
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "hotkey " + settingKey);
                return false;
            }
        }

        /// <summary>"Press Ctrl+F9 to open the Skill pool." or how to reach it without a hotkey.</summary>
        public static string Describe(string settingKey, string what)
        {
            var name = KeyName(settingKey);
            return name != null
                ? "Press " + name + " on the campaign map to open the " + what + "."
                : "Open the " + what + " from the Esc menu (Scarcity & Steel).";
        }

        public static string KeyName(string settingKey)
        {
            if (!Enabled || !TryGetKey(settingKey, out var key)) return null;
            var modifier = SettingsService.LocalDefaults.GetInt(K.UiHotkeyModifier);
            var prefix = modifier == 1 ? "Ctrl+" : modifier == 2 ? "Alt+" : modifier == 3 ? "Shift+" : string.Empty;
            return prefix + key;
        }

        private static bool TryGetKey(string settingKey, out InputKey key)
        {
            key = InputKey.Invalid;
            var def = SettingsCatalog.Find(settingKey);
            if (def == null) return false;
            var index = SettingsService.LocalDefaults.GetInt(settingKey);
            if (index <= 0 || index >= def.Choices.Count) return false;
            return Enum.TryParse(def.Choices[index], false, out key) && key != InputKey.Invalid;
        }

        private static bool ModifierDown(int modifier)
        {
            switch (modifier)
            {
                case 1:
                    return Input.IsKeyDown(InputKey.LeftControl) || Input.IsKeyDown(InputKey.RightControl);
                case 2:
                    return Input.IsKeyDown(InputKey.LeftAlt) || Input.IsKeyDown(InputKey.RightAlt);
                case 3:
                    return Input.IsKeyDown(InputKey.LeftShift) || Input.IsKeyDown(InputKey.RightShift);
                default:
                    return true;
            }
        }
    }
}
