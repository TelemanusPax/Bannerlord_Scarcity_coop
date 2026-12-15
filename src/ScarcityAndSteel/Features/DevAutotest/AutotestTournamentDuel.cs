using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using HarmonyLib;
using SandBox.Tournaments.MissionLogics;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Towns;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The co-op tournament duel draw, checked in a real campaign. The check names its players itself (the main hero and a
    /// second hero), and only they count while it runs: single-player has one player, a Coop server's main hero is not
    /// a player, and a loaded co-op save has real players of its own. It builds a tournament bracket the way Coop's server does (the game's
    /// TournamentBehavior.CreateTournamentTree, then FillParticipants with a shuffled field) and checks that round one
    /// became eight matches of two with the two players in match one; then the same draw with one player, which must
    /// stay the game's own.
    /// </summary>
    internal static class AutotestTournamentDuel
    {
        private static readonly AccessTools.FieldRef<TournamentBehavior, TournamentGame> GameField =
            AccessTools.FieldRefAccess<TournamentBehavior, TournamentGame>("_tournamentGame");

        public static void Check()
        {
            // The vanilla baseline (DevFlags.Vanilla) loads no feature patches, so there is no duel draw to check.
            if (DevFlags.Vanilla || !NetworkRole.IsAuthority || !Settings.On(K.TownsTournamentDuels) || Campaign.Current?.TournamentManager == null) return;
            try
            {
                var game = Town.AllTowns.Select(t => Campaign.Current.TournamentManager.GetTournamentGame(t)).FirstOrDefault(g => g != null);
                if (game == null)
                {
                    Log.Info("[autotest] tournament duel draw: no town holds a tournament, so the draw was not checked.");
                    return;
                }

                var characters = game.GetParticipantCharacters(game.Town.Settlement, true).ToList();
                if (characters.Count != TournamentBehavior.ParticipantCount)
                {
                    Log.Info("[autotest] tournament duel draw: " + game.Town.Name + " drew " + characters.Count + " fighters, so the draw was not checked.");
                    return;
                }

                // Two players: the main hero (put in if the draw left it out) and another hero of the field.
                var main = Hero.MainHero?.CharacterObject;
                if (main == null) return;
                if (!characters.Contains(main)) characters[characters.Count - 1] = main;
                var second = characters.FirstOrDefault(c => c != main && c.IsHero && c.HeroObject != null);
                if (second == null)
                {
                    Log.Info("[autotest] tournament duel draw: no second hero in " + game.Town.Name + "'s field, so the draw was not checked.");
                    return;
                }

                TournamentDuelDrawPatch.TestPlayers.Add(main.HeroObject);
                TournamentDuelDrawPatch.TestPlayers.Add(second.HeroObject);
                string paired = Draw(game, characters, main, second, true);
                TournamentDuelDrawPatch.TestPlayers.Remove(second.HeroObject);
                string single = Draw(game, characters, main, second, false);
                if (paired == null && single == null)
                {
                    Log.Info("[autotest] tournament duel draw ok in " + game.Town.Name + ": with two players round one is eight matches of two, " +
                             "match one " + main.Name + " against " + second.Name + "; with one player the game's own draw is kept.");
                }
                else
                {
                    Log.Error("dev.autotest", "tournament duel draw: " + (paired ?? single));
                }
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "tournament duel draw");
            }
            finally
            {
                TournamentDuelDrawPatch.TestPlayers.Clear();
            }
        }

        /// <summary>One bracket, drawn the way Coop's server draws it. Returns null when it is as expected, else what is wrong.</summary>
        private static string Draw(TournamentGame game, List<CharacterObject> characters, CharacterObject main, CharacterObject second, bool twoPlayers)
        {
            var behavior = (TournamentBehavior)FormatterServices.GetUninitializedObject(typeof(TournamentBehavior));
            GameField(behavior) = game;
            AccessTools.Property(typeof(TournamentBehavior), nameof(TournamentBehavior.Rounds)).SetValue(behavior, new TournamentRound[4]);
            var participants = characters.Select((c, i) => new TournamentParticipant(c, new UniqueTroopDescriptor(1000 + i))).ToList();
            // A shuffled field with the players away from the front, as Coop's random order would leave them.
            var rest = participants.Where(p => p.Character != main && p.Character != second).ToList();
            rest.Insert(5, participants.First(p => p.Character == main));
            rest.Insert(11, participants.First(p => p.Character == second));
            AccessTools.Method(typeof(TournamentBehavior), "CreateTournamentTree").Invoke(behavior, null);
            AccessTools.Method(typeof(TournamentBehavior), "FillParticipants").Invoke(behavior, new object[] { rest });

            var first = behavior.Rounds[0];
            if (behavior.Rounds.Any(r => r == null)) return "a round is missing after the draw.";
            if (first.Matches.Any(m => m.Participants.Count() != m.Teams.Sum(t => t.TeamSize)))
                return "a round-one match was not filled (" + (twoPlayers ? "two players" : "one player") + ").";
            if (!twoPlayers)
                return TournamentDuelDrawPatch.LastPairedPlayers == 0 ? null : "the draw was changed with one player.";
            if (TournamentDuelDrawPatch.LastPairedPlayers != 2) return "the draw did not pair the two players.";
            if (first.Matches.Length != 8 || first.Matches.Any(m => m.Teams.Count() != 2 || m.Teams.Any(t => t.TeamSize != 1)))
                return "round one is " + first.Matches.Length + " matches, not eight of one against one.";
            var opening = first.Matches[0].Participants.Select(p => p.Character).ToList();
            if (!(opening.Contains(main) && opening.Contains(second)))
                return "match one is " + string.Join(" and ", opening.Select(c => c.Name.ToString())) + ", not the two players.";
            int nextRound = behavior.Rounds[1].Matches.Sum(m => m.Teams.Sum(t => t.TeamSize));
            return nextRound == 8 ? null : "round two takes " + nextRound + " fighters, not the eight winners.";
        }
    }
}
