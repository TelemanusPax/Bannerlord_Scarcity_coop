using System;
using System.Collections.Generic;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// The parties that human players lead, read from the campaign at most once a second. Made for the map's AI thread,
    /// which may ask for every party that makes a decision: a list once handed out is never changed.
    /// </summary>
    internal static class PlayerParties
    {
        private const int RefreshMilliseconds = 1000;

        private sealed class Reading
        {
            public Campaign Campaign;
            public int At;
            public MobileParty[] Parties;
        }

        private static readonly MobileParty[] None = new MobileParty[0];
        private static volatile Reading _reading;

        internal static MobileParty[] Of(Campaign campaign)
        {
            if (campaign == null) return None;
            var now = Environment.TickCount;
            var reading = _reading;
            if (reading != null && reading.Campaign == campaign && unchecked(now - reading.At) < RefreshMilliseconds) return reading.Parties;
            reading = new Reading { Campaign = campaign, At = now, Parties = Read(campaign) };
            _reading = reading;
            return reading.Parties;
        }

        /// <summary>At the campaign's end, so nothing of it stays in memory (DECISIONS PF5).</summary>
        internal static void Forget() => _reading = null;

        private static MobileParty[] Read(Campaign campaign)
        {
            if (!NetworkRole.CoopActive)
            {
                var main = MobileParty.MainParty;
                return main == null ? None : new[] { main };
            }

            var players = new List<MobileParty>();
            var parties = campaign.MobileParties;
            for (var i = 0; i < parties.Count; i++)
            {
                var party = parties[i];
                if (party != null && PlayerHeroes.IsPlayerParty(party)) players.Add(party);
            }

            return players.Count == 0 ? None : players.ToArray();
        }
    }
}
