using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Features.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_capture: who gets a castle that a mercenary player takes (DECISIONS SG10), checked in a running
    /// campaign. A player's party in mercenary service (in a fresh campaign the player first signs up with a kingdom at
    /// war) besieges an enemy castle and the game's "siege won" event is raised, once with that party alone in the siege
    /// camp and once with a lord of the kingdom in it as well. The first castle must belong to the player's clan with no
    /// vote open, at once and at the end of the run; the second goes to the kingdom. No battle is fought.
    /// In every run it also logs the castles and towns that players own or took last, and whether a vote is open.
    /// </summary>
    internal static class AutotestCapture
    {
        private static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_capture");

        private static bool _done;
        private static Settlement _kept;
        private static Clan _keeper;

        /// <summary>Runs the check once, when asked for and the campaign's players are known.</summary>
        public static void Run()
        {
            if (!Requested || _done || !NetworkRole.IsAuthority || !Clan.All.Any(MercenaryCaptures.IsPlayers)) return;
            _done = true;
            try
            {
                var party = FindParty();
                if (party == null)
                {
                    Log.Error("dev.autotest", "capture check: no player's party in mercenary service to take a castle with.");
                    return;
                }

                var clan = party.ActualClan;
                _kept = Take(party, null);
                if (_kept != null)
                {
                    _keeper = clan;
                    Expect("taken alone", _kept, clan, false);
                }

                var lord = clan.Kingdom.AllParties.FirstOrDefault(p => p.IsLordParty && p.IsActive && p.Army == null && p.MapEvent == null &&
                                                                       p.BesiegerCamp == null && !MercenaryCaptures.IsPlayers(p.ActualClan));
                var shared = lord == null ? null : Take(party, lord);
                if (shared != null) Expect("taken with " + lord.Name, shared, clan.Kingdom.RulingClan, true);
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "capture check");
            }
        }

        /// <summary>At the end of the run the castle must still be the player's, without a vote.</summary>
        public static void CheckAtEnd()
        {
            if (_kept != null) Expect("at the end of the run", _kept, _keeper, false);
            LogCaptures("end");
        }

        public static void LogCaptures(string when)
        {
            try
            {
                foreach (var town in Town.AllFiefs.Where(t => MercenaryCaptures.IsPlayers(t.LastCapturedBy) || MercenaryCaptures.IsPlayers(t.OwnerClan)))
                    Log.Info("[autotest] captures (" + when + "): " + town.Settlement.StringId + " " + Describe(town));
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "listing captures");
            }
        }

        private static string Describe(Town town)
            => town.Name + ": owner " + town.OwnerClan?.Name + " (" + town.OwnerClan?.Leader?.Name + ", hero " + town.OwnerClan?.Leader?.StringId +
               ") of " + town.MapFaction?.Name + (town.OwnerClan != null && town.OwnerClan.Fiefs.Contains(town) ? ", in the clan's list of fiefs" : ", NOT in the clan's list of fiefs") +
               "; last taken by " + (town.LastCapturedBy?.Name?.ToString() ?? "nobody") + "; owner " + (town.IsOwnerUnassigned ? "NOT decided" : "decided") +
               ", votes open " + Votes(town.Settlement);

        private static int Votes(Settlement settlement)
            => Kingdom.All.Sum(k => k.UnresolvedDecisions.Count(d => d is SettlementClaimantDecision claim && claim.Settlement == settlement ||
                                                                      d is SettlementClaimantPreliminaryDecision annex && annex.Settlement == settlement));

        private static void Expect(string what, Settlement settlement, Clan owner, bool undecided)
        {
            var right = settlement.OwnerClan == owner && settlement.Town.IsOwnerUnassigned == undecided && (undecided || Votes(settlement) == 0);
            var text = "capture check, " + what + ": " + Describe(settlement.Town);
            if (right) Log.Info("[autotest] " + text + ". As it should be.");
            else Log.Error("dev.autotest", text + ". Expected the owner " + owner?.Name + (undecided ? " until the vote." : " and no vote."));
        }

        private static MobileParty FindParty()
        {
            var party = Clan.All.Where(c => MercenaryCaptures.IsPlayers(c) && c.IsUnderMercenaryService && !c.IsEliminated)
                .Select(c => c.Leader?.PartyBelongedTo).FirstOrDefault(p => p != null && p.LeaderHero == p.ActualClan?.Leader);
            if (party != null || NetworkRole.CoopActive) return party;
            var kingdom = Kingdom.All.FirstOrDefault(k => !k.IsEliminated && Kingdom.All.Any(e => e != k && !e.IsEliminated && e.IsAtWarWith(k)));
            if (kingdom == null) return null;
            ChangeKingdomAction.ApplyByJoinFactionAsMercenary(Clan.PlayerClan, kingdom);
            return MobileParty.MainParty;
        }

        /// <summary>The party (and a lord's, if given) besieges the nearest enemy castle, and the siege is won.</summary>
        private static Settlement Take(MobileParty party, MobileParty helper)
        {
            if (party.CurrentSettlement != null) LeaveSettlementAction.ApplyForParty(party);
            if (helper?.CurrentSettlement != null) LeaveSettlementAction.ApplyForParty(helper);
            var castle = Settlement.All
                .Where(s => s.IsCastle && s.SiegeEvent == null && s.Party?.MapEvent == null && s.MapFaction != null &&
                            FactionManager.IsAtWarAgainstFaction(party.MapFaction, s.MapFaction))
                .OrderBy(s => s.GatePosition.DistanceSquared(party.Position))
                .FirstOrDefault();
            if (castle == null)
            {
                Log.Error("dev.autotest", "capture check: no enemy castle to take.");
                return null;
            }

            var besiegers = new List<MobileParty> { party };
            party.Position = castle.GatePosition;
            var siege = Campaign.Current.SiegeEventManager.StartSiegeEvent(castle, party);
            if (helper != null)
            {
                helper.Position = castle.GatePosition;
                helper.BesiegerCamp = siege.BesiegerCamp;
                besiegers.Add(helper);
            }

            Log.Info("[autotest] capture check: " + string.Join(" and ", besiegers.Select(p => p.Name)) + " of " + party.ActualClan.Kingdom.Name +
                     " besiege " + castle.Name + " (" + castle.OwnerClan?.Name + " of " + castle.MapFaction.Name + ") and win.");
            CampaignEventDispatcher.Instance.SiegeCompleted(castle, party, true, MapEvent.BattleTypes.Siege);
            return castle;
        }
    }
}
