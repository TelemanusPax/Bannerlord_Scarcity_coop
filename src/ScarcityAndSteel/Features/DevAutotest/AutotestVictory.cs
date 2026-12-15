using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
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
    /// /sns_autotest_victory: the skill XP for a battle that players fight themselves (DECISIONS SK42), checked on a Coop
    /// server in a running campaign that is never saved. A player's party attacks an enemy lord's, men of both sides fall,
    /// the player's side is declared the winner and the battle is closed. Each hero of the player's clan in the party must
    /// then hold exactly the XP that the losses of the losing side are worth. Twice: with the losses recorded as Coop's
    /// server does it for a battle fought by players (for the party alone, so the game's own total stays 0), and as the game
    /// counts them when it resolves a battle itself (both), where they must not count twice. XP that the game itself gives
    /// for the battle shows as a surplus in single skills, while the award is spread over all of them; the check names it.
    /// </summary>
    internal static class AutotestVictory
    {
        private static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_victory");

        private const string Feature = "dev.autotest";
        private const int Killed = 8;
        private const int Wounded = 5;
        private const int Fled = 4;
        private const int OwnKilled = 3;

        /// <summary>The pool is a sum of eighteen skills, each kept as a float of up to some millions.</summary>
        private const double Tolerance = 2;

        /// <summary>So many skills of a hero may have a surplus from the game's own rules.</summary>
        private const int OwnRules = 2;

        private static bool _done;

        internal static void Run()
        {
            if (!Requested || _done || !NetworkRole.IsCoopServer) return;
            _done = true;
            try
            {
                var party = MobileParty.All.Where(p => PlayerHeroes.IsPlayerParty(p) && p.LeaderHero != null && p.MapEvent == null && p.MapFaction != null &&
                                                       MobileParty.AllLordParties.Any(l => Suits(p, l)))
                    .OrderByDescending(p => p.MemberRoster.TotalManCount).FirstOrDefault();
                if (party == null)
                {
                    Log.Error(Feature, "victory check: no player's party with an enemy lord to fight.");
                    return;
                }

                var parked = !party.IsActive; // Coop parks the parties of players who are away
                if (party.CurrentSettlement != null) LeaveSettlementAction.ApplyForParty(party);
                party.IsActive = true;
                Fight(party, "fought by players", true);
                Fight(party, "resolved by the game", false);
                if (parked) party.IsActive = false;
            }
            catch (Exception ex)
            {
                Log.Error(Feature, ex, "victory check");
            }
        }

        private static bool Suits(MobileParty party, MobileParty lord)
            => lord.IsActive && lord.LeaderHero != null && lord.Army == null && lord.AttachedTo == null && lord.CurrentSettlement == null && lord.MapEvent == null &&
               lord.BesiegerCamp == null && !lord.IsCurrentlyAtSea && !lord.IsDisbanding && !PlayerHeroes.IsPlayerParty(lord) && lord.MapFaction != null &&
               FactionManager.IsAtWarAgainstFaction(party.MapFaction, lord.MapFaction) && lord.MemberRoster.TotalHealthyCount >= 2 * (Killed + Wounded + Fled);

        private static void Fight(MobileParty party, string how, bool asCoopRecords)
        {
            var lord = MobileParty.AllLordParties.First(l => Suits(party, l));
            party.Position = lord.Position;
            StartBattleAction.ApplyStartBattle(party, lord);
            var battle = lord.MapEvent;
            if (battle == null || party.MapEvent != battle)
            {
                Log.Error(Feature, "victory check, " + how + ": the battle did not start.");
                return;
            }

            var losers = battle.DefenderSide;
            if (!asCoopRecords) losers.MakeReadyForSimulation(null, lord.Party.NumberOfHealthyMembers);
            var beaten = losers.Parties.First(p => p.Party == lord.Party);
            var leader = AccessTools.Field(typeof(MapEventSide), "LeaderSimulationModifier")?.GetValue(losers) as float? ?? 0f;
            var power = Campaign.Current.Models.MilitaryPowerModel;
            double strength = 0;
            var fallen = Men(beaten, Killed + Wounded + Fled);
            for (var i = 0; i < fallen.Count; i++)
            {
                var worth = (double)power.GetTroopPower(fallen[i].Troop, losers.MissionSide, battle.SimulationContext, leader);
                var descriptor = fallen[i].Descriptor;
                if (i < Killed)
                {
                    strength += worth;
                    if (asCoopRecords) beaten.OnTroopKilled(descriptor);
                    else losers.OnTroopKilled(descriptor);
                }
                else if (i < Killed + Wounded)
                {
                    strength += worth;
                    if (asCoopRecords) beaten.OnTroopWounded(descriptor);
                    else losers.OnTroopWounded(descriptor);
                }
                else
                {
                    strength += 0.1 * worth;
                    if (asCoopRecords) beaten.OnTroopRouted(descriptor);
                    else losers.OnTroopRouted(descriptor, false);
                }
            }

            // The winner's own losses are worth nothing.
            var winners = battle.AttackerSide.Parties.First(p => p.Party == party.Party);
            foreach (var man in Men(winners, OwnKilled)) winners.OnTroopKilled(man.Descriptor);

            battle.SetOverrideWinner(BattleSideEnum.Attacker);
            var heroes = party.MemberRoster.GetTroopRoster().Select(e => e.Character?.HeroObject).Where(h => h != null && h.IsAlive && PlayerHeroes.IsPlayerLike(h)).ToList();
            var skills = SkillPoolService.AllSkills();
            var before = heroes.Select(h => SkillPoolService.ReadSlots(h, skills)).ToList();
            var counted = losers.CasualtyStrength;
            battle.FinalizeEvent();

            var xp = SkillAwards.BattleXp(strength, Settings.Double(K.SkillsAwardXpPerStrength));
            var right = xp > 0 && heroes.Count > 0 && (counted <= 0f) == asCoopRecords;
            var got = new List<string>();
            for (var i = 0; i < heroes.Count; i++)
            {
                SkillAwards.Deposit(before[i], xp, SkillPoolService.Curve()); // what the award alone makes of the skills
                var after = SkillPoolService.ReadSlots(heroes[i], skills);
                var surplus = after.Zip(before[i], (a, b) => (a.Id, Xp: a.Xp - b.Xp)).Where(s => Math.Abs(s.Xp) > Tolerance).ToList();
                right &= surplus.Count <= OwnRules && surplus.All(s => s.Xp > 0);
                got.Add(surplus.Count == 0 ? "the award" : "the award and " + string.Join(", ", surplus.Select(s => s.Id + " " + Number(s.Xp))) + " by the game's own rules");
            }

            var text = "victory check, " + how + ": " + Killed + " enemies killed, " + Wounded + " wounded, " + Fled + " fled, strength " + Number(strength) +
                       " (the game's own total: " + Number(counted) + "), so " + Number(xp) + " XP each for " + heroes.Count + " heroes; they got: " +
                       string.Join("; ", got);
            if (right) Log.Info("[autotest] " + text + ". As it should be.");
            else Log.Error(Feature, text + ". That is wrong.");
        }

        /// <summary>The first men of a party, no heroes, who still stand.</summary>
        private static List<TaleWorlds.CampaignSystem.Roster.FlattenedTroopRosterElement> Men(MapEventParty party, int count)
            => party.Troops.Where(t => t.Troop != null && !t.Troop.IsHero && !t.IsKilled && !t.IsWounded && !t.IsRouted).Take(count).ToList();

        private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
