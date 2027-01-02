using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.CampaignAi;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// AI lords look after themselves (ai.caution.*, DECISIONS CA21 to CA24): the part that weighs what a lord does for the
    /// next hours. It runs inside <see cref="CampaignAiReceiver"/>, on the authority's main thread:
    /// <list type="bullet">
    /// <item>A raider or besieger whom a stronger force could reach soon gives the raid or siege up and goes to a castle or
    ///   town of his own.</item>
    /// <item>Lords who want to relieve a place gather in the same castle or town out of the enemy's reach, and set out in the
    ///   same hour once they and the friends there are strong enough.</item>
    /// <item>Going where a stronger enemy is, or will be, counts for little.</item>
    /// </list>
    /// What happens between those decisions, running and joining a battle, is <see cref="CautionOnTheMap"/>; it reads the
    /// <see cref="Board"/> this class writes every hour.
    /// </summary>
    internal sealed class Caution
    {
        /// <summary>What is left of the score of an action that would get the lord beaten.</summary>
        private const float Dangerous = 0.1f;

        /// <summary>The same for the raid or siege he gives up, and for relief that would fail.</summary>
        private const float GivenUp = 0.02f;

        /// <summary>Below this a lord hardly ever acts on a choice; then he stays or goes where he is safe.</summary>
        private const float HardlyWorthIt = 0.3f;

        private readonly AiThreats _threats;
        private readonly List<int> _waiting = new List<int>(32);
        private long _raidsLeft;
        private long _siegesLeft;
        private long _withdrawals;
        private long _rallies;
        private long _reliefs;
        private long _dangerous;
        private long _stays;

        internal Caution(AiThreats threats) => _threats = threats;

        internal string Describe()
            => "raids given up " + _raidsLeft + ", sieges given up " + _siegesLeft + ", other withdrawals " + _withdrawals + ", sent to a rally point " + _rallies +
               ", relief set out " + _reliefs + ", dangerous options held back " + _dangerous + ", kept safe " + _stays;

        /// <summary>Once an hour, after the snapshot: who must think again now, and what the map's AI thread needs to know.</summary>
        internal void Update(AiSnapshot snap, AiTuning t, Func<MobileParty, bool> isAiDriven)
        {
            var alarms = new Dictionary<MobileParty, Board.Alarm>();
            if (t.Caution)
            {
                for (var i = 0; i < snap.Anchors.Count; i++)
                {
                    var party = snap.AnchorParty(i);
                    var group = snap.Anchors.Group[i];
                    if (!snap.AtWarWithKingdom(group) || !isAiDriven(party) || party.CurrentSettlement != null || party.IsCurrentlyAtSea) continue;
                    if (party.MapEvent != null) continue; // a raider thinks every hour anyway
                    var look = _threats.At(group, i, snap.Anchors.X[i], snap.Anchors.Y[i], t.WarningHours, null);
                    if (look.Worst < 0) continue;
                    var siege = party.BesiegedSettlement;
                    if (siege != null) look.Enemy += Garrison(siege);
                    if (!CautionRules.IsOutmatched(look.Enemy, _threats.Strength(i) + look.Friends, t.CautionRatio)) continue;
                    if (siege != null) party.Ai.RethinkAtNextHourlyTick = true;
                    else if (look.Approaching) alarms[party] = new Board.Alarm(snap.AnchorParty(look.Worst), look.Friends);
                }
            }

            Board.Publish(alarms, t.Help ? Battles(snap) : null, t);
        }

        private List<Board.Battle> Battles(AiSnapshot snap)
        {
            var battles = new List<Board.Battle>();
            foreach (var battle in Campaign.Current.MapEventManager.MapEvents)
            {
                if (battle == null || battle.IsFinalized || battle.HasWinner || battle.IsNavalMapEvent || !battle.IsFieldBattle && !battle.IsSiegeOutside) continue;
                var at = battle.Position;
                foreach (var side in new[] { battle.AttackerSide, battle.DefenderSide })
                {
                    if (side?.LeaderParty == null || side.OtherSide?.LeaderParty?.MobileParty == null || !(side.LeaderParty.MapFaction is Kingdom realm)) continue;
                    var group = snap.GroupOf(realm);
                    if (group < 0) continue;
                    battles.Add(new Board.Battle(battle, side, realm, realm.WarPartyComponents.Count, _threats.Free(group, at.X, at.Y, false), _threats.Free(group, at.X, at.Y, true)));
                }
            }

            return battles;
        }

        /// <summary>
        /// One lord's choice. True: he is in danger and leaves, no other rule applies. <paramref name="p"/> holds the game's
        /// scores.
        /// </summary>
        internal bool Judge(MobileParty party, PartyThinkParams p, AiSnapshot snap, int group, AiTuning t)
        {
            var raid = party.MapEvent;
            if (raid != null && !CanCallOff(party, raid)) return true;
            var self = snap.AnchorIndexOf(party);
            var own = AiThreats.StrengthOf(party);
            var here = party.CurrentSettlement;
            var siege = party.BesiegedSettlement;
            if (here == null || !here.IsFortification)
            {
                var look = _threats.At(group, self, party.Position.X, party.Position.Y, t.WarningHours, null);
                if (siege != null) look.Enemy += Garrison(siege);
                if (look.Worst >= 0 && (raid != null || siege != null || look.Approaching) && CautionRules.IsOutmatched(look.Enemy, own + look.Friends, t.CautionRatio))
                {
                    if (!Leave(party, p, snap, group, look.Worst, siege)) return true;
                    if (raid != null) _raidsLeft++;
                    else if (siege != null) _siegesLeft++;
                    else _withdrawals++;
                    if (raid != null || siege != null)
                        Log.Info("[ai.caution] " + party.StringId + " leaves the " + (raid != null ? "raid on " + raid.MapEventSettlement?.StringId : "siege of " + siege.StringId) +
                                 ": strength " + own.ToString("0") + " with " + look.Friends.ToString("0") + " near, against " + look.Enemy.ToString("0") + ".");
                    return true;
                }
            }

            if (raid != null) return true;
            WeighOptions(party, p, snap, group, self, own, siege, t);
            return false;
        }

        /// <summary>A raid he leads himself with no lord on the defenders' side: the game lets him break that off.</summary>
        private static bool CanCallOff(MobileParty party, MapEvent battle)
        {
            if (!battle.IsRaid || battle.IsFinalized || battle.AttackerSide?.LeaderParty != party.Party) return false;
            foreach (var defender in battle.DefenderSide.Parties)
                if (defender?.Party?.MobileParty != null && defender.Party.MobileParty.IsLordParty) return false;
            return true;
        }

        private bool Leave(MobileParty party, PartyThinkParams p, AiSnapshot snap, int group, int enemy, Settlement siege)
        {
            var refuge = Refuge(party, snap, group, enemy, siege);
            if (refuge == null) return false;
            List<(AIBehaviorData, float)> scores = p.AIBehaviorScores;
            var best = 1f;
            for (var i = 0; i < scores.Count; i++)
            {
                var (data, score) = scores[i];
                if (score <= 0f) continue;
                if (score > best) best = score;
                scores[i] = (data, score * (data.AiBehavior == AiBehavior.RaidSettlement || data.AiBehavior == AiBehavior.BesiegeSettlement ? GivenUp : Dangerous));
            }

            Visit(p, refuge, Math.Max(2f, 1.5f * best)); // above 1 he does it for certain
            return true;
        }

        /// <summary>
        /// The nearest own fortress he reaches before the enemy could cut him off; without one the nearest that isn't besieged.
        /// </summary>
        private Settlement Refuge(MobileParty party, AiSnapshot snap, int group, int enemy, Settlement except)
        {
            var places = snap.Settlements;
            var foes = snap.Anchors;
            Settlement best = null;
            var bestHours = double.MaxValue;
            for (var i = 0; i < places.Count; i++)
            {
                if (places.Group[i] != group || places.Flags[i] != 1) continue;
                var place = snap.SettlementAt(i);
                if (place == except || place.IsUnderSiege) continue;
                var hours = CautionRules.HoursToReach(Math.Sqrt(Proximity.DistanceSq(places.X[i], places.Y[i], party.Position.X, party.Position.Y)), party.LastCalculatedBaseSpeed);
                if (enemy >= 0 && CautionRules.HoursToReach(Math.Sqrt(Proximity.DistanceSq(places.X[i], places.Y[i], foes.X[enemy], foes.Y[enemy])), _threats.Speed(enemy)) <= hours)
                    hours += 1000;
                if (hours >= bestHours || !LandRoute.Reaches(party, place)) continue;
                bestHours = hours;
                best = place;
            }

            return best;
        }

        private void WeighOptions(MobileParty party, PartyThinkParams p, AiSnapshot snap, int group, int self, float own, Settlement siege, AiTuning t)
        {
            List<(AIBehaviorData, float)> scores = p.AIBehaviorScores;
            var heldBack = 0;
            float best = 0, rallyScore = 0;
            Settlement rally = null;
            var count = scores.Count;
            for (var i = 0; i < count; i++)
            {
                var (data, score) = scores[i];
                if (score <= 0f) continue;
                var place = data.Party as Settlement;
                var kind = CampaignAiReceiver.KindOf(data.AiBehavior);
                if (data.WillGatherArmy || place == null || place == siege || kind == AiOptionKind.Visit && !place.IsVillage || kind == AiOptionKind.Other || kind == AiOptionKind.Escort || kind == AiOptionKind.Engage)
                {
                    best = Math.Max(best, score);
                    continue;
                }

                var look = _threats.At(group, self, place.Position.X, place.Position.Y, t.WarningHours, place);
                if (kind == AiOptionKind.Defend)
                {
                    if (look.Enemy <= 0) continue;
                    var attacker = look.Worst;
                    var point = attacker < 0 ? null : RallyPoint(snap, group, place, attacker, t);
                    if (point != null && !LandRoute.Reaches(party, point)) point = null;
                    _waiting.Clear();
                    var gathered = point == null ? 0 : _threats.Gathered(group, self, point, place, _waiting);
                    if (own + look.Friends + gathered + Garrison(place) >= t.ReliefRatio * look.Enemy)
                    {
                        // Those who wait for each other set out in the same hour.
                        if (point != null && (party.CurrentSettlement == point || Proximity.DistanceSq(party.Position.X, party.Position.Y, point.Position.X, point.Position.Y) <= AiThreats.AtPlace * AiThreats.AtPlace))
                        {
                            score = Math.Max(score, 1.01f);
                            scores[i] = (data, score);
                            _reliefs++;
                            foreach (var other in _waiting) snap.AnchorParty(other).Ai.RethinkAtNextHourlyTick = true;
                        }

                        best = Math.Max(best, score);
                        continue;
                    }

                    scores[i] = (data, score * GivenUp);
                    heldBack++;
                    if (point == null || score <= rallyScore) continue;
                    rallyScore = score;
                    rally = point;
                    continue;
                }

                if (CautionRules.IsOutmatched(look.Enemy, own + look.Friends, t.CautionRatio))
                {
                    score *= Dangerous;
                    scores[i] = (data, score);
                    heldBack++;
                }

                best = Math.Max(best, score);
            }

            _dangerous += heldBack;
            if (rally != null)
            {
                Visit(p, rally, rallyScore);
                best = Math.Max(best, rallyScore);
                _rallies++;
            }

            if (heldBack == 0 || best >= HardlyWorthIt || siege != null) return;
            var stay = party.CurrentSettlement != null && party.CurrentSettlement.IsFortification ? party.CurrentSettlement : Refuge(party, snap, group, -1, null);
            if (stay == null) return;
            Visit(p, stay, 1f);
            _stays++;
        }

        /// <summary>Where the realm's lords gather against this enemy at this place.</summary>
        internal Settlement RallyPoint(AiSnapshot snap, int group, Settlement place, int enemy, AiTuning t)
        {
            var places = snap.Settlements;
            var foes = snap.Anchors;
            var i = CautionRules.RallyPoint(places, k => places.Group[k] == group && places.Flags[k] == 1 && snap.SettlementAt(k) != place && !snap.SettlementAt(k).IsUnderSiege,
                place.Position.X, place.Position.Y, foes.X[enemy], foes.Y[enemy], _threats.Speed(enemy), t.RallyHours);
            return i < 0 ? null : snap.SettlementAt(i);
        }

        /// <summary>
        /// Where a new army gathers to act against a place: the game's own choice unless the strongest enemy near that place
        /// could soon be there.
        /// </summary>
        internal Settlement SafeGathering(AiSnapshot snap, int group, Settlement focus, Settlement chosen, AiTuning t)
        {
            var look = _threats.At(group, -1, focus.Position.X, focus.Position.Y, t.WarningHours, null);
            if (look.Worst < 0) return chosen;
            var foes = snap.Anchors;
            var hours = CautionRules.HoursToReach(Math.Sqrt(Proximity.DistanceSq(chosen.Position.X, chosen.Position.Y, foes.X[look.Worst], foes.Y[look.Worst])), _threats.Speed(look.Worst));
            return hours >= t.RallyHours ? chosen : RallyPoint(snap, group, focus, look.Worst, t) ?? chosen;
        }

        private static double Garrison(Settlement place) => (place.Town?.GarrisonParty?.Party.EstimatedStrength ?? 0f) * CautionRules.GarrisonShare;

        internal static void Visit(PartyThinkParams p, Settlement place, float score)
        {
            var entry = (new AIBehaviorData(place, AiBehavior.GoToSettlement, MobileParty.NavigationType.Default, false, false, false), score);
            p.AddBehaviorScore(in entry);
        }
    }

    /// <summary>
    /// What the main thread writes for the map's AI thread once an hour: who is in danger from whom, and which battles go on.
    /// A board once published is never changed.
    /// </summary>
    internal sealed class Board
    {
        internal readonly struct Alarm
        {
            internal Alarm(MobileParty enemy, double friends)
            {
                Enemy = enemy;
                Friends = friends;
            }

            internal readonly MobileParty Enemy;
            internal readonly double Friends;
        }

        /// <summary>A battle as one side's realm sees it.</summary>
        internal readonly struct Battle
        {
            internal Battle(MapEvent mapEvent, MapEventSide side, Kingdom realm, int parties, double friendsNear, double enemiesNear)
            {
                Event = mapEvent;
                Side = side;
                Realm = realm;
                Parties = parties;
                FriendsNear = friendsNear;
                EnemiesNear = enemiesNear;
            }

            internal readonly MapEvent Event;
            internal readonly MapEventSide Side;
            internal readonly Kingdom Realm;
            internal readonly int Parties;
            internal readonly double FriendsNear;
            internal readonly double EnemiesNear;
        }

        private static volatile Board _current;

        internal readonly Dictionary<MobileParty, Alarm> Alarms;
        internal readonly Battle[] Battles;
        internal readonly AiTuning Tuning;

        private Board(Dictionary<MobileParty, Alarm> alarms, Battle[] battles, AiTuning tuning)
        {
            Alarms = alarms;
            Battles = battles;
            Tuning = tuning;
        }

        internal static Board Current => _current;

        internal static void Publish(Dictionary<MobileParty, Alarm> alarms, List<Battle> battles, AiTuning tuning)
            => _current = new Board(alarms, battles == null ? new Battle[0] : battles.ToArray(), tuning);

        internal static void Forget() => _current = null;
    }
}
