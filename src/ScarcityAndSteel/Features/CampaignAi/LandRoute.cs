using System.Linq;
using Helpers;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// Whether a party can walk to a place at all, for the orders this mod adds to the game's own (DECISIONS WS4). Those are
    /// orders by land, to somebody or somewhere near as the crow flies. On the game's own map that is always somewhere a road
    /// leads; War Sails' has islands and straits, and a lord told to walk across one would stand on the shore. The game's own
    /// options don't need this: they say themselves whether they go by land or by sea. Without War Sails always yes, and
    /// nothing is worked out.
    /// </summary>
    internal static class LandRoute
    {
        /// <summary>A way round that is longer than this is no way: twice the straight line, and a bay.</summary>
        private const float Longest = 2f;
        private const float Bay = 60f;

        /// <summary>The game's distance for "no way there" is far beyond any map (100,000,000 and more).</summary>
        private const float NoRoad = 1000000f;

        internal static long Refused;

        internal static bool Reaches(MobileParty party, Settlement place)
        {
            if (!GameWorld.WarSails || party == null || place == null || party.CurrentSettlement == place) return true;
            var most = Longest * party.Position.Distance(place.GatePosition) + Bay;
            return Count(DistanceHelper.FindClosestDistanceFromMobilePartyToSettlement(party, place, MobileParty.NavigationType.Default, most, out _, out _));
        }

        internal static bool Reaches(MobileParty party, MobileParty other)
        {
            if (!GameWorld.WarSails || party == null || other == null) return true;
            var most = Longest * party.Position.Distance(other.Position) + Bay;
            return Count(DistanceHelper.FindClosestDistanceFromMobilePartyToMobileParty(party, other, MobileParty.NavigationType.Default, most, out _, out _));
        }

        /// <summary>
        /// Whether a town is cut off by the sea: no road by land to half of the other towns. An island of War Sails' map is;
        /// without the DLC no town is.
        /// </summary>
        internal static bool CutOff(Settlement town)
        {
            if (!GameWorld.WarSails) return false;
            var distances = Campaign.Current.Models.MapDistanceModel;
            var others = Town.AllTowns.Where(each => each?.Settlement != null && each.Settlement != town).Select(each => each.Settlement).ToList();
            var near = others.Count(each => distances.GetDistance(town, each, false, false, MobileParty.NavigationType.Default) < NoRoad);
            return near * 2 < others.Count;
        }

        private static bool Count(bool reaches)
        {
            if (!reaches) Refused++;
            return reaches;
        }
    }
}
