using System;
using HarmonyLib;
using ScarcityAndSteel.Core.CampaignAi;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// What AI lords do from moment to moment to look after themselves and each other (DECISIONS CA21 to CA24): run from a
    /// stronger enemy early enough, wait for each other out of a besieger's reach, and help a friend who has been caught. The
    /// patches run on the map's AI thread and read the <see cref="Board"/> that <see cref="Caution"/> writes every hour.
    /// Authority only, on land only; nothing is saved.
    /// </summary>
    public sealed class CautionFeature : Feature
    {
        internal const string FeatureId = "ai.caution";

        public override string Id => FeatureId;

        public override void OnGameEnd(TaleWorlds.Core.Game game) => Board.Forget();

        public override string Describe() => CautionOnTheMap.Describe();
    }

    /// <summary>Whom a party attacks or runs from, after the game and <see cref="RunOnPatch"/> have decided.</summary>
    [HarmonyPatch(typeof(DefaultMobilePartyAIModel), nameof(DefaultMobilePartyAIModel.GetBestInitiativeBehavior))]
    [HarmonyPriority(Priority.Low)]
    internal static class CautiousInitiativePatch
    {
        private static void Postfix(MobileParty mobileParty, ref AiBehavior bestInitiativeBehavior, ref MobileParty bestInitiativeTargetParty,
            ref float bestInitiativeBehaviorScore, ref Vec2 averageEnemyVec)
            => CautionOnTheMap.Decide(mobileParty, ref bestInitiativeBehavior, ref bestInitiativeTargetParty, ref bestInitiativeBehaviorScore, ref averageEnemyVec);
    }

    /// <summary>Where a lord waits who has come to relieve a place.</summary>
    [HarmonyPatch(typeof(MobilePartyAi), "GetDefendSettlementBehavior")]
    [HarmonyPriority(Priority.Low)]
    internal static class WaitingDefenderPatch
    {
        private static void Postfix(MobilePartyAi __instance, Settlement targetSettlement, ref AiBehavior shortTermBehavior, ref CampaignVec2 shortTermTargetPoint)
            => CautionOnTheMap.KeepWaitingDistance(__instance, targetSettlement, ref shortTermBehavior, ref shortTermTargetPoint);
    }

    /// <summary>Where a new army of AI lords gathers.</summary>
    [HarmonyPatch(typeof(Army), "FindBestGatheringSettlementAndMoveTheLeader")]
    internal static class SafeGatheringPatch
    {
        private static void Postfix(Army __instance, Settlement focusSettlement) => CampaignAiReceiver.Current?.GatherSafely(__instance, focusSettlement);
    }

    internal static class CautionOnTheMap
    {
        /// <summary>How far from a friend's battle a lord still hears of it (map units; the game's own is 9).</summary>
        private const float HelpDistance = 14f;

        /// <summary>The game acts on a wish above 1.</summary>
        private const float Certain = 1.02f;

        private const float NoticeRadii = 3f;

        /// <summary>The longest head start a lord takes, in hours of the enemy's travel.</summary>
        private const double FlightHours = 4;

        /// <summary>Lords who came to relieve a place and are too few wait this many hours of the enemy's travel away.</summary>
        private const double WaitingHours = 2;

        private static AccessTools.FieldRef<MobilePartyAi, MobileParty> _party;
        private static bool _errorLogged;
        private static int _ran;
        private static int _helped;
        private static int _waited;

        internal static string Describe()
            => "decisions to run early " + _ran + ", to join a friend's battle " + _helped + ", to wait further off " + _waited;

        internal static void Decide(MobileParty party, ref AiBehavior wish, ref MobileParty target, ref float score, ref Vec2 enemies)
        {
            var board = Board.Current;
            if (board == null || party == null || !party.IsLordParty || !NetworkRole.IsAuthority) return;
            try
            {
                if (party.MapEvent != null || party.IsCurrentlyAtSea || party.IsMainParty || party.BesiegedSettlement != null || party.LeaderHero == null ||
                    party.AttachedTo != null) return;
                if (board.Battles.Length > 0 && !(score > 1f && wish == AiBehavior.EngageParty) && Help(party, board, wish, target, score, out var enemy))
                {
                    wish = AiBehavior.EngageParty;
                    target = enemy;
                    score = Certain;
                    _helped++;
                    return;
                }

                if (score > 1f || party.CurrentSettlement != null || !board.Alarms.TryGetValue(party, out var alarm)) return;
                var danger = alarm.Enemy;
                if (danger == null || !danger.IsActive || danger.MapEvent != null || danger.CurrentSettlement != null || danger.BesiegedSettlement != null || danger.IsCurrentlyAtSea ||
                    !danger.IsMoving || !FactionManager.IsAtWarAgainstFaction(danger.MapFaction, party.MapFaction)) return;
                var way = danger.Position.ToVec2() - party.Position.ToVec2();
                var distance = way.Length;
                var notice = NoticeRadii * Campaign.Current.Models.EncounterModel.GetEncounterJoiningRadius;
                if (distance < 0.01f || distance > CautionRules.FlightDistance(notice, danger.LastCalculatedBaseSpeed, party.LastCalculatedBaseSpeed, FlightHours)) return;
                if (!CautionRules.ComesAt(danger.Bearing.x, danger.Bearing.y, -way.x, -way.y)) return;
                if (!CautionRules.IsOutmatched(AiThreats.StrengthOf(danger), AiThreats.StrengthOf(party) + alarm.Friends, board.Tuning.CautionRatio)) return;
                wish = AiBehavior.FleeToPoint;
                target = danger;
                score = Certain;
                enemies = way / distance;
                _ran++;
            }
            catch (Exception ex)
            {
                Error(ex, "a lord's caution on the map");
            }
        }

        /// <summary>A battle of a friend near enough that this lord should join. Not against somebody else he already runs from.</summary>
        private static bool Help(MobileParty party, Board board, AiBehavior wish, MobileParty from, float score, out MobileParty enemy)
        {
            enemy = null;
            var flees = score > 1f && MobileParty.IsFleeBehavior(wish);
            var inside = party.CurrentSettlement;
            if (inside != null && inside.IsUnderSiege) return false;
            var t = board.Tuning;
            foreach (var battle in board.Battles)
            {
                var fight = battle.Event;
                if (battle.Realm != party.MapFaction || fight.IsFinalized || fight.HasWinner || party.Position.Distance(fight.Position) > HelpDistance) continue;
                var leader = battle.Side.OtherSide?.LeaderParty?.MobileParty;
                if (leader == null || !leader.IsActive || !FactionManager.IsAtWarAgainstFaction(leader.MapFaction, party.MapFaction)) continue;
                if (flees && (from == null || from.MapEvent != fight)) continue;
                var friends = Strength(battle.Side, out var men);
                var foes = Strength(battle.Side.OtherSide, out _) + 0.9 * battle.EnemiesNear;
                var helpers = Math.Max(AiThreats.StrengthOf(party), battle.FriendsNear);
                var ratio = CautionRules.RatioToHelp(battle.Parties, t.HelpManyParties, t.HelpRatioFew, t.HelpRatioMany);
                if (men <= 0 || !CautionRules.ShouldHelp(friends, helpers, foes, men, ratio)) continue;
                enemy = leader;
                return true;
            }

            return false;
        }

        private static double Strength(MapEventSide side, out int men)
        {
            double sum = 0;
            men = 0;
            foreach (var each in side.Parties)
            {
                var party = each?.Party;
                if (party == null) continue;
                sum += party.EstimatedStrength;
                men += party.NumberOfHealthyMembers;
            }

            return sum;
        }

        /// <summary>
        /// The game lets lords who are too few for a besieger or raider wait 2.4 units from him, where a player picks them off
        /// one by one. They wait at a distance he needs a few hours for, until those there are strong enough together.
        /// </summary>
        internal static void KeepWaitingDistance(MobilePartyAi ai, Settlement place, ref AiBehavior behavior, ref CampaignVec2 target)
        {
            var board = Board.Current;
            if (board == null || !board.Tuning.Caution || place == null || behavior != AiBehavior.GoToPoint && behavior != AiBehavior.GoAroundParty || !NetworkRole.IsAuthority) return;
            try
            {
                if (_party == null) _party = AccessTools.FieldRefAccess<MobilePartyAi, MobileParty>("_mobileParty");
                var party = _party(ai);
                if (party == null || !party.IsLordParty || party.IsMainParty || party.IsCurrentlyAtSea || party.CurrentSettlement != null) return;
                var attacker = place.SiegeEvent?.BesiegerCamp?.LeaderParty ?? place.LastAttackerParty;
                if (attacker == null || !attacker.IsActive || attacker.IsCurrentlyAtSea || !FactionManager.IsAtWarAgainstFaction(attacker.MapFaction, party.MapFaction)) return;
                attacker = attacker.AttachedTo ?? attacker;
                var game = Campaign.Current.Models.MobilePartyAIModel.SettlementDefendingWaitingPositionRadius;
                var wait = CautionRules.WaitingDistance(game, attacker.LastCalculatedBaseSpeed, WaitingHours);
                var from = attacker.Position.ToVec2();
                var way = party.Position.ToVec2() - from;
                var distance = way.Length;
                if (distance > 3 * wait || distance < 0.01f) return; // still on his way
                if (FriendsAround(party, from, (float)(1.5 * wait)) >= board.Tuning.ReliefRatio * AiThreats.StrengthOf(attacker)) return;
                var point = new CampaignVec2(from + way * ((float)wait / distance), true);
                if (!point.IsValid() || !point.Face.IsValid())
                {
                    if (distance < wait) return;
                    point = party.Position;
                }

                behavior = AiBehavior.GoToPoint;
                target = point;
                _waited++;
            }
            catch (Exception ex)
            {
                Error(ex, "where a relieving lord waits");
            }
        }

        private static double FriendsAround(MobileParty party, Vec2 center, float radius)
        {
            double sum = 0;
            var search = MobileParty.StartFindingLocatablesAroundPosition(center, radius);
            for (var other = MobileParty.FindNextLocatable(ref search); other != null; other = MobileParty.FindNextLocatable(ref search))
            {
                if (other.IsLordParty && other.MapFaction == party.MapFaction && other.AttachedTo == null && other.CurrentSettlement == null && other.MapEvent == null)
                    sum += AiThreats.StrengthOf(other);
            }

            return sum;
        }

        private static void Error(Exception ex, string what)
        {
            if (_errorLogged) return;
            _errorLogged = true;
            Log.Error(CautionFeature.FeatureId, ex, what + " (further errors suppressed)");
        }
    }
}
