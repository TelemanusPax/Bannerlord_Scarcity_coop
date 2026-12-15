using System;
using System.Diagnostics;
using System.Globalization;
using HarmonyLib;
using ScarcityAndSteel.Core.CampaignAi;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// Parties run from a player's army as one would expect (DECISIONS CA19). Where the game itself fails them, in
    /// single-player too:
    /// <list type="bullet">
    /// <item>A party faster than its pursuer, even by a hair, works its way round it towards its own destination, in steps
    ///   that can be shorter than what it walks until its next decision: it stops and starts while the army walks up. With
    ///   the ground in the way blocked it gets its own position as the place to run to; with both ways round blocked, or
    ///   already at its destination, it goes ten units to the side of whatever direction was tried last, which can be
    ///   straight at the pursuer, and decides again only fifteen times later than usual: about two hours. Now it looks three
    ///   hours ahead on the map's own roads and runs where that leaves the army furthest behind (<see cref="FleeRules"/>).
    ///   It goes on with its journey only while the army can't get near it there, and round the army only when it is half as
    ///   fast again.</item>
    /// <item>A castle or town nearby is taken for a refuge without a look at the road, which can lead right through the
    ///   army, and again without a new decision for two hours. Now only one it can reach counts, and it looks again at every
    ///   decision.</item>
    /// <item>While it decides, the game works out the party's road to its own destination and stores it over the road the
    ///   party is walking. If the place it runs to is still the same, as a castle's gate is, nobody works out the right road
    ///   again: the party turns round and walks to its own destination, through the army if need be. Now it looks the road up
    ///   anew after every decision.</item>
    /// <item>A party forgets an army at the distance at which it notices one, nine units. One that has just got that far ahead
    ///   stops or turns back to its own errand, runs again a moment later, and so on. Now it runs on until the army is a third
    ///   further behind or comes after it no longer.</item>
    /// <item>A party that patrols a place keeps patrolling, or waits, while the army is right at that place. Now it runs.</item>
    /// <item>A lord on his way to defend a place never runs from the party that attacked it last, for a day after the raid or
    ///   siege is over: he hovers three units from it and is caught as soon as it turns on him. Now he runs then.</item>
    /// </list>
    /// How parties run from anybody but a player is unchanged, except that one near a hostile player's party isn't left
    /// without a decision for hours. On land only. Authority only; nothing is saved.
    /// </summary>
    public sealed class FleeingFeature : Feature
    {
        internal const string FeatureId = "ai.fleeing";

        public override string Id => FeatureId;

        public override string ToggleKey => K.AiFleeing;

        public override void OnGameEnd(Game game)
        {
            Flight.Forget();
            PlayerParties.Forget();
        }

        public override string Describe() => Flight.Describe();
    }

    // All four run on the map's AI thread, inside the decision of one party.

    /// <summary>Whom a party sees that it would attack or run from.</summary>
    [HarmonyPatch(typeof(DefaultMobilePartyAIModel), nameof(DefaultMobilePartyAIModel.GetBestInitiativeBehavior))]
    internal static class RunOnPatch
    {
        private static void Postfix(MobileParty mobileParty, ref AiBehavior bestInitiativeBehavior, ref MobileParty bestInitiativeTargetParty,
            ref float bestInitiativeBehaviorScore, ref Vec2 averageEnemyVec)
            => Flight.RunOn(mobileParty, ref bestInitiativeBehavior, ref bestInitiativeTargetParty, ref bestInitiativeBehaviorScore, ref averageEnemyVec);
    }

    /// <summary>The place a fleeing party runs to.</summary>
    [HarmonyPatch(typeof(MobilePartyAi), nameof(MobilePartyAi.CalculateFleePosition))]
    internal static class FleePointPatch
    {
        private static void Postfix(MobilePartyAi __instance, ref CampaignVec2 fleeTargetPoint, MobileParty partyToFleeFrom)
            => Flight.CorrectPoint(__instance, ref fleeTargetPoint, partyToFleeFrom);
    }

    /// <summary>The whole flight, after the game has looked for a friendly party, a castle or a town to flee to.</summary>
    [HarmonyPatch(typeof(MobilePartyAi), "GetFleeBehavior")]
    internal static class FlightPatch
    {
        private static void Postfix(MobilePartyAi __instance, ref AiBehavior fleeBehaviorInternal, ref CampaignVec2 fleeTargetPoint,
            ref Settlement fleeTargetSettlement, MobileParty partyToFleeFrom, Vec2 avarageEnemyVec)
            => Flight.Check(__instance, ref fleeBehaviorInternal, ref fleeTargetPoint, ref fleeTargetSettlement, partyToFleeFrom, avarageEnemyVec);
    }

    /// <summary>What a lord does who defends a place against its last attacker.</summary>
    [HarmonyPatch(typeof(MobilePartyAi), "GetDefendSettlementBehavior")]
    internal static class FleeingDefenderPatch
    {
        private static void Postfix(MobilePartyAi __instance, Settlement targetSettlement, ref AiBehavior shortTermBehavior,
            ref CampaignVec2 shortTermTargetPoint, ref MobileParty goAroundPartyTargetParty)
            => Flight.LetDefenderRun(__instance, targetSettlement, ref shortTermBehavior, ref shortTermTargetPoint, ref goAroundPartyTargetParty);
    }

    internal static class Flight
    {
        private delegate bool FindPoint(MobilePartyAi ai, out CampaignVec2 point, Vec2 direction, float distance, bool randomize);

        /// <summary>Autotest: on or off whatever the setting says; null in play.</summary>
        internal static bool? ForceForTest;

        private const float SamePlace = 0.1f;

        /// <summary>Where a lord notices an army: three times the radius in which parties join a battle.</summary>
        private const float NoticeRadii = 3f;

        /// <summary>Where one who runs from a player's army forgets it, in the same radii.</summary>
        private const float ForgetRadii = 4f;

        /// <summary>The game lets a party run when its score for that is above 1.</summary>
        private const float RunningScore = 1.01f;

        /// <summary>An army comes at a lord when it moves within 45 degrees of the way to him.</summary>
        private const float ComesAtHim = 0.7f;

        /// <summary>A party without a decision for two hours can run into a player's party that is this near.</summary>
        private const float PlayerNearDistance = 25f;

        // The game's own arguments for a party's road (MobileParty.ComputePath).
        private const float RoadAgentRadius = 0.3f;
        private const float RoadCostMultiplier = 2f;

        private static FindPoint _findPoint;
        private static AccessTools.FieldRef<MobilePartyAi, MobilePartyAi.FleeingData> _fleeing;
        private static AccessTools.FieldRef<MobilePartyAi, MobileParty> _party;
        private static bool _bound;
        private static bool _errorLogged;
        private static int _sentAway;
        private static int _travelled;
        private static int _passed;
        private static int _cornered;
        private static int _brokeOut;
        private static int _refuges;
        private static int _refused;
        private static int _patrols;
        private static int _defenders;
        private static int _ranOn;
        private static int _roads;
        private static long _roadTicks;

        // The point chosen last, for the same party's decision a moment later (Check). Parties decide one at a time.
        private static MobilePartyAi _pointOf;
        private static CampaignVec2 _point;
        private static CampaignTime _pointAt;

        /// <summary>The player's party or army as the one who runs from it sees it.</summary>
        private readonly struct Threat
        {
            public readonly Vec2 Position;
            public readonly (double X, double Y) At;
            public readonly double Speed;
            public readonly double Reach;
            public readonly bool Moves;

            public Threat(MobileParty pursuer)
            {
                var party = pursuer.AttachedTo ?? pursuer; // an army's parties move with their leader
                var model = Campaign.Current.Models.EncounterModel;
                Position = party.Position.ToVec2();
                At = (Position.x, Position.y);
                Speed = party.LastCalculatedBaseSpeed;
                // How near it must come for a battle, at most.
                Reach = party.Army != null ? model.MaximumAllowedLandDistanceForEncounteringMobilePartyInArmy : model.NeededMaximumLandDistanceForEncounteringMobileParty;
                Moves = party.IsMoving;
            }
        }

        internal static string Describe()
            => "near players' armies, decisions to run away " + _sentAway + " (out of a corner past the army " + _brokeOut + "), to travel on " + _travelled + ", to slip past " + _passed +
               ", to a castle or town " + _refuges + " (" + _refused + " out of reach passed over), instead of patrolling " + _patrols +
               ", by a place's defenders " + _defenders + ", to run on from an army further off " + _ranOn +
               (_cornered > 0 ? "; no way to go " + _cornered : string.Empty) + "; " + _roads + " roads looked up" +
               (_roads > 0 ? ", " + (1000.0 * _roadTicks / Stopwatch.Frequency / _roads).ToString("0.###", CultureInfo.InvariantCulture) + " ms each" : string.Empty);

        internal static void Forget() => _pointOf = null;

        /// <summary>The place to run to by the game's rules, or a better one.</summary>
        internal static void CorrectPoint(MobilePartyAi ai, ref CampaignVec2 target, MobileParty pursuer)
        {
            try
            {
                if (!Ready(ai, pursuer, out var party, out var fleeing)) return;
                var blocked = fleeing.CwFleeDirectionIsBlocked && fleeing.CcwFleeDirectionIsBlocked;
                if (!IsPlayers(pursuer))
                {
                    if (!PlayerNear(party)) return;
                    if (blocked) fleeing.Clear();
                    LookUpRoadAgain(party);
                    return;
                }

                var threat = new Threat(pursuer);
                if (blocked || target.ToVec2().Distance(party.Position.ToVec2()) <= SamePlace || threat.Moves && !KeepsHisWay(party, threat, ref target))
                {
                    if (TryRunAway(ai, party, threat, out var away))
                    {
                        target = away;
                        _sentAway++;
                    }
                    else
                    {
                        _cornered++;
                    }

                    // Without this the game waits fifteen times as long for the next decision.
                    if (blocked) fleeing.Clear();
                }

                _pointOf = ai;
                _point = target;
                _pointAt = CampaignTime.Now;
                LookUpRoadAgain(party);
            }
            catch (Exception ex)
            {
                Error(ex, "the way a party runs from a player");
            }
        }

        /// <summary>
        /// The game has just stored the party's road to its own destination (MobileParty.RecalculateLongTermPath) over the
        /// road it walks. A party whose road ends in another face than its target's looks the road up again before its next step.
        /// </summary>
        private static void LookUpRoadAgain(MobileParty party) => party.PathLastFace = PathFaceRecord.NullFaceRecord;

        /// <summary>
        /// A castle or town to flee to is a refuge only if the party gets there before the army can cut it off; and a party
        /// that the game would let patrol or wait near the army runs.
        /// </summary>
        internal static void Check(MobilePartyAi ai, ref AiBehavior behavior, ref CampaignVec2 target, ref Settlement refuge, MobileParty pursuer, Vec2 enemies)
        {
            try
            {
                if (!Ready(ai, pursuer, out var party, out var fleeing)) return;
                if (!IsPlayers(pursuer))
                {
                    if (behavior == AiBehavior.FleeToGate && PlayerNear(party)) fleeing.Clear();
                    return;
                }

                var threat = new Threat(pursuer);
                if (threat.Moves && refuge == null && party.CurrentSettlement == null && !MobileParty.IsFleeBehavior(behavior))
                {
                    ai.CalculateFleePosition(out target, pursuer, enemies);
                    behavior = AiBehavior.FleeToPoint;
                    _patrols++;
                }

                // The refuge he already runs to comes first: the game looks for one afresh, by the direction he runs in.
                var held = party.ShortTermBehavior == AiBehavior.FleeToGate ? party.ShortTermTargetSettlement : null;
                var found = behavior == AiBehavior.FleeToGate ? refuge : null;
                if (held == null && found == null) return;
                var place = IsRefuge(held, party) && Reaches(party, held, threat) ? held : found != null && found != held && Reaches(party, found, threat) ? found : null;
                if (place != null)
                {
                    behavior = AiBehavior.FleeToGate;
                    refuge = place;
                    target = place.GatePosition;
                    _refuges++;
                }
                else if (found != null)
                {
                    if (_pointOf == ai && _pointAt == CampaignTime.Now) target = _point;
                    else if (TryRunAway(ai, party, threat, out var away)) target = away;
                    else return;
                    behavior = AiBehavior.FleeToPoint;
                    refuge = null;
                    _refused++;
                }

                // The game would wait about two hours before it looks again.
                fleeing.Clear();
            }
            catch (Exception ex)
            {
                Error(ex, "the flight of a party from a player");
            }
        }

        /// <summary>
        /// The game never lets a lord who defends a place run from its last attacker. While the place is under attack that is
        /// right: he waits nearby for others and they strike together. Afterwards he still hovers near the army; when it comes
        /// at him and he would run from any other army of that size, he runs.
        /// </summary>
        internal static void LetDefenderRun(MobilePartyAi ai, Settlement place, ref AiBehavior behavior, ref CampaignVec2 target, ref MobileParty other)
        {
            try
            {
                var attacker = place?.LastAttackerParty;
                if (behavior == AiBehavior.EngageParty || attacker == null || place.SiegeEvent != null || place.Party?.MapEvent != null) return;
                if (!Ready(ai, attacker, out var party, out _) || party.CurrentSettlement != null || !IsPlayers(attacker) || !ComesAt(attacker, party, NoticeRadii)) return;
                Campaign.Current.Models.MobilePartyAIModel.GetBestInitiativeBehavior(party, out var wish, out var danger, out var score, out var enemies);
                if (score <= 1f || !MobileParty.IsFleeBehavior(wish) || danger == null || !IsPlayers(danger)) return;
                ai.CalculateFleePosition(out var point, danger, enemies);
                behavior = AiBehavior.FleeToPoint;
                target = point;
                other = danger;
                _defenders++;
            }
            catch (Exception ex)
            {
                Error(ex, "a defender's flight from a player");
            }
        }

        private static bool Ready(MobilePartyAi ai, MobileParty pursuer, out MobileParty party, out MobilePartyAi.FleeingData fleeing)
        {
            party = null;
            fleeing = null;
            if (ai == null || pursuer == null || !NetworkRole.IsAuthority || !(ForceForTest ?? Settings.On(K.AiFleeing)) || !Bind()) return false;
            party = _party(ai);
            fleeing = _fleeing(ai);
            return party != null && fleeing != null && !party.IsCurrentlyAtSea;
        }

        /// <summary>A player's party, or one in an army that a player marches in.</summary>
        private static bool IsPlayers(MobileParty pursuer)
        {
            if (PlayerHeroes.IsPlayerParty(pursuer)) return true;
            if (pursuer.Army == null) return false;
            foreach (var player in PlayerParties.Of(Campaign.Current))
                if (player.Army == pursuer.Army) return true;
            return false;
        }

        /// <summary>
        /// The game's own choice stands when the party goes on with its journey and the army can't get near it on that road, or
        /// when it is so much faster that it gets round the army.
        /// </summary>
        private static bool KeepsHisWay(MobileParty party, in Threat threat, ref CampaignVec2 target)
        {
            var speed = party.LastCalculatedBaseSpeed;
            if (!target.NearlyEquals(party.NextLongTermPathPoint, 0.05f))
            {
                if (!FleeRules.CanSlipPast(Road(party, target), speed, threat.At, threat.Speed, threat.Reach)) return false;
                _passed++;
                return true;
            }

            var place = party.TargetSettlement;
            var goesIn = party.DefaultBehavior == AiBehavior.GoToSettlement && IsRefuge(place, party); // a village is no shelter
            var road = Road(party, place != null ? place.GatePosition : party.TargetParty != null ? party.TargetParty.Position : party.TargetPosition);
            if (!FleeRules.CanTravelOn(road, speed, threat.At, threat.Speed, threat.Reach, goesIn)) return false;
            target = Along(road, speed, target);
            _travelled++;
            return true;
        }

        /// <summary>
        /// The bend of the road an hour's walk ahead. The next one, which the game gives the party, can be so near that it would
        /// wait there for its next decision.
        /// </summary>
        private static CampaignVec2 Along((double X, double Y)[] road, double distance, CampaignVec2 nextBend)
        {
            double walked = 0;
            var i = 1;
            for (; i < road.Length - 1; i++)
            {
                walked += Math.Sqrt((road[i].X - road[i - 1].X) * (road[i].X - road[i - 1].X) + (road[i].Y - road[i - 1].Y) * (road[i].Y - road[i - 1].Y));
                if (walked >= distance) break;
            }

            var point = new CampaignVec2(new Vec2((float)road[i].X, (float)road[i].Y), true);
            return point.IsValid() ? point : nextBend;
        }

        /// <summary>
        /// Asked after the game has looked for enemies near a party and found none to run from. One that runs from a player's
        /// army which still comes after it runs on, though it is out of the game's nine units.
        /// </summary>
        internal static void RunOn(MobileParty party, ref AiBehavior wish, ref MobileParty danger, ref float score, ref Vec2 enemies)
        {
            if (score > 1f || party == null || !MobileParty.IsFleeBehavior(party.ShortTermBehavior)) return;
            try
            {
                // Bandits think five times less often on purpose; they are meant to be caught.
                if (!NetworkRole.IsAuthority || !(ForceForTest ?? Settings.On(K.AiFleeing)) || party.IsBandit || party.IsCurrentlyAtSea || party.CurrentSettlement != null) return;
                var noticed = NoticeRadii * Campaign.Current.Models.EncounterModel.GetEncounterJoiningRadius;
                foreach (var player in PlayerParties.Of(Campaign.Current))
                {
                    var army = player.AttachedTo ?? player;
                    if (!army.IsActive || army.CurrentSettlement != null || army.MapEvent != null || army.IsCurrentlyAtSea ||
                        !FactionManager.IsAtWarAgainstFaction(army.MapFaction, party.MapFaction)) continue;
                    var way = army.Position.ToVec2() - party.Position.ToVec2();
                    // Nearer than that the game has judged for itself that there is nothing to run from.
                    if (way.Length <= noticed || !ComesAt(army, party, ForgetRadii) || Strength(army) <= Strength(party)) continue;
                    wish = AiBehavior.FleeToPoint;
                    danger = army;
                    score = RunningScore;
                    enemies = way.Normalized();
                    _ranOn++;
                    return;
                }
            }
            catch (Exception ex)
            {
                Error(ex, "a party that runs on from a player");
            }
        }

        private static float Strength(MobileParty party) => party.Army != null ? party.Army.EstimatedStrength : party.Party.EstimatedStrength;

        private static bool ComesAt(MobileParty attacker, MobileParty party, float radii)
        {
            var army = attacker.AttachedTo ?? attacker;
            if (!army.IsMoving) return false;
            var way = party.Position.ToVec2() - army.Position.ToVec2();
            var distance = way.Length;
            if (distance > radii * Campaign.Current.Models.EncounterModel.GetEncounterJoiningRadius) return false;
            return distance < 0.01f || way.DotProduct(army.Bearing) >= ComesAtHim * distance;
        }

        private static bool PlayerNear(MobileParty party)
        {
            foreach (var player in PlayerParties.Of(Campaign.Current))
            {
                if (player.IsActive && player.CurrentSettlement == null && player.Position.Distance(party.Position) <= PlayerNearDistance &&
                    FactionManager.IsAtWarAgainstFaction(player.MapFaction, party.MapFaction)) return true;
            }

            return false;
        }

        private static bool IsRefuge(Settlement place, MobileParty party)
            => place != null && place.IsFortification && !place.IsUnderSiege && !FactionManager.IsAtWarAgainstFaction(place.MapFaction, party.MapFaction);

        private static bool Reaches(MobileParty party, Settlement refuge, in Threat threat)
            => FleeRules.ReachesRefuge(Road(party, refuge.GatePosition), party.LastCalculatedBaseSpeed, threat.At, threat.Speed, threat.Reach);

        /// <summary>The road the party would take on the map, from where it is; null when there is none.</summary>
        private static (double X, double Y)[] Road(MobileParty party, CampaignVec2 to)
        {
            if (!party.Position.IsValid() || !to.IsValid()) return null; // the engine crashes on a place off the map (DECISIONS CA18)
            var began = Stopwatch.GetTimestamp();
            var start = party.Position.ToVec2();
            var end = to.ToVec2();
            var path = new NavigationPath();
            var found = Campaign.Current.MapSceneWrapper.GetPathBetweenAIFaces(party.CurrentNavigationFace, to.Face, start, end, RoadAgentRadius, path,
                Campaign.Current.Models.PartyNavigationModel.GetInvalidTerrainTypesForNavigationType(MobileParty.NavigationType.Default), RoadCostMultiplier,
                party.GetRegionSwitchCostFromSeaToLand(), party.GetRegionSwitchCostFromLandToSea());
            _roads++;
            _roadTicks += Stopwatch.GetTimestamp() - began;
            if (!found) return null;
            var bends = path.Size;
            var complete = bends > 0 && path.PathPoints[bends - 1].Distance(end) < SamePlace;
            var road = new (double X, double Y)[bends + (complete ? 1 : 2)];
            road[0] = (start.x, start.y);
            for (var i = 0; i < bends; i++) road[i + 1] = (path.PathPoints[i].x, path.PathPoints[i].y);
            if (!complete) road[bends + 1] = (end.x, end.y);
            return road;
        }

        /// <summary>
        /// The best of the seven directions away from the army, each by the road it really takes on the map; from a corner the
        /// best way past the army, if there is one.
        /// </summary>
        private static bool TryRunAway(MobilePartyAi ai, MobileParty party, in Threat threat, out CampaignVec2 target)
        {
            target = default;
            var away = party.Position.ToVec2() - threat.Position;
            var distance = away.Length;
            if (distance < 0.01f) return false;
            away /= distance;
            var outlooks = Look(ai, party, threat, away, FleeRules.Angles, distance, out var points);
            var heading = Heading(party, away);
            var best = outlooks[0] is FleeRules.Outlook straight && FleeRules.IsOpen(straight, distance, party.LastCalculatedBaseSpeed, threat.Speed)
                ? 0
                : FleeRules.Choose(outlooks, heading);
            if (best < 0 || FleeRules.IsCorner(outlooks[best].Value, distance))
            {
                var way = FleeRules.ChooseWayPast(Look(ai, party, threat, away, FleeRules.WaysPast, null, out var past), heading, distance);
                if (way >= 0)
                {
                    target = past[way];
                    _brokeOut++;
                    return true;
                }
            }

            if (best < 0) return false;
            target = points[best];
            return true;
        }

        /// <summary>
        /// What comes of running in each of these directions (degrees off "away"), and the point each leads to. With
        /// <paramref name="open"/>, the distance to the army, the first is enough when it is as good as on open ground.
        /// </summary>
        private static FleeRules.Outlook?[] Look(MobilePartyAi ai, MobileParty party, in Threat threat, Vec2 away, double[] angles, float? open, out CampaignVec2[] points)
        {
            var position = party.Position.ToVec2();
            var speed = party.LastCalculatedBaseSpeed;
            var longest = Math.Max(3f, speed * (float)FleeRules.HoursAhead);
            points = new CampaignVec2[angles.Length];
            var outlooks = new FleeRules.Outlook?[angles.Length];
            for (var i = 0; i < angles.Length; i++)
            {
                var direction = away;
                direction.RotateCCW((float)(angles[i] * Math.PI / 180));
                if (!_findPoint(ai, out points[i], direction, longest, false) || points[i].ToVec2().Distance(position) < FleeRules.ShortestRun) continue;
                var road = Road(party, points[i]);
                if (road == null) continue;
                var outlook = FleeRules.Follow(road, speed, threat.At, threat.Speed, threat.Reach, FleeRules.HoursAhead, false);
                outlooks[i] = outlook;
                if (i == 0 && open != null && FleeRules.IsOpen(outlook, open.Value, speed, threat.Speed)) break;
            }

            return outlooks;
        }

        /// <summary>The angle (degrees off "away") the party runs at now; null when it stands.</summary>
        private static double? Heading(MobileParty party, Vec2 away)
        {
            var way = party.MoveTargetPoint.ToVec2() - party.Position.ToVec2();
            return way.Length < SamePlace ? (double?)null : Math.Atan2(away.x * way.y - away.y * way.x, away.DotProduct(way)) * 180 / Math.PI;
        }

        private static bool Bind()
        {
            if (_bound) return _findPoint != null && _fleeing != null && _party != null;
            try
            {
                var find = AccessTools.Method(typeof(MobilePartyAi), "GetAccessibleTargetPointInDirection");
                _fleeing = AccessTools.FieldRefAccess<MobilePartyAi, MobilePartyAi.FleeingData>("_fleeingData");
                _party = AccessTools.FieldRefAccess<MobilePartyAi, MobileParty>("_mobileParty");
                _findPoint = find == null ? null : AccessTools.MethodDelegate<FindPoint>(find);
            }
            catch (Exception ex)
            {
                Log.Error(FleeingFeature.FeatureId, ex, "binding the game's flight code");
            }

            _bound = true;
            if (_findPoint != null && _fleeing != null && _party != null) return true;
            Log.Warn("[" + FleeingFeature.FeatureId + "] the game's flight code was not found; parties run from players as the game decides.");
            return false;
        }

        private static void Error(Exception ex, string what)
        {
            if (_errorLogged) return;
            _errorLogged = true;
            Log.Error(FleeingFeature.FeatureId, ex, what);
        }
    }
}
