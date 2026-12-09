using System;
using HarmonyLib;
using SandBox.View.Map;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Governance
{
    /// <summary>
    /// Population approval (the game's loyalty of towns and castles, shown as "Approval"): the loyalty model moves
    /// it toward a target made of basic needs, living conditions, security, taxes, policies and foreign rule. Model:
    /// every machine. Innermost loyalty decorator (Order -100).
    /// </summary>
    public sealed class ApprovalFeature : Feature
    {
        internal const string FeatureId = "governance.approval";

        public override string Id => FeatureId;
        public override string ToggleKey => K.GovApproval;
        public override int Order => -100;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddModel(new SnsApprovalLoyaltyModel());

        public override string Describe()
            => "toward target: up " + Settings.Double(K.GovApprovalRateUp).ToString("0.##") + ", down " +
               Settings.Double(K.GovApprovalRateDown).ToString("0.##") + " of the gap a day (at most " +
               Settings.Double(K.GovApprovalMaxDailyMove).ToString("0.#") + "); game loyalty parts bound " + VanillaLoyaltyParts.Found() + "/5";
    }

    /// <summary>
    /// Unrest and rebellion: the game's rebellious state starts at the unrest line, a rebellion needs approval at or
    /// below the rebellion line for a number of days in a row (counted on the authority, saved), then the game's
    /// own rebellion check (militia against garrison) decides. Lines: the approval model; days: RebellionClockPatch.
    /// </summary>
    public sealed class RebellionFeature : Feature
    {
        internal const string FeatureId = "governance.rebellion";

        public override string Id => FeatureId;
        public override string ToggleKey => K.GovRebellion;

        public override string Describe()
            => "unrest at or below " + Gov.UnrestLine() + ", rebellion after " + Settings.Int(K.GovRebellionDays) +
               " days at or below " + Gov.RebellionLine() + (Gov.HighRebellion() ? " (high rebellion option)" : "");
    }

    /// <summary>Fief tax rates (town and castle tax, village tax ratio; village hearth growth). Models: every machine.</summary>
    public sealed class TaxFeature : Feature
    {
        internal const string FeatureId = "governance.tax";

        public override string Id => FeatureId;
        public override string ToggleKey => K.GovTax;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new SnsSettlementTaxModel());
            starter.AddModel(new SnsHearthProsperityModel());
        }

        public override string Describe()
        {
            var state = GovernanceBehavior.CurrentState;
            return "default " + Gov.Percent(Gov.DefaultRate()) + ", 0-" + Gov.Percent(Gov.MaxRate()) + " in steps of " + Gov.RateStep() +
                   "; " + (state?.TaxRates.Count ?? 0) + " fief(s) off the default; AI lords " + (Settings.On(K.GovTaxAi) ? "adjust" : "keep") + " rates";
        }
    }

    /// <summary>
    /// The noble tax: vassal clans pay their realm's ruling clan a share of their positive daily income. Outermost
    /// clan finance decorator (Order 1000), so the taxed income includes every other area's lines.
    /// </summary>
    public sealed class NobleTaxFeature : Feature
    {
        internal const string FeatureId = "governance.noble_tax";

        public override string Id => FeatureId;
        public override string ToggleKey => K.GovNobleTax;
        public override int Order => 1000;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddModel(new SnsNobleTaxFinanceModel());

        public override string Describe()
        {
            var state = GovernanceBehavior.CurrentState;
            long owed = 0;
            if (state != null)
                foreach (var pair in state.CrownLedger)
                    owed += pair.Value;
            return "default " + Gov.Percent(Gov.DefaultNobleRate()) + " (players' realms 0-" + Gov.Percent(Gov.MaxNobleRate()) + "); " +
                   (state?.NobleRates.Count ?? 0) + " decree(s); " + owed + " gold on its way to rulers";
        }
    }

    /// <summary>
    /// The area's saved state and its network topics: always on (switching a part off must not lose the rates
    /// players set). The behaviour runs on every machine; it changes state only on the authority.
    /// </summary>
    public sealed class GovernanceStateFeature : Feature
    {
        public override string Id => "governance.state";

        public override void OnLoad(Harmony harmony)
        {
            SnsNet.OnRequest(Gov.TaxTopic, GovernanceBehavior.HandleTaxRequest);
            SnsNet.OnRequest(Gov.NobleTaxTopic, GovernanceBehavior.HandleNobleTaxRequest);
            SnsNet.OnQuery(Gov.StateTopic, GovernanceBehavior.HandleStateQuery);
            SnsNet.StateReceived += GovernanceBehavior.OnStateReceived;
        }

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddBehavior(new GovernanceBehavior());

        public override void OnGameEnd(Game game) => GovernanceBehavior.Forget();

        public override string Describe()
        {
            var state = GovernanceBehavior.CurrentState;
            return state == null ? "no campaign" : "state fingerprint " + state.Fingerprint() + ", " + state.DaysBelow.Count + " town(s) counting rebellion days";
        }
    }

    /// <summary>
    /// The Governance window (Gauntlet movie "SnsGovernance"): settlement and realm pages showing every registered
    /// section, opened from the town, castle and village menus, from other areas (GovernancePanels.Open) and with the
    /// governance hotkey on the campaign map. Also the warnings to a fief's owner when unrest starts. Purely local
    /// UI, on every machine with a player.
    /// </summary>
    public sealed class GovernanceWindowFeature : Feature
    {
        internal const string FeatureId = "governance.window";

        public override string Id => FeatureId;
        public override string ToggleKey => K.GovWindow;

        public override void OnLoad(Harmony harmony)
        {
            GovernancePanels.Register(new ApprovalSection());
            GovernancePanels.Register(new TaxesSection());
            GovernancePanels.Register(new NobleTaxSection());
            GovernancePanels.Register(new RealmApprovalSection());
            GovernancePanels.Opener = (settlement, kingdom) => ModScreens.Defer(() => GovernanceWindow.Open(settlement, kingdom));
        }

        public override void OnGameEnd(Game game)
        {
            if (OverlayHost.MovieName == GovernanceWindow.MovieName) OverlayHost.Close();
            UnrestWarnings.Reset();
        }

        public override void OnApplicationTick(float dt)
        {
            if (!NetworkRole.HasLocalPlayer || Campaign.Current == null) return;
            if (OverlayHost.Current is GovernanceVM vm)
            {
                try
                {
                    vm.Tick(dt);
                }
                catch (Exception ex)
                {
                    Log.Error(FeatureId, ex, "window tick");
                    OverlayHost.Close();
                }
            }

            UnrestWarnings.Tick(dt);

            if (!Hotkeys.Enabled) return;
            var top = ScreenManager.TopScreen;
            if (!(top is MapScreen map) || map.IsEscapeMenuOpened) return;
            if (Hotkeys.Pressed(K.UiHotkeyGovernance)) ModScreens.Toggle(GovernanceWindow.MovieName, GovernanceWindow.OpenForHotkey);
        }

        public override string Describe()
            => "hotkey " + (Hotkeys.KeyName(K.UiHotkeyGovernance) ?? "none") + "; " + GovernancePanels.For(PanelScope.Settlement).Count +
               " settlement and " + GovernancePanels.For(PanelScope.Realm).Count + " realm section(s)";
    }
}
