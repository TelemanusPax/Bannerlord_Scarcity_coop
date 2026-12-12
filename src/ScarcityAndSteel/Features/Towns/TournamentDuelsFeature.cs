using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using SandBox.Tournaments.MissionLogics;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Towns;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.TournamentGames;

namespace ScarcityAndSteel.Features.Towns
{
    /// <summary>
    /// Player duels (DECISIONS CO30): in a co-op tournament that two or more players entered, round one is fought one
    /// against one and the players are drawn against each other (<see cref="TournamentDuels"/>), so the tournament opens
    /// with a live duel between them. Coop builds a shared tournament's bracket on its server with the game's own
    /// TournamentBehavior.CreateTournamentTree and FillParticipants, and plays every match a player is in live, each
    /// player controlling their own fighter; <see cref="TournamentDuelDrawPatch"/> changes round one just before the
    /// game fills it. The game's own draw sometimes produces this format (eight matches of two). Tournament fights never
    /// change a hero's health. Single-player is unchanged (one player).
    /// </summary>
    public sealed class TournamentDuelsFeature : Feature
    {
        internal const string FeatureId = "towns.tournament_duels";

        public override string Id => FeatureId;

        public override string ToggleKey => K.TownsTournamentDuels;

        public override string Describe()
            => "co-op tournaments entered by two or more players open with one-against-one matches between the players";
    }

    [HarmonyPatch(typeof(TournamentBehavior), "FillParticipants")]
    internal static class TournamentDuelDrawPatch
    {
        private static readonly AccessTools.FieldRef<TournamentBehavior, TournamentGame> GameField =
            AccessTools.FieldRefAccess<TournamentBehavior, TournamentGame>("_tournamentGame");

        /// <summary>Heroes that count as players in the autotest's check of the draw (single-player has one player).</summary>
        internal static readonly HashSet<Hero> TestPlayers = new HashSet<Hero>();

        /// <summary>The last draw this patch changed: how many players it paired (0 = none), for the autotest.</summary>
        internal static int LastPairedPlayers { get; private set; }

        internal static bool IsPlayer(TournamentParticipant participant)
        {
            var hero = participant?.Character?.HeroObject;
            if (hero == null) return false;
            // The autotest's draw check names its players, and then only they count (a loaded co-op save has real ones too).
            return TestPlayers.Count > 0 ? TestPlayers.Contains(hero) : PlayerHeroes.IsHumanPlayer(hero);
        }

        private static void Prefix(TournamentBehavior __instance, List<TournamentParticipant> participants)
        {
            try
            {
                LastPairedPlayers = 0;
                // The bracket is drawn where campaign state is decided (the Coop server, or single-player); Coop sends
                // it to the players.
                if (!NetworkRole.IsAuthority || !Settings.On(K.TownsTournamentDuels)) return;
                if (__instance == null || participants == null || __instance.CurrentRoundIndex != 0) return;
                var rounds = __instance.Rounds;
                if (rounds == null || rounds.Length < 2 || rounds[0] == null) return;

                int players = participants.Count(IsPlayer);
                if (!TournamentDuels.Applies(players, participants.Count)) return;

                // Round one must still be the empty round the game just built, sized for this field.
                var first = rounds[0];
                if (first.Matches == null || first.Matches.Any(m => m == null || m.Participants.Any())) return;
                int capacity = first.Matches.Sum(m => m.Teams.Sum(t => t.TeamSize));
                if (capacity != participants.Count) return;

                var game = GameField(__instance);
                if (game == null) return;
                rounds[0] = new TournamentRound(participants.Count, TournamentDuels.Matches(participants.Count), TournamentDuels.Teams,
                    TournamentDuels.Matches(participants.Count), game.Mode);

                var order = TournamentDuels.PlayersFirst(participants, IsPlayer);
                participants.Clear();
                participants.AddRange(order);
                LastPairedPlayers = players;
                Log.Info("[" + TournamentDuelsFeature.FeatureId + "] " + TournamentDuels.Describe(players, game.Town?.Name?.ToString()));
            }
            catch (Exception ex)
            {
                Log.Error(TournamentDuelsFeature.FeatureId, ex, "FillParticipants");
            }
        }
    }
}
