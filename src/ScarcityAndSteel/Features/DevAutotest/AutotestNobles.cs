using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_nobles: who captures the beaten lords (DECISIONS RE47), on a Coop server in a running campaign that is
    /// never saved. The players' parties and two lords on their side beat up to a dozen enemy lords; one player did nearly all
    /// of the fighting and the other none that was counted, as for the player in the report. None of the lords is wounded. Logged:
    /// how many each party took at once, and two minutes later, when players who are away have had their time to decide.
    /// Then a battle between lords only.
    /// </summary>
    internal static class AutotestNobles
    {
        private const int MostLords = 12;
        private const string Feature = "dev.autotest";
        private static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_nobles");

        private static bool _done;
        private static List<Hero> _beaten;
        private static DateTime _since;

        /// <summary>The run waits for the second look.</summary>
        internal static bool Busy => Requested && (!_done || _beaten != null);

        /// <summary>With -Join: lords who are in no party just now ride with the opponents of the player's test battle, so that they are captured for real.</summary>
        internal static void Join(MobileParty opponents, MobileParty player)
        {
            if (!Requested || _beaten != null) return;
            var lords = Hero.AllAliveHeroes.Where(h => h.IsLord && h.IsActive && !h.IsChild && h.PartyBelongedTo == null && h.GovernorOf == null && !h.IsPrisoner && h.CurrentSettlement != null && !h.IsNoncombatant &&
                                                       h.Clan != null && h.MapFaction != player.MapFaction && h.Clan.Leader != h && !PlayerHeroes.IsPlayerLike(h)).Take(6).ToList();
            foreach (var lord in lords)
            {
                AddHeroToPartyAction.Apply(lord, opponents, false);
                lord.HitPoints = lord.MaxHitPoints;
            }

            _beaten = lords;
            _since = DateTime.UtcNow;
            Log.Info("[autotest] nobles: " + lords.Count + " lords ride with the opponents.");
        }

        /// <summary>With -Join: where the lords are, whenever it changes.</summary>
        internal static void TickJoined()
        {
            if (!Requested || _beaten == null) return;
            var now = Where(_beaten);
            if (now == _where) return;
            _where = now;
            Log.Info("[autotest] nobles now: " + now + ".");
        }

        private static string _where;

        internal static void LogJoined()
        {
            if (Requested && _beaten != null) Log.Info("[autotest] nobles after the player's battle: " + Where(_beaten) + ".");
        }

        internal static void Tick()
        {
            if (!Requested) return;
            try
            {
                if (!_done)
                {
                    _done = true;
                    Fight(false);
                    Fight(NetworkRole.IsCoopServer);
                }
                else if (_beaten != null && (DateTime.UtcNow - _since).TotalSeconds > 140)
                {
                    Log.Info("[autotest] nobles, 150 s later: " + Where(_beaten) + ".");
                    var free = _beaten.Count(h => h.IsAlive && !h.IsPrisoner);
                    if (free > 0) Log.Error(Feature, "nobles check: " + free + " of " + _beaten.Count + " beaten lords are free.");
                    _beaten = null;
                }
            }
            catch (Exception ex)
            {
                _beaten = null;
                Log.Error(Feature, ex, "nobles check");
            }
        }

        private static bool Free(MobileParty lord)
            => lord.IsActive && lord.LeaderHero != null && lord.LeaderHero.IsLord && lord.Army == null && lord.AttachedTo == null && lord.CurrentSettlement == null && lord.MapEvent == null &&
               lord.BesiegerCamp == null && !lord.IsCurrentlyAtSea && !lord.IsDisbanding && !PlayerHeroes.IsPlayerParty(lord) && lord.MapFaction != null && lord.MemberRoster.TotalHealthyCount > 5;

        private static void Fight(bool withPlayers)
        {
            var lords = MobileParty.AllLordParties.Where(Free).ToList();
            var players = withPlayers ? MobileParty.All.Where(p => PlayerHeroes.IsPlayerParty(p) && p.LeaderHero != null && p.MapEvent == null && p.MapFaction != null && !p.LeaderHero.IsPrisoner).ToList() : new List<MobileParty>();
            if (withPlayers && players.Count == 0)
            {
                Log.Error(Feature, "nobles check: no player's party.");
                return;
            }

            var own = withPlayers ? players[0].MapFaction : lords.GroupBy(l => l.MapFaction).OrderByDescending(g => g.Count()).First().Key;
            var enemy = lords.Where(l => l.MapFaction != own).GroupBy(l => l.MapFaction).OrderByDescending(g => FactionManager.IsAtWarAgainstFaction(own, g.Key)).ThenByDescending(g => g.Count()).First();
            if (!FactionManager.IsAtWarAgainstFaction(own, enemy.Key)) DeclareWarAction.ApplyByDefault(own, enemy.Key);
            var winners = players.Concat(lords.Where(l => l.MapFaction == own).Take(2)).ToList();
            var losers = enemy.Take(MostLords).ToList();
            var parked = players.Where(p => !p.IsActive).ToList();
            foreach (var party in players)
            {
                if (party.CurrentSettlement != null) LeaveSettlementAction.ApplyForParty(party);
                party.IsActive = true;
            }

            foreach (var party in winners.Concat(losers)) party.Position = losers[0].Position;
            StartBattleAction.ApplyStartBattle(winners[0], losers[0]);
            var battle = losers[0].MapEvent;
            if (battle == null)
            {
                Log.Error(Feature, "nobles check: the battle did not start.");
                return;
            }

            foreach (var party in winners.Skip(1)) party.Party.MapEventSide = battle.AttackerSide;
            foreach (var party in losers.Skip(1)) party.Party.MapEventSide = battle.DefenderSide;
            var beaten = losers.SelectMany(l => l.MemberRoster.GetTroopRoster()).Select(e => e.Character?.HeroObject).Where(h => h != null && h.IsLord).ToList();
            foreach (var hero in beaten) hero.HitPoints = hero.MaxHitPoints;
            var contribution = AccessTools.Field(typeof(MapEventParty), "_contributionToBattle");
            foreach (var party in battle.AttackerSide.Parties)
                contribution?.SetValue(party, players.Contains(party.Party.MobileParty) ? party.Party == winners[0].Party ? 5000 : 0 : 400);
            var men = losers.Sum(l => l.MemberRoster.TotalHealthyCount);
            var takenBefore = winners.Sum(w => w.PrisonRoster.TotalRegulars);
            battle.SetOverrideWinner(BattleSideEnum.Attacker);
            battle.FinalizeEvent();
            Log.Info("[autotest] nobles, " + (withPlayers ? players.Count + " player(s) and " : string.Empty) + (winners.Count - players.Count) + " lord(s) beat " + losers.Count + " lords' parties with " + beaten.Count +
                     " unwounded nobles and " + men + " men: at once " + Where(beaten) + "; the lords on the winning side took " + (winners.Sum(w => w.PrisonRoster.TotalRegulars) - takenBefore) + " men.");
            if (withPlayers)
            {
                _beaten = beaten;
                _since = DateTime.UtcNow;
            }
            else if (beaten.Any(h => h.IsAlive && !h.IsPrisoner)) Log.Error(Feature, "nobles check: " + beaten.Count(h => h.IsAlive && !h.IsPrisoner) + " of " + beaten.Count + " beaten lords are free.");

            foreach (var party in withPlayers ? new List<MobileParty>() : parked) party.IsActive = false;
        }

        /// <summary>Who has them; no names.</summary>
        private static string Where(List<Hero> heroes)
            => string.Join(", ", heroes.GroupBy(h => !h.IsAlive ? "dead" : !h.IsPrisoner ? h.HeroState.ToString().ToLowerInvariant() : PlayerHeroes.IsPlayerParty(h.PartyBelongedToAsPrisoner?.MobileParty)
                ? "with player " + (MobileParty.All.Where(PlayerHeroes.IsPlayerParty).ToList().IndexOf(h.PartyBelongedToAsPrisoner.MobileParty) + 1) : "with a lord").Select(g => g.Count() + " " + g.Key));
    }
}
