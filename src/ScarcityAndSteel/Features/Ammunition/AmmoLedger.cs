using System.Collections.Generic;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;

namespace ScarcityAndSteel.Features.Ammunition
{
    /// <summary>
    /// Ammunition actually shot in the player's battle missions, in full loads per party. Filled by
    /// <see cref="AmmunitionMissionLogic"/> on the authority (single player only: a Coop client is not the authority and
    /// the Coop server runs no missions) and consumed by <see cref="AmmunitionCampaignBehavior"/> when that map event
    /// ends, or, for a party that leaves the battle before it ends, when it leaves (<see cref="TakeParty"/>). A second
    /// mission of the same battle (after a retreat) keeps adding up, and starts from what is left of each party's
    /// stock once this battle's earlier shots are taken off (<see cref="Snapshot"/>), so a retreat and a new attack
    /// don't refill the quivers. Not saved: a battle interrupted by save/load falls back to the estimate.
    /// </summary>
    internal static class AmmoLedger
    {
        private static readonly Dictionary<PartyBase, double> Loads = new Dictionary<PartyBase, double>();
        private static MapEvent _mapEvent;

        public static void Begin(MapEvent mapEvent)
        {
            if (mapEvent == _mapEvent) return; // another mission of the same battle keeps adding up
            _mapEvent = mapEvent;
            Loads.Clear();
        }

        /// <summary>A party took part in the measured fight (even if it never shot).</summary>
        public static void Register(PartyBase party)
        {
            if (party != null && _mapEvent != null && !Loads.ContainsKey(party)) Loads[party] = 0;
        }

        public static void AddLoads(PartyBase party, double loads)
        {
            if (party == null || _mapEvent == null || loads <= 0) return;
            Loads.TryGetValue(party, out var current);
            Loads[party] = current + loads;
        }

        /// <summary>Hands out (and forgets) the measurement of a map event, or null if it was not measured.</summary>
        public static Dictionary<PartyBase, double> Take(MapEvent mapEvent)
        {
            if (mapEvent == null || mapEvent != _mapEvent) return null;
            var result = new Dictionary<PartyBase, double>(Loads);
            Clear();
            return result;
        }

        /// <summary>
        /// A party leaves a map event that goes on without it: hands out (and forgets) its measured loads. False (and
        /// 0) if this map event was not measured; true and 0 if it was but the party did not shoot in it.
        /// </summary>
        public static bool TakeParty(MapEvent mapEvent, PartyBase party, out double loads)
        {
            loads = 0;
            if (mapEvent == null || party == null || mapEvent != _mapEvent) return false;
            if (Loads.TryGetValue(party, out loads)) Loads.Remove(party);
            return true;
        }

        /// <summary>
        /// Loads each party has shot so far in this map event's earlier missions (a copy; empty for a new map event).
        /// Not deducted until the battle ends, so the next mission takes them off the stock first.
        /// </summary>
        public static Dictionary<PartyBase, double> Snapshot(MapEvent mapEvent)
        {
            return mapEvent != null && mapEvent == _mapEvent
                ? new Dictionary<PartyBase, double>(Loads)
                : new Dictionary<PartyBase, double>();
        }

        public static void Clear()
        {
            _mapEvent = null;
            Loads.Clear();
        }
    }
}
