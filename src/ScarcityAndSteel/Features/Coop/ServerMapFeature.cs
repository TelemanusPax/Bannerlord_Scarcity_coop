using SandBox.GauntletUI.Map;
using SandBox.View.Map;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// No names over the parties in the server's window (DECISIONS CO41). Coop's server is a Bannerlord with a map of its
    /// own that nobody plays on, and on it every party of the campaign counts as seen. So the game kept a name plate for each
    /// of them, placed and sorted them all anew every frame, and searched the whole list whenever a party entered a town. In
    /// Middle-earth with its 3,500 parties that was more than half of everything the server did: a day at fast-forward took
    /// 50 to 58 seconds, and takes 26 without them. Here the server takes that one view off its map, by the way the game has
    /// for it. The players' games draw their own names as before.
    /// </summary>
    public sealed class ServerMapFeature : Feature
    {
        private static MapScreen _map;
        private static bool _removed;

        public override string Id => "coop.server_map";

        public override string ToggleKey => K.CoopServerMap;

        /// <summary>Between two frames, when nothing walks through the map's views.</summary>
        public override void OnApplicationTick(float dt)
        {
            if (!NetworkRole.IsCoopServer || !Enabled) return;
            var map = MapScreen.Instance;
            if (map == null || ReferenceEquals(map, _map)) return;
            _map = map;
            var names = map.GetMapView<GauntletMapPartyNameplateView>();
            if (names == null)
            {
                Log.Warn("[" + Id + "] the server's map has no view of the names over parties that could be taken off (another version of the game?).");
                return;
            }

            map.RemoveMapView(names);
            _removed = true;
            Log.Info("[" + Id + "] the server's own map shows no names over parties, which leaves it more time for the campaign.");
        }

        public override void OnGameEnd(Game game)
        {
            _map = null;
            _removed = false;
        }

        public override string Describe() => _removed ? "no names over parties on the server's map" : "for a co-op server's map";
    }
}
