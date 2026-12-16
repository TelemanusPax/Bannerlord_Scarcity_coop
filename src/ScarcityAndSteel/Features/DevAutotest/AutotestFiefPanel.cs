using System.Linq;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The UI shots' checks of the "Recruiting by lords" panel (recruit.lord_access, DECISIONS RE45): it shows on the Clan
    /// screen's Fiefs page only, its buttons change what applies, a castle lists its villages, and leaving the page or the
    /// screen takes it away. A main clan without fiefs is given a town and a castle first (the run is never saved), and the
    /// town the governor with the longest name there is: the panel must leave the game's governor block free, which the
    /// screenshots show. Each check logs a line or an error, which fails the run.
    /// </summary>
    internal static class AutotestFiefPanel
    {
        private const string Feature = "dev.autotest";
        private const int MembersPage = 0;
        private const int FiefsPage = 2;

        private static Settlement _town;
        private static Settlement _castle;

        internal static void GiveFiefs()
        {
            var clan = Clan.PlayerClan;
            // The town with the most villages makes the panel as high as it gets.
            _town = clan.Settlements.FirstOrDefault(s => s.IsTown) ?? Give(Town.AllTowns.Select(t => t.Settlement).Where(s => s.SiegeEvent == null).OrderByDescending(s => s.BoundVillages.Count).FirstOrDefault());
            _castle = clan.Settlements.FirstOrDefault(s => s.IsCastle) ?? Give(Town.AllCastles.Select(t => t.Settlement).FirstOrDefault(s => s.SiegeEvent == null && s.BoundVillages.Count >= 2));
            if (_town != null) _town.Town.Governor = Hero.AllAliveHeroes.Where(h => h.IsLord).OrderByDescending(h => h.Name?.ToString().Length ?? 0).FirstOrDefault();
            Log.Info("[autotest] fiefs panel: the main clan holds " + _town?.Name + " and " + _castle?.Name + "; governor of " + _town?.Name + ": " + _town?.Town?.Governor?.Name + ".");
        }

        /// <summary>For the leak check, which follows the tests' fields too.</summary>
        internal static void Forget()
        {
            _town = null;
            _castle = null;
        }

        private static Settlement Give(Settlement settlement)
        {
            if (settlement != null) ChangeOwnerOfSettlementAction.ApplyByDefault(Hero.MainHero, settlement);
            return settlement;
        }

        internal static void OpenClanScreen()
        {
            var states = Game.Current.GameStateManager;
            states.PushState(states.CreateState<ClanState>());
            Expect(!FiefRecruitingPanel.IsShown, "not there yet when the screen opens");
        }

        internal static void ShowFiefs() => SetPage(FiefsPage);

        internal static void ShowMembers() => SetPage(MembersPage);

        internal static void SelectTown() => Select(_town);

        internal static void SelectCastle() => Select(_castle);

        internal static void DenyAll() => FiefRecruitingPanel.ViewModel?.AllRow.ExecuteDeny();

        internal static void AllowFirst() => FiefRecruitingPanel.ViewModel?.Rows.FirstOrDefault()?.ExecuteAllow();

        internal static void AllowAll() => FiefRecruitingPanel.ViewModel?.AllRow.ExecuteAllow();

        internal static void CheckOpen()
        {
            var panel = FiefRecruitingPanel.ViewModel;
            Expect(FiefRecruitingPanel.IsShown && panel != null && panel.AllRow.IsAllowed && panel.AllRow.CanChange && HasRowsOf(_town, true) && panel.Rows.All(r => r.IsAllowed),
                "shown with everything allowed");
        }

        internal static void CheckDenied()
        {
            var panel = FiefRecruitingPanel.ViewModel;
            Expect(panel != null && panel.AllRow.IsDenied && panel.Rows.Count > 0 && panel.Rows.All(r => r.IsDenied) && FiefRecruiting.IsClosed(_town) &&
                   _castle.BoundVillages.All(v => FiefRecruiting.IsClosed(v.Settlement)), "everything denied after Deny for all fiefs");
        }

        internal static void CheckMixed()
        {
            var panel = FiefRecruitingPanel.ViewModel;
            Expect(panel != null && !panel.AllRow.IsDenied && !panel.AllRow.IsAllowed && panel.Rows.Count > 1 && panel.Rows[0].IsAllowed && panel.Rows.Skip(1).All(r => r.IsDenied) &&
                   !FiefRecruiting.IsClosed(_town), "only the first place allowed after its own Allow");
        }

        internal static void CheckCastle()
            => Expect(FiefRecruitingPanel.IsShown && HasRowsOf(_castle, PartnerRights.IsFief(_castle)),
                "a castle lists its villages, and itself only where castles have recruits (Middle-earth)");

        internal static void CheckAllowed()
        {
            var panel = FiefRecruitingPanel.ViewModel;
            Expect(panel != null && panel.AllRow.IsAllowed && panel.Rows.All(r => r.IsAllowed) && !FiefRecruiting.IsClosed(_town), "everything allowed again");
        }

        internal static void CheckGone() => Expect(FiefRecruitingPanel.ViewModel == null, "gone with the page");

        internal static void CloseClanScreen()
        {
            if (Game.Current.GameStateManager.ActiveState is ClanState) Game.Current.GameStateManager.PopState();
        }

        private static void SetPage(int page) => FiefRecruitingPanel.ClanScreenOf(ScreenManager.TopScreen)?.SetSelectedCategory(page);

        /// <summary>As a click on it in the screen's list; ClanManagementVM.SelectSettlement knows towns only.</summary>
        private static void Select(Settlement fief)
        {
            var page = FiefRecruitingPanel.ClanScreenOf(ScreenManager.TopScreen)?.ClanFiefs;
            page?.Settlements.Concat(page.Castles).FirstOrDefault(i => i.Settlement == fief)?.OnSettlementSelection();
        }

        private static bool HasRowsOf(Settlement fief, bool withItself)
        {
            var wanted = (withItself ? new[] { fief } : new Settlement[0]).Concat(fief.BoundVillages.Select(v => v.Settlement)).Select(s => s.StringId);
            return FiefRecruitingPanel.ViewModel.Rows.Select(r => r.SettlementId).SequenceEqual(wanted);
        }

        private static void Expect(bool right, string what)
        {
            var panel = FiefRecruitingPanel.ViewModel;
            var state = FiefRecruitingPanel.Unwanted(ScreenManager.TopScreen, out _) ?? "wanted";
            var rows = panel == null ? "no panel" : "all: " + panel.AllRow.StateText + "; " + string.Join(", ", panel.Rows.Select(r => r.NameText + " " + r.StateText)) + "; " + panel.SummaryText;
            if (right) Log.Info("[autotest] fiefs panel: " + what + " (" + state + "; " + rows + ").");
            else Log.Error(Feature, "fiefs panel check FAILED: expected it " + what + " (" + state + "; " + rows + ").");
        }
    }
}
