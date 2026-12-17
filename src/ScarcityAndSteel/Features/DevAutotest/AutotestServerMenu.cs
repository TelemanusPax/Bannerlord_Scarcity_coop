using System;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// No menu may stay open in Coop's server (DECISIONS CO43). Nobody plays there, so nobody would ever leave it, and behind
    /// an open menu the game lets the calendar run while no party thinks, fights or arrives. The run names each menu that
    /// opens in the server, with what opened it and how the server's own party stands, and fails when one stays. It also names
    /// what in the server itself changes the speed of time, which Coop then applies for everybody.
    /// </summary>
    internal static class AutotestServerMenu
    {
        private const float SecondsAllowed = 3f;
        private const int LogAtMost = 6;

        private static float _open;
        private static bool _told;
        private static int _logged;
        private static int _speeds;

        public static void Tick(float dt)
        {
            if (!NetworkRole.IsCoopServer || Campaign.Current == null) return;
            var state = Game.Current?.GameStateManager?.ActiveState as MapState;
            if (state == null || !state.AtMenu)
            {
                _open = 0f;
                return;
            }

            _open += dt;
            if (_open < SecondsAllowed || _told) return;
            _told = true;
            Log.Error("dev.autotest", "server menu check FAILED: the menu " + (state.MenuContext?.GameMenu?.StringId ?? "without a name") +
                                      " has been open in the server for " + SecondsAllowed + " s, and the campaign stands still behind it. " + Standing());
        }

        /// <summary>How the party and the hero that a server keeps in place of its own player stand.</summary>
        public static string Standing()
        {
            try
            {
                var party = MobileParty.MainParty;
                var hero = Hero.MainHero;
                return "The server's own party: " +
                       (party == null
                           ? "none"
                           : party.StringId + ", active " + party.IsActive + ", in the world's list " + MobileParty.All.Contains(party) + ", clan " +
                             (party.ActualClan?.StringId ?? "none") + ", in " + (party.CurrentSettlement?.StringId ?? "no settlement") + ", attached to " +
                             (party.AttachedTo?.StringId ?? "nobody") + ", army " + (party.Army != null) + ", battle " + (party.MapEvent != null) + ", siege camp " +
                             (party.BesiegerCamp != null) + ", at " + party.Position.ToVec2()) +
                       "; hero " + (hero?.StringId ?? "none") + ", prisoner " + (hero?.IsPrisoner ?? false) + " of " +
                       (hero?.PartyBelongedToAsPrisoner?.Id ?? "nobody") + ", in " + (hero?.CurrentSettlement?.StringId ?? "no settlement") +
                       "; captivity " + PlayerCaptivity.IsCaptive + " by " + (PlayerCaptivity.CaptorParty?.Id ?? "nobody") +
                       "; encounter " + (PlayerEncounter.Current != null) + " with " + (PlayerEncounter.EncounterSettlement?.StringId ?? "no settlement") +
                       "; the game would open " + (Campaign.Current?.Models?.EncounterGameMenuModel?.GetGenericStateMenu() ?? "no menu") + ".";
            }
            catch (Exception e)
            {
                return "How the server's own party stands can't be told: " + e.Message;
            }
        }

        [HarmonyPatch(typeof(MapState), nameof(MapState.EnterMenuMode))]
        private static class OpenedPatch
        {
            private static bool Prepare() => AutotestFeature.IsActive;

            private static void Prefix(MapState __instance)
            {
                if (!NetworkRole.IsCoopServer || _logged >= LogAtMost) return;
                _logged++;
                Log.Info("[autotest] a menu opens in the server: " + (__instance.GameMenuId ?? "without a name") + ", from " + Way() + ". " + Standing());
            }
        }

        private static string Way() => string.Join(" < ", new StackTrace(3, false).GetFrames()?.Take(16)
            .Select(frame => frame.GetMethod()).Where(method => method != null)
            .Select(method => method.DeclaringType?.Name + "." + method.Name) ?? Array.Empty<string>());

        private static void Speed(string what)
        {
            if (!NetworkRole.IsCoopServer || _speeds >= LogAtMost * 5) return;
            _speeds++;
            Log.Info("[autotest] the server itself sets the time: " + what + " (now " + Campaign.Current?.TimeControlMode + "), from " + Way() + ".");
        }

        [HarmonyPatch(typeof(Campaign), nameof(Campaign.TimeControlMode), MethodType.Setter)]
        private static class ModePatch
        {
            private static bool Prepare() => AutotestFeature.IsActive;

            private static void Prefix(CampaignTimeControlMode value) => Speed(value.ToString());
        }

        [HarmonyPatch(typeof(Campaign), nameof(Campaign.SetTimeSpeed))]
        private static class SpeedPatch
        {
            private static bool Prepare() => AutotestFeature.IsActive;

            private static void Prefix(int speed) => Speed("speed " + speed);
        }
    }
}
