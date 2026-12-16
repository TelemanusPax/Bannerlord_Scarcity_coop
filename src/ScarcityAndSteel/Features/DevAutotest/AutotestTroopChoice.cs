using System.Reflection;
using HarmonyLib;
using SandBox.GauntletUI.Menu;
using SandBox.View.Map;
using SandBox.View.Menu;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.TroopSelection;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The game's "choose your troops" window on the map. Tales from the Age of Men shows it in single-player before an
    /// assault on walls and goes on only after its Done button, so a test has to press that.
    /// </summary>
    internal static class AutotestTroopChoice
    {
        private static readonly FieldInfo Views = AccessTools.Field(typeof(MapScreen), "_menuViewContext");
        private static readonly FieldInfo DataSource = AccessTools.Field(typeof(GauntletMenuTroopSelectionView), "_dataSource");
        private static readonly MethodInfo Done = AccessTools.Method(typeof(GameMenuTroopSelectionVM), "OnDone");

        /// <summary>
        /// Takes the troops chosen already and goes on, as Done does (and "yes" when there is room for more). Null when the
        /// window isn't open; otherwise what was chosen.
        /// </summary>
        internal static string Confirm()
        {
            var screen = MapScreen.Instance;
            var view = screen == null ? null : (Views?.GetValue(screen) as MenuViewContext)?.GetMenuView<GauntletMenuTroopSelectionView>();
            if (view == null || !(DataSource?.GetValue(view) is GameMenuTroopSelectionVM window) || !window.IsEnabled || Done == null) return null;
            var chosen = window.CurrentSelectedAmountTitle + " " + window.CurrentSelectedAmountText;
            Done.Invoke(window, null);
            return chosen;
        }
    }
}
