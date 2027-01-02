using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Legends;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>
    /// The beacons (authority only): lords who saw them ride with the player who lit them. Each hour one of them thinks, the
    /// way to the player outweighs what else it could do; nothing of the party itself is changed, so the day its word ends it
    /// is an ordinary lord again.
    /// </summary>
    internal static class AshenBeacons
    {
        private const float Outweighs = 50f;
        private const int LeastMen = 40;

        /// <summary>Lights them for this player. Null when lit, else why not.</summary>
        internal static string Light(AshenState state, Hero caller, int today, out int came)
        {
            came = 0;
            if (!Settings.On(K.AshenBeacons)) return "beacons are switched off in this campaign (ashen.beacons.enabled)";
            if (!state.IsAshore) return "the beacons are only lit while the Host is ashore";
            var party = caller?.PartyBelongedTo;
            if (party == null || party.LeaderHero != caller) return "you need a party of your own on the map";
            var deeds = state.DeedsOf(caller.StringId);
            var wait = deeds.BeaconDay + Settings.Int(K.AshenBeaconAgain) - today;
            if (wait > 0) return "the beacons need new wood: " + wait + (wait == 1 ? " more day" : " more days");
            var chosen = Near(party).Take(Settings.Int(K.AshenBeaconLords)).ToList();
            if (chosen.Count == 0) return "no lord who could come is near enough to see them";
            foreach (var each in chosen)
            {
                state.Calls.RemoveAll(call => call.PartyId == each.StringId);
                state.Calls.Add(new AshenCall { PartyId = each.StringId, CallerId = caller.StringId, Until = today + Settings.Int(K.AshenBeaconDays) });
                each.Ai.RethinkAtNextHourlyTick = true;
            }

            came = chosen.Count;
            deeds.BeaconDay = today;
            var men = chosen.Sum(each => each.MemberRoster.TotalManCount);
            var told = LegendTexts.WithRealm(caller) + " lit the beacons, and " + (came == 1 ? "a lord" : came + " lords") + " with " + AshenLore.Number(men) + " soldiers turned " + (came == 1 ? "his horse." : "their horses.");
            state.Tell(today, told);
            ChronicleBehavior.Current?.Note(ChronicleKind.War, 72, caller.Clan?.StringId ?? "", told);
            Log.Info("[" + AshenFeature.FeatureId + "] beacons: " + came + " lords with " + men + " soldiers.");
            return null;
        }

        private static IEnumerable<MobileParty> Near(MobileParty to)
            => MobileParty.AllLordParties.Where(each => CanCome(each, to)).OrderBy(each => each.Position.DistanceSquared(to.Position)).Where(each => CampaignAi.LandRoute.Reaches(each, to));

        private static bool CanCome(MobileParty party, MobileParty to)
            => party != null && party != to && party.IsActive && party.IsLordParty && party.LeaderHero != null && !PlayerHeroes.IsPlayerParty(party) && !PlayerHeroes.IsPlayerLike(party.LeaderHero) && party.LeaderHero.Clan != to.LeaderHero.Clan &&
               party.Army == null && party.MapEvent == null && party.BesiegedSettlement == null && !AshenRealm.IsHost(party.MapFaction) && party.MapFaction != null &&
               !party.MapFaction.IsAtWarWith(to.MapFaction) && party.MemberRoster.TotalHealthyCount >= LeastMen && !party.IsCurrentlyAtSea;

        /// <summary>While the party weighs its options: its word comes first.</summary>
        internal static void Think(AshenState state, MobileParty party, PartyThinkParams thoughts)
        {
            if (state.Calls.Count == 0 || party == null || thoughts == null || !state.IsAshore) return;
            var call = state.Calls.Find(each => each.PartyId == party.StringId);
            var to = call == null ? null : AshenBehavior.Find(call.CallerId)?.PartyBelongedTo;
            if (to == null || to == party || !to.IsActive || party.Army != null || party.MapFaction == null || party.MapFaction.IsAtWarWith(to.MapFaction)) return;
            var data = new AIBehaviorData(to, AiBehavior.EscortParty, MobileParty.NavigationType.Default, false, false, false);
            var entry = (data, Outweighs);
            thoughts.AddBehaviorScore(in entry);
        }

        internal static void Hour(AshenState state, int today)
        {
            if (state.Calls.Count == 0) return;
            foreach (var call in state.Calls.ToList())
            {
                var party = MobileParty.AllLordParties.FirstOrDefault(each => each.StringId == call.PartyId);
                if (today < call.Until && party != null && party.IsActive)
                {
                    party.Ai.RethinkAtNextHourlyTick = true;
                    continue;
                }

                state.Calls.Remove(call);
                if (party != null) party.Ai.RethinkAtNextHourlyTick = true;
            }
        }
    }
}
