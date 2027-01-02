using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.CampaignAi;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// Adjusts AI lords' option scores after every vanilla AI behaviour has scored them and before the party picks
    /// one.
    ///
    /// Why a <see cref="CampaignEventReceiver"/>: <c>AiPartyThinkBehavior.PartyHourlyAiTick</c> resets the party's
    /// <see cref="PartyThinkParams"/>, calls <c>CampaignEventDispatcher.AiHourlyTick</c> and then picks the best
    /// option. The dispatcher calls its receivers in array order and the first receiver is CampaignEvents, which runs
    /// every behaviour's AiHourlyTick listener. Listeners added through CampaignEvents run newest-first, so a
    /// behaviour of ours would score before vanilla and see nothing; a receiver appended with
    /// <see cref="Campaign.AddCampaignEventReceiver"/> runs after all of them.
    ///
    /// Only scores are changed (and follow options added); the party's own vanilla code then applies the choice
    /// through SetPartyAiAction, which Coop replicates. Everything runs on the main thread, on the authority only
    /// (single-player or the Coop server; on Coop clients the AI think behaviour does not run at all).
    /// </summary>
    internal sealed class CampaignAiReceiver : CampaignEventReceiver
    {
        /// <summary>Snapshots older than this are rebuilt before use (cache refresh bound, not a gameplay value).</summary>
        private const double MaxSnapshotAgeHours = 2.0;

        /// <summary>
        /// A lord party counts as AI-driven while its AI think ran within this many hours. Vanilla lords think at
        /// least every 6 hours unless their AI is held, so this is a technical bound, not a gameplay value.
        /// </summary>
        private const double ThinkSeenHours = 24.0;

        private const int MaxLoggedErrors = 5;

        private readonly string _featureId;
        private AiSnapshot _current = new AiSnapshot();
        private AiSnapshot _spare = new AiSnapshot();
        private AiTuning _tuning;

        /// <summary>
        /// Lord parties whose AI think we saw, with the hour. Only these may be followed: on the Coop server a
        /// player's party looks like any AI lord party (it is not the main party), but Coop never runs its AI think.
        /// </summary>
        private readonly Dictionary<MobileParty, double> _lastThink = new Dictionary<MobileParty, double>(512);
        private readonly List<MobileParty> _stale = new List<MobileParty>(64);
        private readonly Func<MobileParty, bool> _isAiDriven;

        private long _lastSummaryDay = -1;
        private int _errors;
        private long _thinks;
        private long _scoresChanged;
        private long _followsAdded;
        private long _regroupsAdded;
        private long _armyThinks;
        private long _gatheredSafely;
        private long _goalScoresChanged;
        private readonly AiThreats _threats = new AiThreats();
        private readonly Caution _caution;
        private readonly Muster _muster;
        private readonly LargeArmies _armies = new LargeArmies();

        /// <summary>The running campaign's receiver, for the patches of the rules it holds; null without a campaign.</summary>
        internal static CampaignAiReceiver Current { get; private set; }

        public CampaignAiReceiver(string featureId)
        {
            _caution = new Caution(_threats);
            _muster = new Muster(_threats);
            Current = this;
            _featureId = featureId;
            _isAiDriven = IsAiDriven;
        }

        public override void HourlyTick()
        {
            if (!NetworkRole.IsAuthority) return;
            try
            {
                PruneThinkers();
                if (!Tuning().AnyActive)
                {
                    Board.Forget();
                    return;
                }

                Rebuild();
                if (_current.Valid)
                {
                    _caution.Update(_current, Tuning(), _isAiDriven);
                    _muster.Update();
                    _armies.Update(_current, Tuning(), _isAiDriven, party => _muster.IsFetching(party) || Board.Current != null && Board.Current.Alarms.ContainsKey(party));
                }

                // Daily status line in the log (verbose logging only), so the Coop server's work can be checked.
                var day = (long)(CampaignTime.Now.ToHours / CampaignTime.HoursInDay);
                if (day != _lastSummaryDay)
                {
                    _lastSummaryDay = day;
                    if (Settings.On(K.GeneralDebugLog)) Log.Debug("[" + _featureId + "] " + Describe());
                }
            }
            catch (Exception ex)
            {
                ReportError(ex, "HourlyTick");
            }
        }

        public override void AiHourlyTick(MobileParty party, PartyThinkParams partyThinkParams)
        {
            if (!NetworkRole.IsAuthority) return;
            try
            {
                if (party != null && party.IsLordParty) _lastThink[party] = CampaignTime.Now.ToHours;
                Think(party, partyThinkParams);
            }
            catch (Exception ex)
            {
                ReportError(ex, "AiHourlyTick");
            }
        }

        /// <summary>A war begins: the lords of both realms think about it in the next hour instead of within six.</summary>
        public override void OnWarDeclared(IFaction faction1, IFaction faction2, TaleWorlds.CampaignSystem.Actions.DeclareWarAction.DeclareWarDetail detail)
        {
            if (!NetworkRole.IsAuthority || !Tuning().Muster) return;
            try
            {
                foreach (var pair in _lastThink)
                {
                    var party = pair.Key;
                    if (party != null && party.IsActive && party.MapEvent == null && (party.MapFaction == faction1 || party.MapFaction == faction2)) party.Ai.RethinkAtNextHourlyTick = true;
                }
            }
            catch (Exception ex)
            {
                ReportError(ex, "OnWarDeclared");
            }
        }

        /// <summary>For <see cref="MusterPartyPatch"/>: true when the exchange is done and the game's own must not run.</summary>
        internal bool ExchangeWithGarrison(TaleWorlds.CampaignSystem.CampaignBehaviors.GarrisonTroopsCampaignBehavior behavior, MobileParty party, Settlement settlement)
        {
            if (!NetworkRole.IsAuthority) return false;
            try
            {
                var t = Tuning();
                if (!t.Muster) return false;
                var snap = Snapshot();
                return snap != null && _muster.Exchange(behavior, party, settlement, snap, t, _isAiDriven);
            }
            catch (Exception ex)
            {
                ReportError(ex, "a garrison's men");
                return false;
            }
        }

        /// <summary>For <see cref="MusterVisitPatch"/>.</summary>
        internal void WeighVisit(MobileParty party, Settlement place, float ratio, ref (float, float, float, float) scores)
        {
            if (!NetworkRole.IsAuthority) return;
            try
            {
                var t = Tuning();
                if (!t.Muster || party == null || !_isAiDriven(party)) return;
                var snap = Snapshot();
                if (snap != null) _muster.WeighVisit(party, place, ratio, snap, t, ref scores);
            }
            catch (Exception ex)
            {
                ReportError(ex, "a visit to a garrison");
            }
        }

        /// <summary>For <see cref="CallMoreLordsPatch"/>.</summary>
        internal void CallMoreLords(MobileParty leader, ref TaleWorlds.Library.MBList<MobileParty> members, ref bool can)
        {
            if (!NetworkRole.IsAuthority) return;
            try
            {
                var t = Tuning();
                var snap = t.Armies ? Snapshot() : null;
                if (snap != null) _armies.CallMore(leader, ref members, ref can, snap, t, _isAiDriven);
            }
            catch (Exception ex)
            {
                ReportError(ex, "whom an army calls");
            }
        }

        /// <summary>For <see cref="SafeGatheringPatch"/>: an AI army gathers out of the reach of the enemy it is raised against.</summary>
        internal void GatherSafely(Army army, Settlement focus)
        {
            if (!NetworkRole.IsAuthority || army?.LeaderParty?.LeaderHero == null || focus == null || !(army.AiBehaviorObject is Settlement chosen)) return;
            try
            {
                var t = Tuning();
                if (!t.Caution || !IsAiDriven(army.LeaderParty)) return;
                var snap = Snapshot();
                var group = snap?.GroupOf(army.LeaderParty.MapFaction) ?? -1;
                if (group < 0) return;
                var better = _caution.SafeGathering(snap, group, focus, chosen, t);
                if (better == chosen) return;
                army.AiBehaviorObject = better;
                army.LeaderParty.SetMoveGoToPoint(Helpers.NavigationHelper.FindReachablePointAroundPosition(better.GatePosition, MobileParty.NavigationType.Default, army.GatheringPositionMaxDistanceToTheSettlement,
                    army.GatheringPositionMinDistanceToTheSettlement), army.LeaderParty.NavigationCapability);
                _gatheredSafely++;
            }
            catch (Exception ex)
            {
                ReportError(ex, "where an army gathers");
            }
        }

        /// <summary>Campaign ended: drop references to game objects.</summary>
        public void Release()
        {
            if (Current == this) Current = null;
            _threats.Clear();
            _muster.Release();
            _armies.Release();
            Board.Forget();
            _current.Clear();
            _spare.Clear();
            _lastThink.Clear();
            _stale.Clear();
        }

        public string Describe()
        {
            var t = Tuning();
            var snap = _current;
            return "cohesion " + OnOff(t.Cohesion) + ", front line " + OnOff(t.Frontline) + ", small parties " +
                   OnOff(t.SmallParty) + " (under " + t.SmallThreshold + "), war goals " + OnOff(t.Goals) + "; role " +
                   NetworkRole.Name +
                   (snap.Valid
                       ? "; map snapshot at hour " + snap.Hour.ToString("0") + ": " + snap.Anchors.Count + " lord groups, " +
                         snap.KingdomsAtWar + " kingdoms at war, " + snap.ClaimedSettlements + " settlements claimed"
                       : "; no map snapshot yet") +
                   "; AI lords seen thinking " + _lastThink.Count +
                   "; thinks judged " + _thinks + " (army leaders " + _armyThinks + "), scores changed " + _scoresChanged +
                   " (by war goals " + _goalScoresChanged + "), follow-army options " + _followsAdded + ", regroup options " +
                   _regroupsAdded + "; caution " + OnOff(t.Caution) + ": " + _caution.Describe() + ", armies gathered elsewhere " + _gatheredSafely + "; garrisons to the front " + OnOff(t.Muster) + ": " +
                   _muster.Describe() + _muster.Tally(_current, t) + "; large armies " + OnOff(t.Armies) + ": " + _armies.Describe() + _armies.Tally() + (GameWorld.WarSails ? "; places without a road by land passed over " + LandRoute.Refused : string.Empty) + "; errors " + _errors;
        }

        private static string OnOff(bool on) => on ? "on" : "off";

        private AiTuning Tuning()
        {
            var values = Settings.Current;
            var t = _tuning;
            if (t == null || !ReferenceEquals(t.Source, values))
            {
                t = AiTuning.From(values);
                _tuning = t;
            }

            return t;
        }

        private void Rebuild()
        {
            var campaign = Campaign.Current;
            if (campaign == null) return;
            var next = _spare;
            next.Build(campaign, _isAiDriven, Tuning().Goals);
            _spare = _current;
            _current = next;
            if (next.Valid) _threats.Build(next);
        }

        /// <summary>Whether the party's own AI think ran recently (players' parties never qualify).</summary>
        private bool IsAiDriven(MobileParty party) =>
            party != null && _lastThink.TryGetValue(party, out var hour) && CampaignTime.Now.ToHours - hour <= ThinkSeenHours;

        /// <summary>Forgets parties that stopped thinking or left the map, so no reference outlives its party.</summary>
        private void PruneThinkers()
        {
            if (_lastThink.Count == 0) return;
            var now = CampaignTime.Now.ToHours;
            _stale.Clear();
            foreach (var pair in _lastThink)
            {
                if (pair.Key == null || !pair.Key.IsActive || now - pair.Value > ThinkSeenHours) _stale.Add(pair.Key);
            }

            for (var i = 0; i < _stale.Count; i++) _lastThink.Remove(_stale[i]);
            _stale.Clear();
        }

        private AiSnapshot Snapshot()
        {
            var snap = _current;
            if (!snap.Valid || CampaignTime.Now.ToHours - snap.Hour > MaxSnapshotAgeHours)
            {
                Rebuild();
                snap = _current;
            }

            return snap.Valid ? snap : null;
        }

        private void Think(MobileParty party, PartyThinkParams p)
        {
            if (party == null || p == null || !party.IsLordParty) return;
            var t = Tuning();
            if (!t.AnyActive || p.DoNotChangeBehavior) return;

            // AI lords only (players steer their own parties, quest parties follow their quest). Independent lords get
            // every rule; an army leader only the war goals (the army logic keeps its army together); army members
            // follow their leader.
            if (party.IsMainParty || party.IsDisbanding || party.IsCurrentlyAtSea ||
                !party.HasLandNavigationCapability || party.IsCurrentlyUsedByAQuest) return;
            var hero = party.LeaderHero;
            if (hero == null || hero.IsHumanPlayerCharacter) return;
            var faction = party.MapFaction;
            if (faction == null || !faction.IsKingdomFaction) return;
            var here = party.CurrentSettlement;
            if (here != null && here.SiegeEvent != null) return;
            var army = party.Army;
            if (army != null && army.LeaderParty != party) return;
            var armyLeader = army != null;
            if (party.MapEvent != null && !t.Caution || armyLeader && !t.Goals && !t.Caution) return;

            var snap = Snapshot();
            if (snap == null) return;
            var group = snap.GroupOf(faction);
            // Every rule is a wartime rule.
            if (!snap.AtWarWithKingdom(group)) return;

            // First his own safety: a lord who has to leave does nothing else; so does one who is in a raid.
            if (t.Caution && _caution.Judge(party, p, snap, group, t) || party.MapEvent != null) return;

            // A siege under way is left to the siege logic: the goals pick targets, they don't call off sieges.
            var goals = t.Goals && party.BesiegedSettlement == null;
            if (armyLeader)
            {
                if (goals) ThinkArmyGoals(party, p, snap, group, t);
                if (t.Muster) _muster.AddOption(party, p, snap, group, t);
                return;
            }

            if (t.Muster) _muster.AddOption(party, p, snap, group, t);
            if (!t.AnyEnabled && !goals) return;

            _thinks++;
            List<(AIBehaviorData, float)> scores = p.AIBehaviorScores;
            var count = scores.Count;

            // Pass 1: best original scores. Field = anything but a settlement visit (visits are resupply/recruit).
            float bestField = 0f, bestNonGather = 0f, bestGather = 0f;
            for (var i = 0; i < count; i++)
            {
                var entry = scores[i];
                var score = entry.Item2;
                if (entry.Item1.WillGatherArmy)
                {
                    if (score > bestGather) bestGather = score;
                    continue;
                }

                if (score > bestNonGather) bestNonGather = score;
                if (KindOf(entry.Item1.AiBehavior) != AiOptionKind.Visit && score > bestField) bestField = score;
            }

            var baseScore = bestField > 0f ? bestField : bestNonGather;
            var own = AiSnapshot.Soldiers(party);
            var small = t.SmallParty && AiRules.IsSmall(own, t.SmallThreshold);
            var ranges = new AiRanges(t, snap.DayDistance);
            var self = snap.AnchorIndexOf(party);
            var n = snap.GroupCount;
            var debug = Settings.On(K.GeneralDebugLog);

            // Pass 2: reweight the existing options. Army-gathering options only follow the war goals, and a boost
            // never lifts one above the best gathering score (the goals pick the target, not whether to gather).
            var changed = 0;
            var goalChanged = 0;
            for (var i = 0; i < count; i++)
            {
                var entry = scores[i];
                var data = entry.Item1;
                if (entry.Item2 <= 0f) continue;
                var kind = KindOf(data.AiBehavior);
                if (kind == AiOptionKind.Other || kind == AiOptionKind.Escort) continue;
                if (!TryGetTarget(data, out var x, out var y, out var settlement)) continue;

                var goal = goals ? GoalMultiplier(snap, group, kind, settlement, ranges, t) : 1f;
                if (data.WillGatherArmy)
                {
                    var gathered = AiGoalRules.ApplyToGather(entry.Item2, goal, bestGather);
                    if (Math.Abs(gathered - entry.Item2) < 1e-6f) continue;
                    scores[i] = (data, gathered);
                    changed++;
                    goalChanged++;
                    continue;
                }

                if (!t.AnyEnabled)
                {
                    if (Math.Abs(goal - 1f) < 1e-6f) continue;
                    var goalOnly = AiRules.Apply(entry.Item2, goal, bestGather);
                    if (Math.Abs(goalOnly - entry.Item2) < 1e-6f) continue;
                    scores[i] = (data, goalOnly);
                    changed++;
                    goalChanged++;
                    continue;
                }

                bool enemyLand, ownBorder = false, village = false;
                if (settlement != null)
                {
                    village = settlement.IsVillage;
                    var si = snap.SettlementIndexOf(settlement);
                    var sg = si >= 0 ? snap.Settlements.Group[si] : snap.GroupOf(settlement.MapFaction);
                    enemyLand = AiRules.IsAtWar(snap.War, n, group, sg);
                    ownBorder = sg == group && snap.FrontDistance(si) <= ranges.Border;
                }
                else
                {
                    enemyLand = AiRules.IsEnemyLand(snap.Settlements, snap.War, n, group, x, y);
                }

                // Measuring company and enemies is the costly part; skip it when no rule that needs it applies.
                var needSurvey = (t.Cohesion && AiRules.CohesionApplies(kind, village)) || (small && enemyLand);
                var facts = needSurvey
                    ? AiRules.Survey(snap.Anchors, snap.War, n, group, self, x, y, ranges, t.SmallThreshold, enemyLand,
                        ownBorder, village)
                    : new PlaceFacts { EnemyLand = enemyLand, OwnBorder = ownBorder, IsVillage = village };
                var multiplier = AiRules.OptionMultiplier(kind, facts, own, small, true, t) * goal;
                var newScore = AiRules.Apply(entry.Item2, multiplier, bestGather);
                if (Math.Abs(newScore - entry.Item2) < 1e-6f) continue;
                scores[i] = (data, newScore);
                changed++;
                if (Math.Abs(goal - 1f) >= 1e-6f) goalChanged++;
            }

            _scoresChanged += changed;
            _goalScoresChanged += goalChanged;
            if (!t.AnyEnabled) return;

            // Pass 3: small parties follow a nearby army without joining it.
            var px = party.Position.X;
            var py = party.Position.Y;
            if (small && t.FollowWeight > 0f)
            {
                var a = Proximity.BestToFollow(snap.Anchors, group, PointSet.FlagArmy | PointSet.FlagFollowable, 1, px, py,
                    ranges.Follow, ranges.Company, self);
                var target = snap.AnchorParty(a);
                if (target != null && CanFollow(party, target, true))
                {
                    var score = AiRules.AddedScore(baseScore, t.FollowWeight, bestGather);
                    if (AddEscort(p, target, score))
                    {
                        _followsAdded++;
                        if (debug)
                            Log.Debug("[" + _featureId + "] " + party.StringId + " (" + own + " men) may follow army of " +
                                      target.StringId + " (score " + score.ToString("0.00") + ")");
                    }
                }
            }

            // Pass 4: a lord outnumbered where he stands, or alone in enemy land, may ride to the best friendly group.
            // Not from inside a town or castle: behind walls he is safer than on the road.
            if (t.Cohesion && t.RegroupWeight > 0f && (here == null || !here.IsFortification))
            {
                var hereEnemyLand = AiRules.IsEnemyLand(snap.Settlements, snap.War, n, group, px, py);
                var facts = AiRules.Survey(snap.Anchors, snap.War, n, group, self, px, py, ranges, t.SmallThreshold,
                    hereEnemyLand, false, false);
                if (AiRules.NeedsRegroup(facts, own, t))
                {
                    var f = Proximity.BestToFollow(snap.Anchors, group, PointSet.FlagFollowable, 1, px, py, ranges.Regroup,
                        ranges.Company, self);
                    var target = snap.AnchorParty(f);
                    if (target != null && CanFollow(party, target, false))
                    {
                        var score = AiRules.AddedScore(baseScore, t.RegroupWeight, bestGather);
                        if (AddEscort(p, target, score))
                        {
                            _regroupsAdded++;
                            if (debug)
                                Log.Debug("[" + _featureId + "] " + party.StringId + " (" + own + " men, " + facts.EnemyTroops +
                                          " enemies near) may regroup with " + target.StringId + " (score " +
                                          score.ToString("0.00") + ")");
                        }
                    }
                }
            }
        }

        /// <summary>
        /// An army leader's think: only the war goals apply (claimed towns and their villages first, deep unclaimed
        /// targets held back, claimed own towns defended first). An army has no gathering options to protect.
        /// </summary>
        private void ThinkArmyGoals(MobileParty party, PartyThinkParams p, AiSnapshot snap, int group, AiTuning t)
        {
            _armyThinks++;
            List<(AIBehaviorData, float)> scores = p.AIBehaviorScores;
            var count = scores.Count;
            var ranges = new AiRanges(t, snap.DayDistance);
            float bestGather = 0f;
            for (var i = 0; i < count; i++)
            {
                if (scores[i].Item1.WillGatherArmy && scores[i].Item2 > bestGather) bestGather = scores[i].Item2;
            }

            var changed = 0;
            for (var i = 0; i < count; i++)
            {
                var entry = scores[i];
                var data = entry.Item1;
                if (entry.Item2 <= 0f) continue;
                var kind = KindOf(data.AiBehavior);
                if (kind != AiOptionKind.Besiege && kind != AiOptionKind.Raid && kind != AiOptionKind.Defend &&
                    kind != AiOptionKind.Patrol) continue;
                if (!(data.Party is Settlement settlement)) continue;
                var goal = GoalMultiplier(snap, group, kind, settlement, ranges, t);
                if (Math.Abs(goal - 1f) < 1e-6f) continue;
                var newScore = data.WillGatherArmy
                    ? AiGoalRules.ApplyToGather(entry.Item2, goal, bestGather)
                    : AiRules.Apply(entry.Item2, goal, bestGather);
                if (Math.Abs(newScore - entry.Item2) < 1e-6f) continue;
                scores[i] = (data, newScore);
                changed++;
            }

            _scoresChanged += changed;
            _goalScoresChanged += changed;
            if (changed > 0 && Settings.On(K.GeneralDebugLog))
                Log.Debug("[" + _featureId + "] army of " + party.StringId + ": " + changed + " options reweighted by war goals");
        }

        /// <summary>The war-goal multiplier of one option of a party of <paramref name="group"/> (1 when none applies).</summary>
        private static float GoalMultiplier(AiSnapshot snap, int group, AiOptionKind kind, Settlement settlement, in AiRanges ranges,
            AiTuning t)
        {
            if (settlement == null) return 1f;
            if (kind != AiOptionKind.Besiege && kind != AiOptionKind.Raid && kind != AiOptionKind.Defend && kind != AiOptionKind.Patrol)
                return 1f;
            var si = snap.SettlementIndexOf(settlement);
            if (si < 0) return 1f;
            var n = snap.GroupCount;
            var targetGroup = snap.Settlements.Group[si];
            var mask = snap.ClaimMask(si);
            // Depth is measured only where it can matter: an enemy siege or raid target the realm does not claim.
            var depth = 0f;
            if ((kind == AiOptionKind.Besiege || kind == AiOptionKind.Raid) && targetGroup != group &&
                !AiGoalRules.HasClaim(mask, group) && AiRules.IsAtWar(snap.War, n, group, targetGroup))
                depth = snap.DepthFrom(group, si);
            var facts = AiGoalRules.Facts(mask, group, targetGroup, snap.War, n, depth, ranges.Overextension);
            return AiGoalRules.Multiplier(kind, facts, t);
        }

        internal static AiOptionKind KindOf(AiBehavior behavior)
        {
            switch (behavior)
            {
                case AiBehavior.GoToSettlement:
                    return AiOptionKind.Visit;
                case AiBehavior.PatrolAroundPoint:
                    return AiOptionKind.Patrol;
                case AiBehavior.RaidSettlement:
                    return AiOptionKind.Raid;
                case AiBehavior.BesiegeSettlement:
                case AiBehavior.AssaultSettlement:
                    return AiOptionKind.Besiege;
                case AiBehavior.DefendSettlement:
                    return AiOptionKind.Defend;
                case AiBehavior.GoAroundParty:
                case AiBehavior.EngageParty:
                    return AiOptionKind.Engage;
                case AiBehavior.EscortParty:
                case AiBehavior.JoinParty:
                    return AiOptionKind.Escort;
                default:
                    return AiOptionKind.Other;
            }
        }

        private static bool TryGetTarget(in AIBehaviorData data, out float x, out float y, out Settlement settlement)
        {
            settlement = null;
            CampaignVec2 pos;
            var point = data.Party;
            if (point is Settlement s)
            {
                settlement = s;
                pos = s.Position;
            }
            else if (point != null)
            {
                pos = point.Position;
            }
            else
            {
                pos = data.Position;
            }

            x = pos.X;
            y = pos.Y;
            return pos.IsValid();
        }

        /// <summary>Live check (the snapshot may be up to an hour old) that <paramref name="target"/> may be followed now.</summary>
        private bool CanFollow(MobileParty party, MobileParty target, bool armyOnly)
        {
            if (target == party || !AiSnapshot.IsFollowable(target) || !IsAiDriven(target)) return false;
            if (!ReferenceEquals(target.MapFaction, party.MapFaction)) return false;
            if (!target.HasLandNavigationCapability) return false;
            if (armyOnly && (target.Army == null || target.Army.LeaderParty != target)) return false;
            return LandRoute.Reaches(party, target);
        }

        private static bool AddEscort(PartyThinkParams p, MobileParty target, float score)
        {
            if (score <= 0f) return false;
            var data = new AIBehaviorData(target, AiBehavior.EscortParty, MobileParty.NavigationType.Default, false, false, false);
            var entry = (data, score);
            p.AddBehaviorScore(in entry);
            return true;
        }

        private void ReportError(Exception ex, string where)
        {
            _errors++;
            if (_errors <= MaxLoggedErrors)
            {
                Log.Error(_featureId, ex, where);
                if (_errors == MaxLoggedErrors) Log.Warn("[" + _featureId + "] further errors are counted but not logged.");
            }
        }
    }
}
