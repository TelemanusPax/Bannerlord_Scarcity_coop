using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Helpers;
using ScarcityAndSteel.Core.CampaignAi;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// Looters keep away from settlements (DECISIONS CA17): never within ai.looters.town_radius of a town, and not
    /// within ai.looters.village_radius of a village unless they number ai.looters.large_party healthy troops or more.
    /// The game's only hourly order for looters is "patrol around your home settlement", the town or village they
    /// spawned at, so they crowd its gates. Here:
    ///  * <see cref="LooterZoneReceiver"/> drops options that lead into a zone and moves a looter whose patrol or
    ///    position is in one to a new patrol centre outside (existing looters leave within an hour of loading a save);
    ///  * <see cref="LooterAiModel"/> stops them chasing anyone inside a zone (or chasing at all while they are in
    ///    one) and lets them wander a little around their patrol point instead of parking on it;
    ///  * <see cref="LooterSpawnPatch"/> spawns new looters outside the zones.
    /// Castles, hideouts and other bandits are not affected. Authority only (single player, or the Coop server, where
    /// the game's party AI runs; Coop sends the parties' movements to the players). Nothing is saved. Every search for a
    /// point goes through <see cref="LooterRules.FindPointAround"/>, which refuses a centre off the walkable map: the
    /// game would crash on it (DECISIONS CA18).
    /// </summary>
    public sealed class LooterZonesFeature : Feature
    {
        internal const string FeatureId = "ai.looters";

        public override string Id => FeatureId;

        public override string ToggleKey => K.AiLooters;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            LooterRules.Reset();
            starter.AddModel(new LooterAiModel());
            if (game?.GameType is Campaign campaign) campaign.AddCampaignEventReceiver(new LooterZoneReceiver());
        }

        public override void OnGameEnd(Game game) => LooterRules.Reset();

        public override string Describe()
        {
            return "looters keep " + Settings.Double(K.AiLootersTownRadius).ToString("0.#", CultureInfo.InvariantCulture) + " from towns and " +
                   Settings.Double(K.AiLootersVillageRadius).ToString("0.#", CultureInfo.InvariantCulture) + " from villages (below " +
                   Settings.Int(K.AiLootersLargeParty).ToString(CultureInfo.InvariantCulture) + " troops); " + LooterRules.Status();
        }
    }

    internal static class LooterRules
    {
        /// <summary>Extra distance kept from a zone's edge by patrol targets and chase targets (map units).</summary>
        internal const float Margin = 3f;

        /// <summary>Radius looters wander around their patrol point (the game parks them on it otherwise).</summary>
        internal const float WanderRadius = 6f;

        private static LooterZones _zones;
        private static string _zonesKey;
        private static int _errors;

        internal static long Moved;
        internal static long OptionsDropped;
        internal static long AttacksRefused;
        internal static long SpawnsMoved;
        internal static long NoSafePoint;
        internal static long CentresRefused;

        public static void Reset()
        {
            _zones = null;
            _zonesKey = null;
            Moved = OptionsDropped = AttacksRefused = SpawnsMoved = NoSafePoint = CentresRefused = 0;
        }

        /// <summary>The rules act here: the feature is on and this machine runs the campaign's AI.</summary>
        public static bool Active => Settings.On(K.AiLooters) && NetworkRole.IsAuthority;

        public static bool IsRestricted(MobileParty party)
        {
            return party != null && party.IsActive && party.IsBandit && !party.IsBanditBossParty && !party.IsCurrentlyUsedByAQuest &&
                   party.ActualClan != null && FactionHelper.IsLooterFaction(party.ActualClan) && !HasHaunts(party.ActualClan);
        }

        /// <summary>
        /// Tales from the Age of Men's spider broods and troll bands count as looters, but TAOM keeps each to its own haunt (Mirkwood, the
        /// troll country); driven off, they would stay away from it.
        /// </summary>
        private static bool HasHaunts(Clan clan) => GameWorld.MiddleEarth && (clan.StringId == "mirkwood_spiders" || clan.StringId == "wild_trolls");

        public static bool IsLarge(MobileParty party) =>
            LooterZones.IsLarge(party?.Party?.NumberOfHealthyMembers ?? 0, Settings.Int(K.AiLootersLargeParty));

        public static LooterZones Zones()
        {
            var townRadius = Settings.Double(K.AiLootersTownRadius);
            var villageRadius = Settings.Double(K.AiLootersVillageRadius);
            var key = townRadius.ToString("R", CultureInfo.InvariantCulture) + "|" + villageRadius.ToString("R", CultureInfo.InvariantCulture);
            if (_zones != null && _zonesKey == key) return _zones;
            var all = Settlement.All;
            var towns = all.Where(s => s != null && s.IsTown).Select(s => (s.GatePosition.X, s.GatePosition.Y)).ToList();
            var villages = all.Where(s => s != null && s.IsVillage).Select(s => (s.GatePosition.X, s.GatePosition.Y)).ToList();
            _zones = new LooterZones(towns, villages, townRadius, villageRadius);
            _zonesKey = key;
            Log.Info("[" + LooterZonesFeature.FeatureId + "] zones around " + _zones.Towns + " towns and " + _zones.Villages + " villages.");
            return _zones;
        }

        public static double Clearance(CampaignVec2 point, bool large) => Zones().Clearance(point.X, point.Y, large);

        /// <summary>
        /// A new patrol centre for the party near where it is: valid land, and at least <see cref="WanderRadius"/> +
        /// <see cref="Margin"/> clear of every zone it may not enter. Tries rings of growing size around the party,
        /// then straight away from the nearest zone.
        /// </summary>
        public static bool TryFindSafeCentre(MobileParty party, bool large, out CampaignVec2 centre)
        {
            var need = WanderRadius + Margin;
            var position = party.Position;
            float[] rings = { 6, 12, 20, 30, 45, 65 };
            if (Usable(position))
            {
                foreach (var ring in rings)
                {
                    for (var attempt = 0; attempt < 6; attempt++)
                    {
                        var candidate = FindPointAround(position, ring + 5f, ring);
                        if (Usable(candidate) && Clearance(candidate, large) >= need)
                        {
                            centre = candidate;
                            return true;
                        }
                    }
                }
            }
            else
            {
                Refused(position, "a looter's own position");
            }

            var zones = Zones();
            if (zones.NearestZone(position.X, position.Y, large, out var cx, out var cy, out var radius))
            {
                double dx = position.X - cx, dy = position.Y - cy;
                var d = Math.Sqrt(dx * dx + dy * dy);
                if (d < 0.01)
                {
                    dx = 1;
                    dy = 0;
                    d = 1;
                }

                // Straight away from the zone, kept inside the map: this point may still be in the sea or on a mountain,
                // which FindPointAround refuses (CA18).
                var away = radius + need + 2;
                double tx = cx + dx / d * away, ty = cy + dy / d * away;
                Campaign.Current.MapSceneWrapper.GetMapBorders(out var min, out var max, out _);
                tx = Math.Max(min.x + 1, Math.Min(max.x - 1, tx));
                ty = Math.Max(min.y + 1, Math.Min(max.y - 1, ty));
                var target = new CampaignVec2(new Vec2((float)tx, (float)ty), true);
                var snapped = FindPointAround(target, 4f, 0f);
                if (Usable(snapped) && Clearance(snapped, large) >= Margin)
                {
                    centre = snapped;
                    return true;
                }
            }

            NoSafePoint++;
            centre = default;
            return false;
        }

        public static bool Usable(CampaignVec2 point) =>
            point.IsValid() && NavigationHelper.IsPositionValidForNavigationType(point, MobileParty.NavigationType.Default);

        /// <summary>
        /// The game's FindPointAroundPosition (a path from the centre required), from a usable centre only (DECISIONS CA18).
        /// The game hands the centre's navigation-mesh face to the engine's path query without checking it, and a point off
        /// the walkable map (the sea, a mountain, past the map's edge) has none (face index -1): the engine then reads a
        /// garbage face and the game crashes (TaleWorlds.Native.dll, 0xc0000005 at offset 0x4fd478). Returns
        /// <see cref="CampaignVec2.Invalid"/> for such a centre; when the game finds nothing it returns the centre itself.
        /// </summary>
        internal static CampaignVec2 FindPointAround(CampaignVec2 centre, float maxDistance, float minDistance)
        {
            if (!Usable(centre))
            {
                Refused(centre, "a new patrol centre away from a zone");
                return CampaignVec2.Invalid;
            }

            return NavigationHelper.FindPointAroundPosition(centre, MobileParty.NavigationType.Default, maxDistance, minDistance, true, false);
        }

        /// <summary>Counts a refused centre and names the first few in the log (CA18).</summary>
        internal static void Refused(CampaignVec2 point, string what)
        {
            if (CentresRefused++ < 3)
            {
                Log.Warn("[" + LooterZonesFeature.FeatureId + "] a point search from " + what + " at (" +
                         point.X.ToString("0.#", CultureInfo.InvariantCulture) + ", " + point.Y.ToString("0.#", CultureInfo.InvariantCulture) +
                         ") was refused: it is off the walkable map, and the game crashes on such a search (CA18).");
            }
        }

        public static string Status()
        {
            return "moved " + Moved + ", options dropped " + OptionsDropped + ", chases refused " + AttacksRefused + ", spawns moved " +
                   SpawnsMoved + (NoSafePoint > 0 ? ", no safe point " + NoSafePoint : string.Empty) +
                   (CentresRefused > 0 ? ", searches from off the map refused " + CentresRefused : string.Empty);
        }

        public static void Error(Exception ex, string where)
        {
            if (_errors++ < 5) Log.Error(LooterZonesFeature.FeatureId, ex, where);
        }
    }

    /// <summary>
    /// Runs after every behaviour has scored a party's options and before it picks one (see CampaignAiReceiver for why a
    /// receiver): drops a looter's options that lead into a zone, and moves the looter out of one.
    /// </summary>
    internal sealed class LooterZoneReceiver : CampaignEventReceiver
    {
        public override void AiHourlyTick(MobileParty party, PartyThinkParams partyThinkParams)
        {
            if (!LooterRules.Active) return;
            try
            {
                if (!LooterRules.IsRestricted(party) || party.MapEvent != null || party.CurrentSettlement != null || party.SiegeEvent != null) return;
                var large = LooterRules.IsLarge(party);
                var scores = partyThinkParams?.AIBehaviorScores;
                if (scores != null)
                {
                    for (var i = scores.Count - 1; i >= 0; i--)
                    {
                        if (!LeadsIntoZone(scores[i].Item1, large)) continue;
                        scores.RemoveAt(i);
                        LooterRules.OptionsDropped++;
                    }
                }

                if (NeedsNewPatrol(party, large) && LooterRules.TryFindSafeCentre(party, large, out var centre))
                {
                    party.SetMovePatrolAroundPoint(centre, MobileParty.NavigationType.Default);
                    LooterRules.Moved++;
                }
            }
            catch (Exception ex)
            {
                LooterRules.Error(ex, "AiHourlyTick");
            }
        }

        private static bool LeadsIntoZone(AIBehaviorData data, bool large)
        {
            if (data.Party is Settlement settlement)
            {
                if (settlement.IsTown || (settlement.IsVillage && !large)) return true; // e.g. the patrol around the home settlement
                return LooterRules.Clearance(settlement.GatePosition, large) < LooterRules.WanderRadius;
            }

            var target = data.Party is MobileParty other ? other.Position : data.Position;
            return target.IsValid() && LooterRules.Clearance(target, large) < LooterRules.Margin;
        }

        /// <summary>
        /// The party is inside a zone, patrols around a settlement it may not approach, or patrols around a point too
        /// close to a zone. A new centre needs more clearance than this test asks for, so parties do not flip back and forth.
        /// </summary>
        private static bool NeedsNewPatrol(MobileParty party, bool large)
        {
            if (LooterRules.Clearance(party.Position, large) < 0) return true;
            var settlement = party.TargetSettlement;
            if (settlement != null) return settlement.IsTown || (settlement.IsVillage && !large);
            if (party.DefaultBehavior == AiBehavior.PatrolAroundPoint || party.DefaultBehavior == AiBehavior.GoToPoint)
            {
                var target = party.TargetPosition;
                return target.IsValid() && LooterRules.Clearance(target, large) < LooterRules.WanderRadius;
            }

            return false;
        }
    }

    /// <summary>
    /// Decorator over the party AI model: looters do not start or keep chasing a party inside a zone (nor anyone while
    /// they are inside one themselves), and wander around their patrol point. Everything else delegates. The game asks
    /// the current model for every party near a looter, so these run often: two distance scans, no allocation.
    /// </summary>
    internal sealed class LooterAiModel : MobilePartyAIModel
    {
        public override bool ShouldConsiderAttacking(MobileParty party, MobileParty targetParty)
        {
            var result = BaseModel.ShouldConsiderAttacking(party, targetParty);
            if (!result) return false;
            try
            {
                if (targetParty == null || !LooterRules.Active || !LooterRules.IsRestricted(party)) return true;
                var large = LooterRules.IsLarge(party);
                if (LooterRules.Clearance(targetParty.Position, large) < LooterRules.Margin || LooterRules.Clearance(party.Position, large) < 0)
                {
                    LooterRules.AttacksRefused++;
                    return false;
                }
            }
            catch (Exception ex)
            {
                LooterRules.Error(ex, "ShouldConsiderAttacking");
            }

            return true;
        }

        public override float GetPatrolRadius(MobileParty mobileParty, CampaignVec2 patrolPoint)
        {
            var radius = BaseModel.GetPatrolRadius(mobileParty, patrolPoint);
            try
            {
                if (radius < LooterRules.WanderRadius && mobileParty?.TargetSettlement == null && LooterRules.Active &&
                    LooterRules.IsRestricted(mobileParty))
                {
                    return LooterRules.WanderRadius;
                }
            }
            catch (Exception ex)
            {
                LooterRules.Error(ex, "GetPatrolRadius");
            }

            return radius;
        }

        // ---- Everything else delegates ---------------------------------------------------------------------------

        public override float AiCheckInterval => BaseModel.AiCheckInterval;

        public override float FleeToNearbyPartyRadius => BaseModel.FleeToNearbyPartyRadius;

        public override float FleeToNearbySettlementRadius => BaseModel.FleeToNearbySettlementRadius;

        public override float HideoutPatrolDistanceAsDays => BaseModel.HideoutPatrolDistanceAsDays;

        public override float FortificationPatrolDistanceAsDays => BaseModel.FortificationPatrolDistanceAsDays;

        public override float FortificationPortPatrolDistanceAsDays => BaseModel.FortificationPortPatrolDistanceAsDays;

        public override float VillagePatrolDistanceAsDays => BaseModel.VillagePatrolDistanceAsDays;

        public override float SettlementDefendingNearbyPartyCheckRadius => BaseModel.SettlementDefendingNearbyPartyCheckRadius;

        public override float SettlementDefendingWaitingPositionRadius => BaseModel.SettlementDefendingWaitingPositionRadius;

        public override float NeededFoodsInDaysThresholdForSiege => BaseModel.NeededFoodsInDaysThresholdForSiege;

        public override float NeededFoodsInDaysThresholdForRaid => BaseModel.NeededFoodsInDaysThresholdForRaid;

        public override bool ShouldConsiderAvoiding(MobileParty party, MobileParty targetParty) => BaseModel.ShouldConsiderAvoiding(party, targetParty);

        public override float GetSettlementNearbyThreatAndAllyCheckRadius(Settlement settlement, bool isPort) =>
            BaseModel.GetSettlementNearbyThreatAndAllyCheckRadius(settlement, isPort);

        public override bool ShouldPartyCheckInitiativeBehavior(MobileParty mobileParty) => BaseModel.ShouldPartyCheckInitiativeBehavior(mobileParty);

        public override void GetBestInitiativeBehavior(MobileParty mobileParty, out AiBehavior bestInitiativeBehavior,
            out MobileParty bestInitiativeTargetParty, out float bestInitiativeBehaviorScore, out Vec2 averageEnemyVec) =>
            BaseModel.GetBestInitiativeBehavior(mobileParty, out bestInitiativeBehavior, out bestInitiativeTargetParty, out bestInitiativeBehaviorScore,
                out averageEnemyVec);
    }

    /// <summary>
    /// New looter parties spawn outside the zones: when the game's spawn point (near the gate of a random town or
    /// village) lies in one, a point just outside that settlement's zone is used instead, out of the main party's sight
    /// as the game requires. If none is found the game's point stays and the receiver moves the party within the hour.
    /// </summary>
    [HarmonyPatch(typeof(BanditSpawnCampaignBehavior), "GetSpawnPositionAroundSettlement")]
    internal static class LooterSpawnPatch
    {
        private static MethodInfo _sightRadiusSquared;
        private static bool _lookedUp;

        private static void Postfix(BanditSpawnCampaignBehavior __instance, Clan clan, Settlement settlement, ref CampaignVec2 __result)
        {
            try
            {
                if (clan == null || settlement == null || !LooterRules.Active || !FactionHelper.IsLooterFaction(clan)) return;
                var need = LooterRules.WanderRadius + LooterRules.Margin;
                if (LooterRules.Clearance(__result, false) >= need) return;
                var zones = LooterRules.Zones();
                var inner = (float)((settlement.IsTown ? zones.TownRadius : zones.VillageRadius) + need);
                var sight = SightRadiusSquared(__instance);
                var main = MobileParty.MainParty;
                if (!LooterRules.Usable(settlement.GatePosition))
                {
                    LooterRules.Refused(settlement.GatePosition, settlement.Name + "'s gate");
                    return;
                }

                for (var attempt = 0; attempt < 20; attempt++)
                {
                    var candidate = LooterRules.FindPointAround(settlement.GatePosition, inner + 40f, inner);
                    if (!LooterRules.Usable(candidate) || LooterRules.Clearance(candidate, false) < need) continue;
                    if (main != null && sight > 0 && candidate.DistanceSquared(main.Position) < sight) continue;
                    __result = candidate;
                    LooterRules.SpawnsMoved++;
                    return;
                }
            }
            catch (Exception ex)
            {
                LooterRules.Error(ex, "looter spawn position");
            }
        }

        /// <summary>The game's "out of the player's sight" distance for spawns (squared); 0 if it can't be read.</summary>
        private static float SightRadiusSquared(BanditSpawnCampaignBehavior behaviour)
        {
            if (!_lookedUp)
            {
                _lookedUp = true;
                _sightRadiusSquared = AccessTools.PropertyGetter(typeof(BanditSpawnCampaignBehavior), "_radiusAroundPlayerPartySquared");
                if (_sightRadiusSquared == null) Log.Warn("ai.looters: the game's spawn sight radius was not found; moved spawns ignore the player's sight.");
            }

            return _sightRadiusSquared?.Invoke(behaviour, null) is float value ? value : 0f;
        }
    }
}
