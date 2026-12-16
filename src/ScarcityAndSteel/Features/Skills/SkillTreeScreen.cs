using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// Opening and closing the skill tree window (movie <see cref="ModScreens.SkillTreeMovie"/>, an overlay on the
    /// campaign map through <see cref="OverlayHost"/>):
    ///  * ways in: the skill tree hotkey, the settings screen's button, and with skills.tree.replace_character_screen
    ///    the game's own character screen openers on the map (C key, the map bar's character button, the navigation
    ///    bar of the party, inventory and clan screens; <see cref="SkillTreeOpenPatches"/>). Missions (towns, arenas)
    ///    keep the game's character screen;
    ///  * the perk icons are the game's own sprites (category ui_characterdeveloper): loaded while the window is open
    ///    unless something else already had them loaded;
    ///  * like the game's character screen it clears the character button's alert when it opens (and when it closes,
    ///    since buying levels in the window can raise it again);
    ///  * the character window key (C unless rebound) closes it again;
    ///  * "Classic view" closes it and opens the game's own character screen for the same hero (attributes, focus,
    ///    perks the vanilla way; in co-op Coop sends that screen's changes to the host);
    ///  * "Career" (Middle-earth) closes it and opens TAOM's career screen (<see cref="TaomCareer"/>).
    /// Purely local UI.
    /// </summary>
    internal static class SkillTreeScreen
    {
        private const string PerkSpriteCategory = "ui_characterdeveloper";

        /// <summary>TaleWorlds.MountAndBlade.GameKeyDefinition.CharacterWindow (the map's C key).</summary>
        private const int CharacterWindowKeyId = 37;

        private static SpriteCategory _loadedSprites;
        private static InputKey _characterKey = InputKey.Invalid;
        private static bool _keyPressedWhileOpen;

        public static bool IsOpen => OverlayHost.MovieName == ModScreens.SkillTreeMovie;

        /// <summary>The game's character screen can be opened from the window (a living main hero, a local player).</summary>
        public static bool CanOpenClassic
            => NetworkRole.HasLocalPlayer && Campaign.Current != null && Hero.MainHero != null && Hero.MainHero.IsAlive;

        /// <summary>
        /// Opens the window on <paramref name="hero"/> (null: the player's character). When it can't be shown and
        /// <paramref name="classicIfFailed"/> is set (it replaced the game's screen), the game's screen opens instead.
        /// </summary>
        public static bool Open(Hero hero, bool classicIfFailed)
        {
            if (Campaign.Current == null || Hero.MainHero == null)
            {
                Tell("The skill tree is available in a campaign.");
                return false;
            }

            OverlayHost.Close(); // first, so a window closing now doesn't unload the sprites loaded below
            LoadSprites();
            var opened = false;
            try
            {
                opened = OverlayHost.Open(ModScreens.SkillTreeMovie, new SkillTreeVM(hero), OnClosed);
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "opening the skill tree");
            }

            if (opened)
            {
                _characterKey = FindCharacterKey();
                _keyPressedWhileOpen = false;
                ClearCharacterAlert();
                return true;
            }

            UnloadSprites();
            if (classicIfFailed && CanOpenClassic) PushClassic(hero);
            else Tell("The skill tree couldn't be opened (see the Scarcity & Steel log).");
            return false;
        }

        /// <summary>"Classic view": the game's own character screen for the hero, opened on the next frame.</summary>
        public static void OpenClassic(Hero hero)
        {
            if (!CanOpenClassic) return;
            OverlayHost.Close();
            ModScreens.Defer(() => PushClassic(hero));
        }

        /// <summary>TAOM's career screen can be opened from the window (Middle-earth only).</summary>
        public static bool CanOpenCareer => CanOpenClassic && TaomCareer.Available;

        /// <summary>"Career": TAOM's screen for the player's career, opened on the next frame.</summary>
        public static void OpenCareer()
        {
            if (!CanOpenCareer) return;
            OverlayHost.Close();
            ModScreens.Defer(TaomCareer.Open);
        }

        /// <summary>
        /// The game is about to open its character screen on the map: open the skill tree instead (next frame, after
        /// the screen change the game makes first) when skills.tree.replace_character_screen is on. False: let the game
        /// open its screen.
        /// </summary>
        public static bool TryRedirect(Hero hero)
        {
            try
            {
                if (!Settings.On(K.SkillsTreeReplaceCharacterScreen) || !NetworkRole.HasLocalPlayer) return false;
                if (Campaign.Current == null || Hero.MainHero == null || !Hero.MainHero.IsAlive) return false;
                ModScreens.Defer(() => Open(hero, true));
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "opening the skill tree instead of the character screen");
                return false;
            }
        }

        /// <summary>Every frame: the character window key closes the open window (on release, so the map never sees it).</summary>
        public static void Tick()
        {
            if (!IsOpen)
            {
                _keyPressedWhileOpen = false;
                return;
            }

            var key = _characterKey;
            if (key == InputKey.Invalid) return;
            try
            {
                if (Input.IsKeyPressed(key)) _keyPressedWhileOpen = true;
                else if (_keyPressedWhileOpen && Input.IsKeyReleased(key))
                {
                    _keyPressedWhileOpen = false;
                    OverlayHost.Close();
                }
            }
            catch (Exception ex)
            {
                _characterKey = InputKey.Invalid;
                Log.Error("skills", ex, "skill tree key");
            }
        }

        private static void OnClosed()
        {
            _keyPressedWhileOpen = false;
            UnloadSprites();
            ClearCharacterAlert();
        }

        private static void PushClassic(Hero hero)
        {
            try
            {
                var manager = Game.Current?.GameStateManager;
                if (manager == null) return;
                var state = hero != null && hero.IsAlive
                    ? manager.CreateState<CharacterDeveloperState>(hero)
                    : manager.CreateState<CharacterDeveloperState>();
                manager.PushState(state);
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "opening the game's character screen");
            }
        }

        private static void LoadSprites()
        {
            try
            {
                var category = UIResourceManager.GetSpriteCategory(PerkSpriteCategory);
                if (category == null || category.IsLoaded) return;
                category.Load(UIResourceManager.ResourceContext, UIResourceManager.ResourceDepot);
                _loadedSprites = category;
            }
            catch (Exception ex)
            {
                Log.Warn("Skills: the perk icons (sprite category " + PerkSpriteCategory + ") couldn't be loaded: " + ex.Message);
            }
        }

        private static void UnloadSprites()
        {
            var category = _loadedSprites;
            _loadedSprites = null;
            if (category == null) return;
            try
            {
                // The game's character screen loads and unloads them itself.
                if (!(Game.Current?.GameStateManager?.ActiveState is CharacterDeveloperState)) category.Unload();
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "unloading the perk icons");
            }
        }

        private static void ClearCharacterAlert()
        {
            try
            {
                Campaign.Current?.GetCampaignBehavior<IViewDataTracker>()?.ClearCharacterNotification();
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "clearing the character alert");
            }
        }

        /// <summary>The keyboard key bound to the game's character window key, or Invalid.</summary>
        private static InputKey FindCharacterKey()
        {
            try
            {
                foreach (var context in HotKeyManager.GetAllCategories())
                {
                    var keys = context?.RegisteredGameKeys;
                    if (keys == null) continue;
                    foreach (var gameKey in keys)
                    {
                        if (gameKey == null || gameKey.Id != CharacterWindowKeyId) continue;
                        var key = gameKey.KeyboardKey?.InputKey ?? InputKey.Invalid;
                        if (key != InputKey.Invalid) return key;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Debug("Skills: the character window key couldn't be read (" + ex.Message + "); Esc closes the skill tree.");
            }

            return InputKey.Invalid;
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
