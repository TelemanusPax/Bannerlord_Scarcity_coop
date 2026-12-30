namespace ScarcityAndSteel.Core.Settings
{
    // Owner: skills & UI work package. The in-game settings screen and the mod's hotkeys.
    // Everything in this area is personal: the game reads it from this machine's local defaults, never from the
    // campaign, and the settings screen always saves it there (also inside a campaign and on co-op clients), so co-op
    // players each keep their own keys. Choice index 0 of every hotkey means "no hotkey"; the other entries are key
    // names the game resolves by name (InputKey.F5 .. InputKey.F12).
    public static partial class K
    {
        public const string UiSettingsScreen = "ui.settings_screen.enabled";
        public const string UiHotkeyModifier = "ui.hotkey_modifier";
        public const string UiHotkeySettings = "ui.hotkey_settings";
        public const string UiHotkeySkillPool = "ui.hotkey_skill_pool";
        public const string UiHotkeyControlGroups = "ui.hotkey_control_groups";
        public const string UiHotkeyGovernance = "ui.hotkey_governance";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterInterface()
        {
            const string a = AreaNames.Interface;
            var keys = new[] { "Off", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12" };
            Bool(a, K.UiSettingsScreen, true, "Settings screen and hotkeys",
                "Shows the Scarcity & Steel entry in the campaign's Esc menu and enables the hotkeys below. The main-menu entry always stays, so this can be switched back on. Personal: saved on this machine only.");
            Choice(a, K.UiHotkeyModifier, 1, new[] { "None", "Ctrl", "Alt", "Shift" }, "Hotkey modifier",
                "Key to hold together with the hotkeys below. Personal: saved on this machine only.");
            Choice(a, K.UiHotkeySettings, 6, keys, "Hotkey: settings screen",
                "Opens this settings screen: in the main menu, on the campaign map (also with its Esc menu open) and on the party, inventory, clan and kingdom screens; not in battles. Personal: saved on this machine only.");
            Choice(a, K.UiHotkeySkillPool, 5, keys, "Hotkey: skill tree",
                "Opens the skill tree on the campaign map (skills, perks and the skill XP pool of your clan's heroes). Personal: saved on this machine only.");
            Choice(a, K.UiHotkeyControlGroups, 7, keys, "Hotkey: control-group presets",
                "Opens the control-group preset editor in the party screen or on the campaign map. Personal: saved on this machine only.");
            Choice(a, K.UiHotkeyGovernance, 3, keys, "Hotkey: governance",
                "Opens the Governance window on the campaign map: the settlement you are in (or your realm when you are in none), with approval, taxes, food and your realm's wars. Personal: saved on this machine only.");
            Choice(a, K.UiHotkeyChronicle, 4, keys, "Hotkey: the Chronicle",
                "Opens the Chronicle of Calradia on the campaign map: the campaign's history year by year, its great battles, the lords with a name, your rivals and the realms. Personal: saved on this machine only.");
            Bool(a, K.UiBattleCard, true, "Title card before battles",
                "Shows the name of the battle, both commanders and both armies for a few seconds when a large battle or a battle against a rival begins, with the rival's words to you. It takes no input. Needs the Chronicle (legends.enabled). Personal: saved on this machine only.");
            Bool(a, K.UiNewYear, true, "Celebrate the new year",
                "On the first day of every campaign year: fireworks over the map for a few seconds, and what the old year will be remembered as. Needs the Chronicle (legends.enabled). Personal: saved on this machine only.");
            Choice(a, K.UiHotkeyWarTable, 2, keys, "Hotkey: the War Table",
                "Opens the War Table on the campaign map: where the Ashen Host stands, its lords, the relics and the beacons. Personal: saved on this machine only.");
            Choice(a, K.UiAshenFire, 2, new[] { "Off", "Some", "All" }, "Fire of the Ashen Host",
                "How much fire is drawn on the map and in battles against the Ashen Host. Some: about a third of the flames and no lights, for slower PCs. Off: no flames and no smoke in the air. Personal: saved on this machine only.");
            Choice(a, K.UiHornKey, 3, new[] { "Off", "H", "I", "J", "K", "N", "U" }, "Key in battle: the Horn of Ash",
                "Sounds the Horn of Ash in battle, if your character carries it. Personal: saved on this machine only.");
        }
    }
}
