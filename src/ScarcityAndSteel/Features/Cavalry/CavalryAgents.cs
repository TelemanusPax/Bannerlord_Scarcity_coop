using System.Collections.Generic;
using ScarcityAndSteel.Core.Cavalry;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Cavalry
{
    /// <summary>Game-side helpers for the cavalry area (main thread only).</summary>
    internal static class CavalryAgents
    {
        private const ItemObject.ItemUsageSetFlags CouchFlags = ItemObject.ItemUsageSetFlags.RequiresMount | ItemObject.ItemUsageSetFlags.PassiveUsage;

        // Couchability depends only on the item's usages; cache it so the per-tick weapon checks stay cheap.
        private static readonly Dictionary<ItemObject, bool> CouchableCache = new Dictionary<ItemObject, bool>();

        public static void ClearCaches() => CouchableCache.Clear();

        /// <summary>A lance that can be couched: it has a usage that requires a mount and is passive (the game's "polearm_couch").</summary>
        public static bool IsCouchable(MissionWeapon weapon)
        {
            if (weapon.IsEmpty) return false;
            var item = weapon.Item;
            if (item == null) return false;
            if (!CouchableCache.TryGetValue(item, out var couchable))
            {
                couchable = weapon.HasAnyUsageWithItemUsageSetFlags(CouchFlags);
                CouchableCache[item] = couchable;
            }

            return couchable;
        }

        /// <summary>First weapon slot holding a couchable lance, or None.</summary>
        public static EquipmentIndex FindCouchableSlot(Agent agent)
        {
            var equipment = agent.Equipment;
            if (equipment == null) return EquipmentIndex.None;
            for (var i = EquipmentIndex.Weapon0; i <= EquipmentIndex.Weapon3; i++)
            {
                if (IsCouchable(equipment[i])) return i;
            }

            return EquipmentIndex.None;
        }

        /// <summary>
        /// Weight behind a charge (kg): the horse, its harness/armour and the rider's armour, from the spawn
        /// equipment (identical on every machine). An unknown horse counts as <paramref name="fallbackHorseKg"/>.
        /// </summary>
        public static float ChargeWeightKg(Agent horse, float fallbackHorseKg)
        {
            var weight = 0f;
            var knownHorse = false;
            var equipment = horse?.SpawnEquipment;
            if (equipment != null)
            {
                var horseItem = equipment[EquipmentIndex.Horse];
                if (!horseItem.IsEmpty)
                {
                    weight += horseItem.GetEquipmentElementWeight();
                    knownHorse = true;
                }

                weight += equipment.GetTotalWeightOfArmor(false);
            }

            if (!knownHorse) weight += fallbackHorseKg;

            var riderEquipment = horse?.RiderAgent?.SpawnEquipment;
            if (riderEquipment != null) weight += riderEquipment.GetTotalWeightOfArmor(true);
            return weight;
        }

        public static V2 ToV2(Vec2 v) => new V2(v.x, v.y);

        public static Vec2 ToVec2(V2 v) => new Vec2(v.X, v.Y);

        public static V2 Pos(Agent agent) => ToV2(agent.Position.AsVec2);

        /// <summary>Horse speed of a rider (or the agent's own speed on foot), m/s.</summary>
        public static float GroundSpeed(Agent agent)
        {
            var mount = agent.MountAgent;
            return (mount ?? agent).GetCurrentVelocity().Length;
        }

        /// <summary>Keeps a target inside the battle area: outside points move to the boundary and then inward.</summary>
        public static Vec2 ClampInside(Mission mission, Vec2 point, Vec2 inwardReference, float margin)
        {
            if (mission == null || mission.IsPositionInsideBoundaries(point)) return point;
            var edge = mission.GetClosestBoundaryPosition(point);
            var inward = inwardReference - edge;
            var len = inward.Length;
            if (len < 1e-3f) return edge;
            var step = margin < len ? margin : len * 0.5f;
            return edge + inward * (step / len);
        }

        /// <summary>Counts active enemy humans of <paramref name="team"/> within <paramref name="radius"/> of a point.</summary>
        /// <param name="mounted">True: count riders only; false: count men on foot only.</param>
        /// <param name="stopAt">Stop counting once this many were found.</param>
        public static int CountEnemies(Mission mission, Team team, Vec2 point, float radius, bool mounted, int stopAt)
        {
            if (mission == null || team == null || radius <= 0f) return 0;
            var count = 0;
            var radiusSq = radius * radius;
            var search = AgentProximityMap.BeginSearch(mission, point, radius);
            while (search.LastFoundAgent != null)
            {
                var other = search.LastFoundAgent;
                if (other.IsActive() && other.IsHuman && other.HasMount == mounted && other.Team != null && other.Team.IsEnemyOf(team) &&
                    other.Position.AsVec2.DistanceSquared(point) <= radiusSq)
                {
                    count++;
                    if (count >= stopAt) break;
                }

                AgentProximityMap.FindNext(mission, ref search);
            }

            return count;
        }

        /// <summary>True if any active enemy human (on foot or mounted) is within the radius.</summary>
        public static bool AnyEnemyWithin(Mission mission, Agent agent, float radius)
        {
            var team = agent.Team;
            if (mission == null || team == null || radius <= 0f) return false;
            var point = agent.Position.AsVec2;
            var radiusSq = radius * radius;
            var search = AgentProximityMap.BeginSearch(mission, point, radius);
            while (search.LastFoundAgent != null)
            {
                var other = search.LastFoundAgent;
                if (other != agent && other.IsActive() && other.IsHuman && other.Team != null && other.Team.IsEnemyOf(team) &&
                    other.Position.AsVec2.DistanceSquared(point) <= radiusSq)
                {
                    return true;
                }

                AgentProximityMap.FindNext(mission, ref search);
            }

            return false;
        }

        /// <summary>Infantry or archers (not a cavalry or horse-archer formation) with men left.</summary>
        public static bool IsFootFormation(Formation formation)
        {
            if (formation == null || formation.CountOfUnits <= 0) return false;
            var q = formation.QuerySystem;
            if (q == null) return !formation.HasAnyMountedUnit;
            return !q.IsCavalryFormation && !q.IsRangedCavalryFormation;
        }
    }
}
