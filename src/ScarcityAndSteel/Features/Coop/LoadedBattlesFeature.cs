using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// Battles that were going on when a single-player campaign was saved (DECISIONS CO39). Coop 0.1.9 tells its players
    /// about a battle by the battle's id. It names every battle that begins in a session, but the game itself gives them
    /// none, so when a campaign begun in single-player is hosted for the first time, Coop leaves the ones in the save out:
    /// the players' games load them too, never hear that they end, and keep those parties in a fight that is long over. Here
    /// the server gives each of them an id before Coop makes its list (when the map opens). The save keeps it, so the
    /// players' games load the same id.
    /// </summary>
    public sealed class LoadedBattlesFeature : Feature
    {
        private const string Prefix = "loaded_";

        private static int _named;

        public override string Id => "coop.loaded_battles";

        public override void OnGameInitializationFinished(Game game)
        {
            _named = 0;
            var battles = NetworkRole.IsCoopServer ? Campaign.Current?.MapEventManager?.MapEvents : null;
            if (battles == null) return;
            var taken = new HashSet<string>(battles.Select(b => b.StringId));
            int number = 0;
            foreach (var battle in battles)
            {
                if (!string.IsNullOrEmpty(battle.StringId)) continue;
                do number++;
                while (taken.Contains(Prefix + number));
                battle.StringId = Prefix + number;
                _named++;
            }

            if (_named > 0) Log.Info("[" + Id + "] " + _named + " battle(s) that were going on in the single-player save got an id, so that the players hear when they end.");
        }

        public override string Describe() => _named + " battle(s) of a single-player save named for the players";
    }
}
