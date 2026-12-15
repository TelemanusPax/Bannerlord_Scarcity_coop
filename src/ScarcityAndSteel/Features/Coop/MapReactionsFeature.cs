using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.CampaignAi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// Parties near a player react as quickly as in single-player (DECISIONS CO35). In single-player every party is offered
    /// a turn to think every frame, and its own timer (<c>MobilePartyAi._nextAiCheckTime</c>) makes that a new decision
    /// every 5 to 10 in-game minutes. Coop's server instead visits 100 parties every tenth of a second, in turn, so each
    /// party of a campaign decides once every second or two of real time: hours of campaign time on fast-forward. A lord
    /// notices a hostile army at 9 map units and needs a new decision after every short leg of his flight, so he stood
    /// still until the army was on him, or ran one leg and stopped. Here the parties around each player get the game's own
    /// turn every frame again. Co-op server only; nothing is saved.
    /// </summary>
    public sealed class MapReactionsFeature : Feature
    {
        internal const string FeatureId = "coop.map_reactions";

        public override string Id => FeatureId;

        public override string ToggleKey => K.CoopMapReactions;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter) => MapReactions.Start();

        public override void OnGameEnd(Game game)
        {
            MapReactions.Stop();
            PlayerParties.Forget();
        }

        public override string Describe() => MapReactions.Describe();
    }

    /// <summary>
    /// After the game's "every party thinks" step, where Coop's server runs its own round instead. The postfix runs on the
    /// same worker thread as the step itself (the game starts it as a task at the end of a campaign tick and waits for it
    /// before the next), so the extra turns run where the game runs its own.
    /// </summary>
    [HarmonyPatch(typeof(Campaign), "PartiesThink")]
    internal static class MapReactionsPatch
    {
        private static bool Prepare() => NetworkRole.CoopEnabled;

        private static void Postfix(Campaign __instance, float dt) => MapReactions.Current?.Think(__instance, dt);
    }

    /// <summary>
    /// The state of one campaign. Made and dropped on the main thread at the campaign's start and end, used only by the
    /// worker thread in between, so nothing of an ended campaign is kept.
    /// </summary>
    internal sealed class MapReactions
    {
        /// <summary>Autotest: on or off whatever the setting says; null in play.</summary>
        internal static bool? ForceForTest;

        private static volatile MapReactions _current;
        private static Action<MobilePartyAi, float> _tick;
        private static AccessTools.FieldRef<MobilePartyAi, CampaignTime> _nextCheck;
        private static bool _bound;

        private readonly HashSet<MobileParty> _near = new HashSet<MobileParty>();
        private readonly HashSet<MobileParty> _failed = new HashSet<MobileParty>();
        private bool _errorLogged;
        private long _decisions;
        private long _ticks;
        private long _turns;
        private int _most;

        internal static MapReactions Current => _current;

        internal static void Start() => _current = new MapReactions();

        internal static void Stop() => _current = null;

        internal static string Describe()
        {
            if (!NetworkRole.IsCoopServer) return "co-op server only (this game is " + NetworkRole.Name + ")";
            var state = _current;
            return state == null
                ? "no campaign"
                : state._decisions + " extra decisions by parties near players, at most " + state._most + " parties at once" +
                  (state._turns > 0 ? ", " + (1000.0 * state._ticks / Stopwatch.Frequency / state._turns).ToString("0.###", CultureInfo.InvariantCulture) + " ms a campaign tick" : string.Empty) +
                  (state._failed.Count > 0 ? ", " + state._failed.Count + " left out after an error" : string.Empty);
        }

        internal void Think(Campaign campaign, float dt)
        {
            if (dt <= 0f || campaign == null || !NetworkRole.IsCoopServer) return;
            if (!(ForceForTest ?? Settings.On(K.CoopMapReactions)) || !Bind()) return;
            try
            {
                var began = Stopwatch.GetTimestamp();
                var players = PlayerParties.Of(campaign);
                _near.Clear();
                foreach (var player in players) AddNeighbours(player, players);
                if (_near.Count > _most) _most = _near.Count;
                foreach (var party in _near) Offer(party, dt);
                _ticks += Stopwatch.GetTimestamp() - began;
                _turns++;
            }
            catch (Exception ex)
            {
                Error(ex, "offering turns to the parties near players");
            }
        }

        /// <summary>
        /// The game's own turn for one party: it returns at once unless the party's timer says it is time for a decision.
        /// Coop's rules on who may think (no players' parties, no disabled ones) sit on the same method.
        /// </summary>
        private void Offer(MobileParty party, float dt)
        {
            if (_failed.Contains(party)) return;
            try
            {
                var ai = party.Ai;
                if (ai == null) return;
                var before = _nextCheck(ai);
                _tick(ai, dt);
                if (_nextCheck(ai) != before) _decisions++;
            }
            catch (Exception ex)
            {
                // Coop's own round still visits it, with its own handling of parties whose AI fails.
                _failed.Add(party);
                Error(ex, "the turn of party " + party.StringId);
            }
        }

        private void AddNeighbours(MobileParty player, MobileParty[] players)
        {
            if (!player.IsActive || player.CurrentSettlement != null) return;
            var search = MobileParty.StartFindingLocatablesAroundPosition(player.Position.ToVec2(), Settings.Float(K.CoopMapReactionsDistance));
            for (var party = MobileParty.FindNextLocatable(ref search); party != null; party = MobileParty.FindNextLocatable(ref search))
            {
                if (party.IsActive && Array.IndexOf(players, party) < 0) _near.Add(party);
            }
        }

        private static bool Bind()
        {
            if (_bound) return _tick != null && _nextCheck != null;
            _bound = true;
            try
            {
                var tick = AccessTools.Method(typeof(MobilePartyAi), "Tick");
                _tick = tick == null ? null : AccessTools.MethodDelegate<Action<MobilePartyAi, float>>(tick);
                _nextCheck = AccessTools.FieldRefAccess<MobilePartyAi, CampaignTime>("_nextAiCheckTime");
            }
            catch (Exception ex)
            {
                Log.Error(MapReactionsFeature.FeatureId, ex, "finding MobilePartyAi.Tick");
            }

            if (_tick != null && _nextCheck != null) return true;
            Log.Warn("[" + MapReactionsFeature.FeatureId + "] MobilePartyAi.Tick or its timer was not found; parties near players keep Coop's pace.");
            return false;
        }

        private void Error(Exception ex, string what)
        {
            if (_errorLogged) return;
            _errorLogged = true;
            Log.Error(MapReactionsFeature.FeatureId, ex, what);
        }
    }
}
