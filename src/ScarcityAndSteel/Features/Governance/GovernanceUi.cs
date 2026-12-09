using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Governance;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Governance
{
    /// <summary>Messages of the area in the game's message log (this machine only).</summary>
    internal static class GovMessages
    {
        public static void Info(string text) => Show(text, Colors.White);

        /// <summary>A request the host (or this game) refused: red.</summary>
        public static void Refused(string text) => Show(text, Colors.Red);

        public static void Warning(string text) => Show(text, Colors.Yellow);

        public static void Bad(string text) => Show(text, Colors.Red);

        public static void Good(string text) => Show(text, Colors.Green);

        private static void Show(string text, Color color)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(text, color));
            }
            catch (Exception ex)
            {
                Log.Error(Gov.AreaId, ex, "message");
            }
        }
    }

    /// <summary>
    /// "Governance" in the town, castle and village menus (before "Wait here for some time"), with a short approval
    /// readout: "Governance (approval 63, content)". Added on every machine with a player; purely local UI.
    /// </summary>
    internal static class GovMenus
    {
        private const string OptionId = "sns_governance";
        private const string ReadoutVariable = "SNS_GOV_READOUT";

        private static readonly string[][] Menus =
        {
            new[] { "town", "town_wait" },
            new[] { "castle", "town_wait" },
            new[] { "village", "village_wait" },
        };

        public static void Add(CampaignGameStarter starter)
        {
            foreach (var menu in Menus)
            {
                starter.AddGameMenuOption(menu[0], OptionId, "{=sns_gov_menu_option}Governance{" + ReadoutVariable + "}",
                    Condition, Consequence, false, IndexOf(starter, menu[0], menu[1]));
            }
        }

        /// <summary>The position of an option in a menu (ours goes there, before it), or -1 for the end.</summary>
        private static int IndexOf(CampaignGameStarter starter, string menuId, string optionId)
        {
            try
            {
                var options = starter.GetPresumedGameMenu(menuId)?.MenuOptions;
                if (options == null) return -1;
                var i = 0;
                foreach (var option in options)
                {
                    if (option?.IdString == optionId) return i;
                    i++;
                }
            }
            catch (Exception ex)
            {
                Log.Error(GovernanceWindowFeature.FeatureId, ex, "menu index");
            }

            return -1;
        }

        private static bool Condition(MenuCallbackArgs args)
        {
            try
            {
                if (!Settings.On(K.GovWindow)) return false;
                var settlement = Settlement.CurrentSettlement;
                if (!Gov.IsFief(settlement)) return false;
                args.optionLeaveType = GameMenuOption.LeaveType.Manage;
                MBTextManager.SetTextVariable(ReadoutVariable, Readout(settlement));
                args.Tooltip = new TextObject("{=!}" + Tooltip(settlement));
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(GovernanceWindowFeature.FeatureId, ex, "menu option");
                return false;
            }
        }

        private static void Consequence(MenuCallbackArgs args)
        {
            try
            {
                var settlement = Settlement.CurrentSettlement;
                SettingsUi.ModScreens.Defer(() => GovernanceWindow.Open(settlement, null)); // next frame, outside the menu's click
            }
            catch (Exception ex)
            {
                Log.Error(GovernanceWindowFeature.FeatureId, ex, "opening the window from the menu");
            }
        }

        /// <summary>" (approval 63, content)", or "" when the readout is switched off.</summary>
        internal static string Readout(Settlement settlement)
        {
            if (!Settings.On(K.GovWindowMenuReadout)) return "";
            var town = Gov.ApprovalTown(settlement);
            if (town == null) return "";
            var zone = Gov.Zone(town.Loyalty);
            return " (approval " + Gov.Number(town.Loyalty) + ", " + Gov.ZoneName(zone, town.IsCastle) + ")";
        }

        private static string Tooltip(Settlement settlement)
        {
            var town = Gov.ApprovalTown(settlement);
            var text = "Approval, taxes and the other governance sections of " + Gov.Name(settlement) + " and your realm.";
            if (town != null && settlement.IsVillage)
                text += " Villagers share the approval of " + Gov.Name(town.Settlement) + ".";
            return text;
        }
    }

    /// <summary>
    /// Tells this machine's player when one of their clan's towns falls into unrest (the game's rebellious state),
    /// reaches the rebellion line, or calms down again. Polls every two seconds; reads synchronised loyalty only.
    /// Castles never rebel in the game, so they get no warnings.
    /// </summary>
    internal static class UnrestWarnings
    {
        private const float Every = 2f;
        private const double CalmMargin = 2;

        private static readonly Dictionary<string, ApprovalZone> Last = new Dictionary<string, ApprovalZone>(StringComparer.Ordinal);
        private static float _clock;
        private static Clan _clan;
        private static bool _primed;
        private static bool _errorLogged;

        public static void Reset()
        {
            Last.Clear();
            _clock = 0f;
            _clan = null;
            _primed = false;
        }

        public static void Tick(float dt)
        {
            _clock += dt;
            if (_clock < Every) return;
            _clock = 0f;
            try
            {
                Check();
            }
            catch (Exception ex)
            {
                if (_errorLogged) return;
                _errorLogged = true;
                Log.Error(GovernanceWindowFeature.FeatureId, ex, "unrest warnings");
            }
        }

        private static void Check()
        {
            var clan = GovPlayers.LocalClan();
            if (clan != _clan)
            {
                Last.Clear();
                _clan = clan;
                _primed = false;
            }

            if (clan == null || !Settings.On(K.GovRebellionWarnings)) return;
            var unrestLine = Gov.GameUnrestLine();
            var rebellionLine = Gov.GameRebellionLine();
            var troubled = new List<string>();
            foreach (var town in clan.Fiefs)
            {
                if (town?.Settlement == null || !town.IsTown) continue;
                var id = town.Settlement.StringId;
                var zone = Gov.Zone(town.Loyalty);
                if (!Last.TryGetValue(id, out var before))
                {
                    Last[id] = zone;
                    if (!_primed)
                    {
                        if (zone == ApprovalZone.RebellionRisk || zone == ApprovalZone.Unrest)
                            troubled.Add(Gov.Name(town.Settlement) + " " + Gov.Number(town.Loyalty));
                        continue;
                    }

                    before = ApprovalZone.Steady;
                }

                if (zone < before)
                {
                    Last[id] = zone;
                    Worse(town, zone, unrestLine, rebellionLine);
                }
                else if (zone > before)
                {
                    // Calm again only with a little margin, so a town resting on a line doesn't repeat messages.
                    var withMargin = Approval.Zone(town.Loyalty - CalmMargin, rebellionLine, unrestLine, Gov.ContentFrom());
                    if (withMargin <= before) continue;
                    Last[id] = withMargin;
                    if (before == ApprovalZone.RebellionRisk || before == ApprovalZone.Unrest) Better(town, withMargin);
                }
            }

            foreach (var id in new List<string>(Last.Keys))
            {
                var settlement = Settlement.Find(id);
                if (settlement?.OwnerClan != clan) Last.Remove(id);
            }

            if (!_primed)
            {
                _primed = true;
                if (troubled.Count > 0)
                    GovMessages.Warning("Towns of your clan in unrest (approval): " + string.Join(", ", troubled) +
                                        ". The Governance window shows why.");
            }
        }

        private static void Worse(Town town, ApprovalZone zone, int unrestLine, int rebellionLine)
        {
            var name = Gov.Name(town.Settlement);
            var approval = Gov.Number(town.Loyalty);
            if (zone == ApprovalZone.RebellionRisk)
            {
                var days = Settings.On(K.GovRebellion) ? Settings.Int(K.GovRebellionDays) : 0;
                GovMessages.Bad(name + " may rebel: approval " + approval + " (at or below " + rebellionLine + ")." +
                                (days > 0 ? " After " + days + " days there, its militia can rise if they outnumber the garrison." : "") +
                                " Food, security and lower taxes raise approval.");
            }
            else if (zone == ApprovalZone.Unrest)
            {
                GovMessages.Warning("Unrest in " + name + ": approval " + approval + " (at or below " + unrestLine +
                                    "). No new volunteers there and in its villages, and its militia grows. Open Governance to see why.");
            }
        }

        private static void Better(Town town, ApprovalZone zone)
        {
            var name = Gov.Name(town.Settlement);
            if (zone == ApprovalZone.Unrest)
                GovMessages.Warning(name + " is no longer close to rebellion (approval " + Gov.Number(town.Loyalty) + "), but still in unrest.");
            else
                GovMessages.Good(name + " is calm again (approval " + Gov.Number(town.Loyalty) + ").");
        }
    }
}
