using System;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// No menu in Coop's server (DECISIONS CO43). Nobody plays there, so nobody ever leaves a menu that opens in it, and behind
    /// an open menu the game lets the calendar run while no party thinks, arrives or fights. That happened with a campaign
    /// that had been hosted before. Coop takes the party of the single-player character off the server's map; the save still
    /// holds what is left of it, and the game loads every party as an active one. When the character had last ridden to a town,
    /// this remnant entered it as soon as time ran, and the town's menu opened. Here the remnant is put to rest again, as Coop
    /// had left it, and any other menu that opens in the server is closed at once. The players' games are left alone.
    /// </summary>
    public sealed class ServerMenuFeature : Feature
    {
        private const int LogAtMost = 5;

        private static readonly MethodInfo SetEncounter = AccessTools.PropertySetter(typeof(Campaign), nameof(Campaign.PlayerEncounter));
        private static readonly MethodInfo SetLocations = AccessTools.PropertySetter(typeof(Campaign), "LocationEncounter");

        private static int _rested;
        private static int _closed;

        public override string Id => "coop.server_menu";

        /// <summary>Between two frames. Both questions cost nothing while all is well.</summary>
        public override void OnApplicationTick(float dt)
        {
            if (!NetworkRole.IsCoopServer || !(GameStateManager.Current?.ActiveState is MapState map) || Campaign.Current == null) return;
            PutOwnPartyToRest();
            if (map.AtMenu) Close(map);
        }

        public override void OnGameEnd(Game game)
        {
            _rested = 0;
            _closed = 0;
        }

        public override string Describe() =>
            !NetworkRole.IsCoopServer ? "for a co-op server" : "the server's own party put to rest " + _rested + " time(s), " + _closed + " menu(s) closed";

        private static void PutOwnPartyToRest()
        {
            var party = MobileParty.MainParty;
            if (party == null || (!party.IsActive && party.CurrentSettlement == null)) return;
            if (Campaign.Current.MobileParties.Contains(party)) return; // Coop hasn't taken it off the map yet.
            var town = party.CurrentSettlement;
            if (town != null) party.CurrentSettlement = null;
            party.IsActive = false;
            if (++_rested > LogAtMost) return;
            Log.Info("[coop.server_menu] the party of the single-player character, which plays no part in a hosted campaign, was active again after loading" +
                     (town == null ? string.Empty : " and stood in " + town.Name) + "; put to rest.");
        }

        private static void Close(MapState map)
        {
            var campaign = Campaign.Current;
            var name = map.MenuContext?.GameMenu?.StringId ?? map.GameMenuId ?? "without a name";
            // Not by PlayerEncounter.Finish, which leads the player's party out of the town and stops the time for everybody.
            SetEncounter?.Invoke(campaign, new object[] { null });
            SetLocations?.Invoke(campaign, new object[] { null });
            map.ExitMenuMode();
            campaign.GameMenuManager?.SetNextMenu(null);
            if (++_closed > LogAtMost) return;
            Log.Warn("[coop.server_menu] the menu \"" + name + "\" opened in the server, where nobody plays; closed, so that the campaign goes on.");
        }
    }
}
