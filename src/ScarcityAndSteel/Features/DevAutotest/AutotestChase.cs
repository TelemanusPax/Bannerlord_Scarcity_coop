using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Features.CampaignAi;
using ScarcityAndSteel.Features.Coop;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_chase: do lords run from a much larger army on the map (DECISIONS CO35, CA19)? A player's party, at least
    /// three times as strong as everyone near the lord who would fight beside him, is put about 10 map units in front of an
    /// enemy lord and walks straight at him, as a player would. It moves at three quarters of the lord's speed, like a large
    /// army, or exactly as fast as he does (<see cref="ChaseSpeedModel"/>): a lord who runs at once can't be caught, one who
    /// stands still is. Caught is the distance at which the game starts a battle: 0.5 for a single party, 1 for an army of
    /// four. For each chase the log gives the time from 9 units (where a lord notices an enemy) to the first step of his
    /// flight, the time between his decisions, the share of the time he stood still with the army within 9 units, how often
    /// he stopped or turned back towards the army after he had begun to run, and how it ended; for a lord who is caught or
    /// who stood still or kept stopping, also what he decided on the way, and the ground around him. Each round runs with the
    /// mod's help off and on: on a Coop server the quicker turns and the way out, in single-player the way out alone.
    /// /sns_autotest_chase_quick runs only the rounds with the mod's help.
    /// </summary>
    internal static class AutotestChase
    {
        private static readonly bool Quick = DevFlags.Has("/sns_autotest_chase_quick");

        internal static readonly bool Requested = DevFlags.Autotest && (Quick || DevFlags.Has("/sns_autotest_chase"));

        private const int ChasesFast = 12;
        private const int ChasesSlow = 8;
        private const float StartMin = 9.5f;
        private const float StartMax = 11f;
        private const float NoticeDistance = 9f;
        private const int PartiesInArmy = 4;
        private const float AwayDistance = 18f;
        private const double MaxHoursToMeet = 3;
        private const double MaxHoursChased = 5;
        private const double StrengthFactor = 3;

        /// <summary>What the army is brought up to: a large player's army, about a thousand men.</summary>
        private const double WantedStrength = 1800;

        private sealed class Round
        {
            public string Name;
            public bool? Reactions;
            public bool Running;
            public bool Army;
            public bool Defending;
            public CampaignTimeControlMode Mode;
            public float Pace;
            public readonly List<Result> Results = new List<Result>();
        }

        private sealed class Result
        {
            public string Outcome;
            public double ReactionHours = -1;
            public double ReactionSeconds = -1;
            public int Decisions;
            public double NoticedHours;
            public double WatchedHours;
            public double StillHours;
            public double TowardsHours;
            public int Stops;
            public bool Runs;
            public double LongestGap;
            public float LordSpeed;
            public float HunterSpeed;
            public float Closest = float.MaxValue;
            public readonly List<string> Trace = new List<string>();
        }

        private static readonly List<Round> Rounds = new List<Round>();
        private static readonly HashSet<MobileParty> Skipped = new HashSet<MobileParty>();
        private static Queue<MobileParty> _pool = new Queue<MobileParty>();

        private static AccessTools.FieldRef<MobilePartyAi, CampaignTime> _nextCheck;
        private static Action<MobileParty, CampaignVec2> _walkTo;

        private static bool _prepared;
        private static double _chaseBegan;
        private static bool _done;
        private static int _round;
        private static MobileParty _hunter;
        private static float _pace;
        private static float _basePace;
        private static System.Reflection.FieldInfo _speedVersion;
        private static System.Reflection.FieldInfo _fleeingData;
        private static MobileParty _lord;
        private static Result _result;
        private static Vec2 _lastPosition;
        private static double _lastHours;
        private static double _startHours;
        private static double _noticedAt;
        private static double _lastDecisionAt;
        private static DateTime _noticedUtc;
        private static CampaignTime _lastCheck;
        private static bool _noticed;
        private static int _settleFrames;

        /// <summary>The speed the campaign must run at for the current round; null when no chase runs.</summary>
        internal static CampaignTimeControlMode? TimeMode => Busy && _prepared && _round < Rounds.Count ? Rounds[_round].Mode : (CampaignTimeControlMode?)null;

        internal static bool Busy => Requested && !_done;

        /// <summary>No lord was found to chase for this many days; the run gives up then.</summary>
        internal static bool Stuck => Busy && _prepared && CampaignTime.Now.ToDays - _chaseBegan > 10;

        /// <summary>
        /// The speed the check gives <paramref name="party"/>; 0 for everyone but the army during a chase. A lord judges the
        /// army by its base speed (before terrain and night), so that one is set to match.
        /// </summary>
        internal static float PaceOf(MobileParty party, bool baseSpeed) => party != null && party == _hunter ? (baseSpeed ? _basePace : _pace) : 0f;

        /// <summary>Every frame while the campaign runs.</summary>
        internal static void Tick()
        {
            if (!Busy) return;
            try
            {
                var campaign = Campaign.Current;
                if (campaign == null) return;
                campaign.WaitAsyncTasks(); // the parties' AI runs on a worker thread between two campaign ticks
                if (!_prepared)
                {
                    Prepare(campaign);
                    return;
                }

                if (_round >= Rounds.Count)
                {
                    End();
                    return;
                }

                if (campaign.TimeControlMode != Rounds[_round].Mode || CloseMenu()) return;
                if (_lord == null && !NextChase()) return;
                if (_lord != null) Follow();
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "chase check");
                End();
            }
        }

        /// <summary>
        /// Single-player: while a menu is open no party on the map thinks (Campaign.Tick). In a game time stands still then
        /// too, but the run keeps it going, and the lords would walk on as if asleep. The main party gets a menu when its army
        /// is dismissed or when it meets somebody.
        /// </summary>
        private static bool CloseMenu()
        {
            if (NetworkRole.IsCoopServer || !(GameStateManager.Current?.ActiveState is MapState map) || !map.AtMenu) return false;
            Log.Info("[autotest] chase check: closing the menu " + map.MenuContext?.GameMenu?.StringId + ".");
            if (PlayerEncounter.Current != null) PlayerEncounter.Finish();
            if (map.AtMenu) GameMenu.ExitToLast();
            if (_lord != null) Finish("interrupted");
            return true;
        }

        private static void Prepare(Campaign campaign)
        {
            _prepared = true;
            _chaseBegan = CampaignTime.Now.ToDays;
            _nextCheck = AccessTools.FieldRefAccess<MobilePartyAi, CampaignTime>("_nextAiCheckTime");
            _walkTo = AccessTools.MethodDelegate<Action<MobileParty, CampaignVec2>>(AccessTools.Method(typeof(MobileParty), "SetNavigationModePoint"));
            _speedVersion = AccessTools.Field(typeof(MobileParty), "_partyPureSpeedLastCheckVersion");
            _fleeingData = AccessTools.Field(typeof(MobilePartyAi), "_fleeingData");
            _hunter = FindHunter();
            if (_hunter == null)
            {
                Log.Error("dev.autotest", "chase check: no player's party at war with a realm to chase lords with.");
                End();
                return;
            }

            if (_hunter.CurrentSettlement != null) LeaveSettlementAction.ApplyForParty(_hunter);
            _hunter.IsActive = true;
            // The run keeps the single-player main party out of fights by having others ignore it; nobody runs from such a party.
            _hunter.IgnoreByOtherPartiesTill(CampaignTime.Now);
            Strengthen();
            if (NetworkRole.IsCoopServer)
            {
                AddPairs(CampaignTimeControlMode.UnstoppableFastForward, 0.75f, false, "fast-forward, slower party", true);
                AddPairs(CampaignTimeControlMode.UnstoppableFastForward, 1f, false, "fast-forward, party as fast", false);
                AddPairs(CampaignTimeControlMode.UnstoppableFastForward, 0.75f, true, "fast-forward, slower army of four", false);
                AddPairs(CampaignTimeControlMode.UnstoppableFastForward, 0.75f, false, "fast-forward, slower party that raided his village", true, true);
                AddPairs(CampaignTimeControlMode.UnstoppablePlay, 0.75f, false, "normal speed, slower party", false);
            }
            else
            {
                Add("single-player, as the game does it, fast-forward, slower party", null, false, CampaignTimeControlMode.UnstoppableFastForward, 0.75f, false);
                Add("single-player, with the way out, fast-forward, slower party", null, true, CampaignTimeControlMode.UnstoppableFastForward, 0.75f, false);
                Add("single-player, as the game does it, fast-forward, slower army of four", null, false, CampaignTimeControlMode.UnstoppableFastForward, 0.75f, true);
                Add("single-player, with the way out, fast-forward, slower army of four", null, true, CampaignTimeControlMode.UnstoppableFastForward, 0.75f, true);
                Add("single-player, as the game does it, fast-forward, slower party that raided his village", null, false, CampaignTimeControlMode.UnstoppableFastForward, 0.75f, false, true);
                Add("single-player, with the way out, fast-forward, slower party that raided his village", null, true, CampaignTimeControlMode.UnstoppableFastForward, 0.75f, false, true);
            }

            Log.Info("[autotest] chase check: " + campaign.MobileParties.Count + " parties on the map (Coop's round visits 100 every 0.1 s, so each at most every " +
                     Number(Math.Ceiling(campaign.MobileParties.Count / 100.0) * 0.1) + " s); the army: " + _hunter.MemberRoster.TotalManCount + " men of " +
                     _hunter.MapFaction?.Name + ", strength " + Number(_hunter.Party.EstimatedStrength) + ", morale " + Number(_hunter.Morale) +
                     ", aggressiveness " + Number(_hunter.Aggressiveness) + ", ignored by others: " + _hunter.ShouldBeIgnored + ", AI disabled: " +
                     _hunter.Ai.IsDisabled + ".");
            StartRound();
        }

        /// <summary>The same round as Coop runs it and with the mod's help; on request also with the quicker turns alone.</summary>
        private static void AddPairs(CampaignTimeControlMode mode, float pace, bool army, string name, bool turnsAlone, bool defending = false)
        {
            Add("as Coop does it, " + name, false, false, mode, pace, army, defending);
            if (turnsAlone) Add("quicker turns alone, " + name, true, false, mode, pace, army, defending);
            Add("with the mod, " + name, true, true, mode, pace, army, defending);
        }

        private static void Add(string name, bool? reactions, bool running, CampaignTimeControlMode mode, float pace, bool army, bool defending = false)
        {
            if (running || !Quick) Rounds.Add(new Round { Name = name, Reactions = reactions, Running = running, Mode = mode, Pace = pace, Army = army, Defending = defending });
        }

        /// <summary>How near the army must come for a battle (PartyBase.GetEncounterTargetPoint).</summary>
        private static float CaughtDistance(Round round)
            => Campaign.Current.Models.EncounterModel.NeededMaximumLandDistanceForEncounteringMobileParty * (round.Army ? (float)Math.Sqrt(PartiesInArmy) : 1f);

        /// <summary>The player's party as an army's leader, as lords see it; the army is dropped again for the other rounds.</summary>
        private static void SetArmy(bool wanted)
        {
            if (wanted == (_hunter.Army != null)) return;
            if (wanted) new Army(_hunter.MapFaction as Kingdom, _hunter, Army.ArmyTypes.Patrolling);
            else DisbandArmyAction.ApplyByObjectiveFinished(_hunter.Army);
        }

        private static MobileParty FindHunter()
        {
            if (NetworkRole.IsCoopServer)
            {
                return MobileParty.All.Where(p => PlayerHeroes.IsPlayerParty(p) && p.MapEvent == null && p.MapFaction != null && Enemies(p.MapFaction) > 0)
                    .OrderByDescending(p => p.MemberRoster.TotalManCount).FirstOrDefault();
            }

            var main = MobileParty.MainParty;
            if (main == null) return null;
            if (Enemies(main.MapFaction) == 0)
            {
                var kingdom = Kingdom.All.Where(k => !k.IsEliminated).OrderByDescending(k => Enemies(k)).FirstOrDefault(k => Enemies(k) > 0);
                if (kingdom == null) return null;
                ChangeKingdomAction.ApplyByJoinFactionAsMercenary(Clan.PlayerClan, kingdom);
            }

            return main;
        }

        private static int Enemies(IFaction faction)
            => faction == null ? 0 : Kingdom.All.Count(k => !k.IsEliminated && k != faction && FactionManager.IsAtWarAgainstFaction(faction, k));

        private static void StartRound()
        {
            MapReactions.ForceForTest = Rounds[_round].Reactions;
            Flight.ForceForTest = Rounds[_round].Running;
            Skipped.Clear();
            _pool = new Queue<MobileParty>(MobileParty.AllLordParties.Where(Suits).OrderBy(p => p.StringId, StringComparer.Ordinal));
            Log.Info("[autotest] chase check, " + Rounds[_round].Name + ": " + _pool.Count + " enemy lords alone in the field.");
        }

        /// <summary>An enemy lord's party on its own in the open, free to decide for itself.</summary>
        private static bool Suits(MobileParty party)
            => party != null && party.IsActive && party.IsLordParty && party.LeaderHero != null && party.Army == null && party.AttachedTo == null &&
               party.CurrentSettlement == null && party.MapEvent == null && party.BesiegerCamp == null && party.SiegeEvent == null &&
               !party.IsCurrentlyAtSea && !party.IsTransitionInProgress && !party.IsDisbanding && !party.Ai.IsDisabled && !party.Ai.DoNotMakeNewDecisions &&
               !MobileParty.IsFleeBehavior(party.ShortTermBehavior) && !PlayerHeroes.IsPlayerParty(party) && party.MapFaction != null &&
               FactionManager.IsAtWarAgainstFaction(_hunter.MapFaction, party.MapFaction) && LooterRules.Usable(party.Position);

        private static bool NextChase()
        {
            var round = Rounds[_round];
            var lookedAgain = false;
            while (round.Results.Count < (round.Mode == CampaignTimeControlMode.UnstoppablePlay ? ChasesSlow : ChasesFast))
            {
                if (_pool.Count == 0)
                {
                    // Lords come and go; look again in a moment, and after a day also at those who had their turn.
                    if (lookedAgain) return false;
                    lookedAgain = true;
                    if (CampaignTime.Now.ToDays - _chaseBegan > 1) Skipped.Clear();
                    var more = MobileParty.AllLordParties.Where(p => !Skipped.Contains(p) && Suits(p)).ToList();
                    if (more.Count == 0) return false;
                    _pool = new Queue<MobileParty>(more);
                }

                var lord = _pool.Dequeue();
                Skipped.Add(lord);
                if (!Suits(lord) || StrengthFactor * EnemiesNear(lord) > _hunter.Party.EstimatedStrength) continue;
                if (!FindStart(lord, out var start)) continue;
                if (round.Defending && !LetDefend(lord)) continue;
                SetArmy(round.Army);
                Strengthen(); // far more men than a party may have: some desert every day
                _chaseBegan = CampaignTime.Now.ToDays;
                _pace = round.Pace * Math.Max(2f, lord.Speed);
                // As fast as the lord also in his eyes: a hair more than his own base speed, or he takes himself for faster.
                _basePace = (round.Pace >= 1f ? 1.02f : round.Pace) * Math.Max(2f, lord.LastCalculatedBaseSpeed);
                _speedVersion?.SetValue(_hunter, -1);
                _hunter.Position = start;
                _lord = lord;
                _result = new Result();
                _noticed = false;
                _settleFrames = 2;
                _startHours = _lastHours = CampaignTime.Now.ToHours;
                _lastPosition = lord.Position.ToVec2();
                _lastCheck = _nextCheck(lord.Ai);
                _lastDecisionAt = _lastHours;
                return true;
            }

            Summarise(round);
            _round++;
            if (_round < Rounds.Count) StartRound();
            return false;
        }

        /// <summary>
        /// The lord sets out to defend the nearest village of his realm against the player's party, as after a raid on it.
        /// Nothing happens to the village; that a party attacked it last is forgotten with the next one.
        /// </summary>
        private static bool LetDefend(MobileParty lord)
        {
            var village = Settlement.All.Where(s => s.IsVillage && s.MapFaction == lord.MapFaction && s.Party.MapEvent == null)
                .OrderBy(s => s.GatePosition.DistanceSquared(lord.Position)).FirstOrDefault();
            if (village == null) return false;
            village.LastAttackerParty = _hunter;
            lord.SetMoveDefendSettlement(village, false, MobileParty.NavigationType.Default);
            return true;
        }

        /// <summary>The strength of everyone at war with the army who is near enough to count on the lord's side.</summary>
        private static double EnemiesNear(MobileParty lord)
        {
            var against = 0.0;
            var search = MobileParty.StartFindingLocatablesAroundPosition(lord.Position.ToVec2(), AwayDistance);
            for (var party = MobileParty.FindNextLocatable(ref search); party != null; party = MobileParty.FindNextLocatable(ref search))
            {
                if (party != _hunter && party.MapFaction != null && FactionManager.IsAtWarAgainstFaction(_hunter.MapFaction, party.MapFaction))
                    against += party.Party.EstimatedStrength;
            }

            return against;
        }

        /// <summary>A walkable place about 10 units from the lord, as nearly as possible in front of him.</summary>
        private static bool FindStart(MobileParty lord, out CampaignVec2 start)
        {
            start = default;
            var found = false;
            var best = float.MinValue;
            for (var i = 0; i < 16; i++)
            {
                var point = LooterRules.FindPointAround(lord.Position, StartMax, StartMin);
                if (!LooterRules.Usable(point)) continue;
                var way = point.ToVec2() - lord.Position.ToVec2();
                var distance = way.Length;
                if (distance <= NoticeDistance + 0.2f || distance > StartMax + 1f) continue;
                var ahead = way.DotProduct(lord.Bearing) / distance;
                if (ahead <= best) continue;
                best = ahead;
                start = point;
                found = true;
            }

            return found;
        }

        /// <summary>Adds men of the kinds the army already has until it is a large one, and food for them.</summary>
        private static void Strengthen()
        {
            if (_hunter.ItemRoster.GetItemNumber(DefaultItems.Grain) < 500) _hunter.ItemRoster.AddToCounts(DefaultItems.Grain, 1000);
            for (var i = 0; i < 8 && _hunter.Party.EstimatedStrength < WantedStrength; i++)
            {
                var troops = _hunter.MemberRoster.GetTroopRoster().Where(t => t.Character != null && !t.Character.IsHero && t.Number > 0).ToList();
                if (troops.Count == 0)
                {
                    var culture = _hunter.LeaderHero?.Culture ?? _hunter.MapFaction?.Culture;
                    if (culture == null) return;
                    _hunter.MemberRoster.AddToCounts(culture.EliteBasicTroop, 100);
                    continue;
                }

                foreach (var troop in troops) _hunter.MemberRoster.AddToCounts(troop.Character, troop.Number);
            }
        }

        private static void Follow()
        {
            if (_settleFrames > 0)
            {
                // The map's index of parties takes the new place in at the next campaign tick.
                _settleFrames--;
                Walk();
                return;
            }

            var now = CampaignTime.Now.ToHours;
            var passed = now - _lastHours;
            var position = _lord.Position.ToVec2();
            var distance = _hunter.Position.Distance(_lord.Position);
            if (distance < _result.Closest) _result.Closest = distance;

            if (!_lord.IsActive || _lord.MapEvent != null || _hunter.MapEvent != null || _lord.Army != null) Finish(_lord.IsActive ? "interrupted" : "gone");
            else if (_lord.CurrentSettlement != null) Finish("safe in " + _lord.CurrentSettlement.Name);
            else if (distance <= CaughtDistance(Rounds[_round])) Finish("CAUGHT");
            else if (_noticed && distance >= AwayDistance) Finish("got away");
            else if (_noticed ? now - _noticedAt > MaxHoursChased : now - _startHours > MaxHoursToMeet) Finish(_noticed ? "kept away" : "never came near");
            if (_lord == null) return;

            if (!_noticed && distance <= NoticeDistance)
            {
                _noticed = true;
                _noticedAt = _lastDecisionAt = now;
                _noticedUtc = DateTime.UtcNow;
                _result.LordSpeed = _lord.Speed;
                _result.HunterSpeed = _hunter.Speed;
            }
            else if (_noticed && passed > 0)
            {
                _result.WatchedHours += passed;
                var step = position - _lastPosition;
                var away = position - _hunter.Position.ToVec2();
                var still = step.Length < 0.2 * _lord.Speed * passed;
                var towards = !still && step.DotProduct(away) < -0.3 * step.Length * away.Length;
                if (distance <= NoticeDistance)
                {
                    _result.NoticedHours += passed;
                    if (still) _result.StillHours += passed;
                }

                // What a player sees: he ran, and now he stands or comes back while the army is still after him.
                if (towards) _result.TowardsHours += passed;
                if (_result.Runs && (still || towards)) _result.Stops++;
                _result.Runs = !still && !towards && (_result.Runs || MobileParty.IsFleeBehavior(_lord.ShortTermBehavior));

                if (_result.ReactionHours < 0 && MobileParty.IsFleeBehavior(_lord.ShortTermBehavior))
                {
                    _result.ReactionHours = now - _noticedAt;
                    _result.ReactionSeconds = (DateTime.UtcNow - _noticedUtc).TotalSeconds;
                }

                var check = _nextCheck(_lord.Ai);
                if (check != _lastCheck)
                {
                    _result.Decisions++;
                    _result.LongestGap = Math.Max(_result.LongestGap, now - _lastDecisionAt);
                    _lastDecisionAt = now;
                    if (_result.Trace.Count < 60) _result.Trace.Add(Decision(now, distance));
                }
            }

            _lastCheck = _nextCheck(_lord.Ai);
            _lastHours = now;
            _lastPosition = position;
            Walk();
        }

        /// <summary>One decision of the lord: when, how near the army was, what he does, where to, and how soon he thinks again.</summary>
        private static string Decision(double now, float distance)
        {
            var target = _lord.MoveTargetPoint.ToVec2() - _lord.Position.ToVec2();
            var away = _lord.Position.ToVec2() - _hunter.Position.ToVec2();
            var direction = target.Length < 0.01f || away.Length < 0.01f ? 0f : target.DotProduct(away) / (target.Length * away.Length);
            var next = _nextCheck(_lord.Ai).ToHours - now;
            return Number(now - _noticedAt) + "h d" + Number(distance) + " " + Place(_lord.Position) + " from " + Place(_hunter.Position) + " " + _lord.ShortTermBehavior +
                   (_lord.ShortTermTargetSettlement != null ? " " + _lord.ShortTermTargetSettlement.StringId : string.Empty) + " " + Number(target.Length) +
                   " units, away " + Number(direction) + Flags() + ", next in " + Number(next) + "h" +
                   (distance <= NoticeDistance && !MobileParty.IsFleeBehavior(_lord.ShortTermBehavior) ? " (" + WhyNot() + ")" : string.Empty);
        }

        /// <summary>Why he doesn't run with the army this near: what he is after, how he rates the danger, and who is with him.</summary>
        private static string WhyNot()
        {
            Campaign.Current.Models.MobilePartyAIModel.GetBestInitiativeBehavior(_lord, out var wish, out var other, out var score, out _);
            var friends = 0;
            var strength = 0.0;
            var search = MobileParty.StartFindingLocatablesAroundPosition(_lord.Position.ToVec2(), NoticeDistance);
            for (var party = MobileParty.FindNextLocatable(ref search); party != null; party = MobileParty.FindNextLocatable(ref search))
            {
                if (party == _lord || party.MapFaction != _lord.MapFaction) continue;
                friends++;
                strength += party.Party.EstimatedStrength;
            }

            return "wants to " + _lord.DefaultBehavior + (_lord.TargetSettlement != null ? " " + _lord.TargetSettlement.StringId : string.Empty) +
                   "; judges " + wish + " " + Number(score) + (other == _hunter ? " from the army" : other != null ? " about " + other.StringId : string.Empty) +
                   "; " + friends + " friends near with strength " + Number(strength) + (_hunter.IsActive ? string.Empty : "; the army is parked") +
                   (_hunter.ShouldBeIgnored ? "; the army is ignored" : string.Empty);
        }

        /// <summary>Where one can walk within 20 units: '.', '#' where not, 'L' the lord.</summary>
        private static string Ground(Vec2 centre)
        {
            const int reach = 20;
            var text = new System.Text.StringBuilder();
            for (var y = reach; y >= -reach; y--)
            {
                text.Append("\n  ");
                for (var x = -reach; x <= reach; x++)
                    text.Append(x == 0 && y == 0 ? 'L' : LooterRules.Usable(new CampaignVec2(centre + new Vec2(x, y), true)) ? '.' : '#');
            }

            return text.ToString();
        }

        private static string Place(CampaignVec2 position) => "(" + position.X.ToString("0.0", CultureInfo.InvariantCulture) + " " + position.Y.ToString("0.0", CultureInfo.InvariantCulture) + ")";

        private static string Flags()
        {
            try
            {
                var data = _fleeingData?.GetValue(_lord.Ai);
                if (data == null) return string.Empty;
                var text = string.Empty;
                foreach (var name in new[] { "CcwFleeDirectionIsBlocked", "CwFleeDirectionIsBlocked", "AlreadyReachedTheDestinationWhileFleeing" })
                {
                    if (AccessTools.Field(data.GetType(), name)?.GetValue(data) is bool set && set) text += " " + name.Substring(0, name.IndexOf('D') > 0 ? Math.Min(name.IndexOf('D'), 7) : 7);
                }

                return text;
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>Towards where the lord is now, at the army's own speed on the map's paths.</summary>
        private static void Walk()
        {
            if (_hunter == MobileParty.MainParty) _hunter.SetMoveGoToPoint(_lord.Position, MobileParty.NavigationType.Default);
            else _walkTo(_hunter, _lord.Position);
        }

        private static void Finish(string outcome)
        {
            _result.Outcome = outcome;
            var round = Rounds[_round];
            var hours = _noticed ? CampaignTime.Now.ToHours - _noticedAt : 0;
            _result.LongestGap = Math.Max(_result.LongestGap, _noticed ? CampaignTime.Now.ToHours - _lastDecisionAt : 0);
            Log.Info("[autotest] chase, " + round.Name + ", " + _lord.Name + " (" + _lord.MemberRoster.TotalManCount + " men, speed " + Number(_result.LordSpeed) +
                     ") by " + _hunter.MemberRoster.TotalManCount + " men (speed " + Number(_result.HunterSpeed) + "): " + outcome +
                     (_noticed
                         ? " after " + Number(hours) + " h; ran after " + (_result.ReactionHours < 0 ? "never" : Number(_result.ReactionHours) + " h / " + Number(_result.ReactionSeconds) + " s") +
                           "; " + _result.Decisions + " decisions, longest wait " + Number(_result.LongestGap) + " h; stood still " +
                           Number(_result.StillHours) + " of " + Number(_result.NoticedHours) + " h with the army near; stopped or turned back " + _result.Stops +
                           " times, " + Number(_result.TowardsHours) + " h towards the army; closest " + Number(_result.Closest)
                         : string.Empty) + ".");
            if (_noticed && (outcome == "CAUGHT" || _result.StillHours > 0.5 || _result.ReactionHours < 0 || round.Running && _result.Stops > 3) && _result.Trace.Count > 0)
                Log.Info("[autotest] chase trace: " + string.Join(" | ", _result.Trace) + " | at the end " + Place(_lord.Position) + " from " + Place(_hunter.Position) +
                         ", " + _lord.ShortTermBehavior + " to " + Place(_lord.MoveTargetPoint) +
                         (outcome == "CAUGHT" && round.Running ? "; the ground around him, 1 unit a sign, north up:" + Ground(_lord.Position.ToVec2()) : string.Empty));
            if (outcome == "interrupted" || outcome == "gone" || !_noticed) _lord = null; // not counted: another lord takes his place
            else round.Results.Add(_result);
            _lord = null;
            _result = null;
        }

        private static void Summarise(Round round)
        {
            var results = round.Results;
            if (results.Count == 0) return;
            var ran = results.Where(r => r.ReactionHours >= 0).ToList();
            var near = results.Sum(r => r.NoticedHours);
            var watched = results.Sum(r => r.WatchedHours);
            var still = near <= 0 ? 0 : results.Sum(r => r.StillHours) / near;
            var decisions = results.Sum(r => r.Decisions);
            Log.Info("[autotest] chase check, " + round.Name + ": " + results.Count(r => r.Outcome == "CAUGHT") + " of " + results.Count + " lords caught; " +
                     ran.Count + " ran, on average " + (ran.Count == 0 ? "-" : Number(ran.Average(r => r.ReactionHours)) + " h (" + Number(ran.Average(r => r.ReactionSeconds)) + " s)") +
                     " after the army came within " + Number(NoticeDistance) + "; stood still " + Number(still * 100) + "% of the time with it near; a decision every " +
                     (decisions == 0 ? "-" : Number(watched / decisions)) + " h, longest wait " + Number(results.Max(r => r.LongestGap)) +
                     " h; stopped or turned back " + Number(results.Average(r => (double)r.Stops)) + " times each, " +
                     Number(watched <= 0 ? 0 : results.Sum(r => r.TowardsHours) / watched * 100) + "% of the time towards the army.");
            if (round.Running && (ran.Count < results.Count || still > 0.05))
                Log.Error("dev.autotest", "chase check, " + round.Name + ": lords near the player still stand still or don't run.");
            if (round.Running) Log.Info("[autotest] chase check, " + round.Name + ": " + Flight.Describe() + ".");
        }

        private static void End()
        {
            _done = true;
            _lord = null;
            if (_hunter != null) SetArmy(false);
            if (_hunter != null && !NetworkRole.IsCoopServer) _hunter.IgnoreByOtherPartiesTill(CampaignTime.DaysFromNow(60));
            _hunter = null;
            _pool.Clear();
            Skipped.Clear();
            MapReactions.ForceForTest = null;
            Flight.ForceForTest = null;
            Log.Info("[autotest] chase check: done.");
        }

        private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>Chase check only: the army walks at the speed the check sets, everyone else at the game's.</summary>
    internal sealed class ChaseSpeedModel : PartySpeedModel
    {
        public override float BaseSpeed => BaseModel.BaseSpeed;

        public override float MinimumSpeed => BaseModel.MinimumSpeed;

        public override ExplainedNumber CalculateBaseSpeed(MobileParty party, bool includeDescriptions = false, int additionalTroopOnFootCount = 0, int additionalTroopOnHorseCount = 0)
        {
            var pace = AutotestChase.PaceOf(party, true);
            return pace > 0f ? new ExplainedNumber(pace) : BaseModel.CalculateBaseSpeed(party, includeDescriptions, additionalTroopOnFootCount, additionalTroopOnHorseCount);
        }

        public override ExplainedNumber CalculateFinalSpeed(MobileParty mobileParty, ExplainedNumber finalSpeed)
        {
            var pace = AutotestChase.PaceOf(mobileParty, false);
            return pace > 0f ? new ExplainedNumber(pace) : BaseModel.CalculateFinalSpeed(mobileParty, finalSpeed);
        }

        public override int GetSkeletalCrewCount(MobileParty party) => BaseModel.GetSkeletalCrewCount(party);
    }
}
