using System;
using System.Collections.Generic;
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
        // Key names parsed once (they are checked every frame; DECISIONS PF4). Main thread only.
        private static readonly Dictionary<string, InputKey> ParsedKeys = new Dictionary<string, InputKey>(StringComparer.Ordinal);

        public static bool Enabled => SettingsService.LocalDefaults.GetBool(K.UiSettingsScreen);

        /// <summary>True on the frame the configured key (with its modifier) goes down, unless a text field has the keyboard.</summary>
        public static bool Pressed(string settingKey) => Check(settingKey, out var typingIn) && typingIn == null;

        /// <summary>
        /// True on the frame the configured key (with its modifier) goes down. <paramref name="typingIn"/> names the
        /// focused layer when a text field has the keyboard: the key is then meant for that field, not for the mod.
        /// </summary>
        public static bool Check(string settingKey, out string typingIn)
        {
            typingIn = null;
            try
            {
                if (!Enabled || !TryGetKey(settingKey, out var key)) return false;
                if (!Input.IsKeyPressed(key) || !ModifierDown(SettingsService.LocalDefaults.GetInt(K.UiHotkeyModifier))) return false;
                var focused = ScreenManager.FocusedLayer;
                if (focused != null && focused.IsFocusedOnInput())
                {
                    typingIn = (string.IsNullOrEmpty(focused.Name) ? "a layer" : focused.Name) + " (" + focused.GetType().Name + ")";
                }

                return true;
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "hotkey " + settingKey);
                return false;
            }
        }

        /// <summary>"Press Ctrl+F9 to open the skill tree." or how to reach it without a hotkey.</summary>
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
            var name = def.Choices[index];
            if (!ParsedKeys.TryGetValue(name, out key))
            {
                if (!Enum.TryParse(name, false, out key)) key = InputKey.Invalid;
                ParsedKeys[name] = key;
            }

            return key != InputKey.Invalid;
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
