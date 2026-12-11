using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Squad test (/sns_autotest_squad), run in place of the big army of the battle smoke test: the early-game fight a
    /// player reported, where hired sellswords held in shield wall never attacked once Charge was ordered. The player's
    /// party gets four tavern sellswords against ten looters. After deployment their formation is told to stand in
    /// shield wall; when a looter comes within <see cref="ChargeDistance"/> m the formation gets Charge (F1 F3), and the
    /// test watches the men: their AI state every second, every frame with an attack or throw, and their hits and throws.
    /// The check passes when they attack after the Charge and fails when an enemy was within reach and they never did.
    /// Three variants take turns (<see cref="SquadVariant"/>): Charge straight from the shield wall; the comparison with the
    /// formation put in line just before the Charge (F2 F1, then F1 F3); and the men left unalerted once deployment is
    /// over, the state of soldiers the game's start-of-battle wake-up missed (AI-controlled and un-paused, but not alerted
    /// for battle), which shows how such men behave and whether anything wakes them. Without tactics.troop_wake they
    /// behave as reported (shields up, no javelin, no swing, even under Charge, and nothing in the game alerts them
    /// again); with it they must be alert again and fight, or the check fails.
    /// The player's agent is invulnerable and stays player-controlled (no input) until the check is judged; then the
    /// battle is finished like the other test battles.
    /// </summary>
    internal enum SquadVariant
    {
        ChargeFromShieldWall,
        LineThenCharge,
        Unalerted
    }

    internal sealed class AutotestSquad
    {
        public const string OwnTroopId = "eastern_mercenary";
        public const string EnemyTroopId = "looter";
        public const int OwnCount = 4;
        public const int EnemyCount = 10;

        private const float ChargeDistance = 15f;
        private const float HoldCapSeconds = 150f;
        private const float ReachDistance = 3f;
        private const float JudgeAfterContactSeconds = 25f;
        private const float JudgeCapSeconds = 90f;
        private const float HoldSampleSeconds = 4f;
        private const float ChargeSampleSeconds = 1f;
        private const int MaxSampleLines = 60;

        private readonly string _tag;
        private readonly SquadVariant _variant;
        private readonly List<Agent> _men = new List<Agent>();
        private Formation _formation;
        private Phase _phase = Phase.NotStarted;
        private float _holdSince;
        private float _chargedAt = -1f;
        private float _contactAt = -1f;
        private float _nextSample;
        private int _sampleLines;
        private int _attackFrames;
        private int _throwFrames;
        private int _reachFrames;
        private int _defendFrames;
        private int _downAtCharge;
        private int _hitsAtCharge;
        private int _throwsAtCharge;
        private int _hitsTakenAtCharge;
        private float _unalertedAt = -1f;
        private float _alertAgainAt = -1f;
        private string _chargeReason;

        public AutotestSquad(string tag, SquadVariant variant)
        {
            _tag = tag;
            _variant = variant;
        }

        private bool LineBeforeCharge => _variant == SquadVariant.LineThenCharge;

        private string Variant =>
            _variant == SquadVariant.LineThenCharge ? "line, then Charge"
            : _variant == SquadVariant.Unalerted ? "left unalerted, Charge from shield wall"
            : "Charge from shield wall";

        private enum Phase
        {
            NotStarted,
            Holding,
            Charged,
            Judged
        }

        /// <summary>The verdict for the battle line, once judged ("squad test PASS ...", "... FAILED ...").</summary>
        public string Note { get; private set; }

        public bool IsJudged => _phase == Phase.Judged;

        /// <summary>Adds the squad to the player's roster and the looters to the opponents; false when a troop is missing.</summary>
        public static bool AddTroops(TroopRoster own, TroopRoster opponents, out string missing)
        {
            var sellsword = MBObjectManager.Instance.GetObject<CharacterObject>(OwnTroopId);
            var looter = MBObjectManager.Instance.GetObject<CharacterObject>(EnemyTroopId);
            missing = sellsword == null ? OwnTroopId : looter == null ? EnemyTroopId : null;
            if (missing != null) return false;
            own.AddToCounts(sellsword, OwnCount);
            opponents.AddToCounts(looter, EnemyCount);
            return true;
        }

        /// <summary>After deployment: finds the squad and orders its formation to stand in shield wall.</summary>
        public string Start(Mission mission, AutotestBattleLogic logic)
        {
            var team = mission.PlayerTeam;
            foreach (var agent in mission.Agents)
            {
                if (agent == null || !agent.IsHuman || !agent.IsActive() || agent.IsMainAgent || agent.Team != team) continue;
                if (agent.Character?.StringId != OwnTroopId) continue;
                _men.Add(agent);
                logic?.Watched.Add(agent);
            }

            _formation = _men.Select(a => a.Formation).FirstOrDefault(f => f != null);
            _holdSince = mission.CurrentTime;
            _nextSample = mission.CurrentTime;
            _phase = Phase.Holding;
            var orders = team?.PlayerOrderController;
            if (orders != null && _formation != null)
            {
                orders.ClearSelectedFormations();
                orders.SelectFormation(_formation);
                orders.SetOrder(OrderType.StandYourGround);
                orders.SetOrder(OrderType.ArrangementCloseOrder);
                orders.ClearSelectedFormations();
            }

            // The missed wake: native deployment leaves every soldier unalerted and AI-paused until its finish wakes him;
            // here the wake has run, so take back only the alert (the men stay AI-controlled and un-paused).
            if (_variant == SquadVariant.Unalerted)
            {
                foreach (var man in _men) man.SetAlarmState(Agent.AIStateFlag.None);
                _unalertedAt = mission.CurrentTime;
            }

            var note = _men.Count + " sellsword(s) found" + (_formation == null ? ", NO formation" : " in " + _formation.FormationIndex) +
                       (orders == null ? ", no order controller" : ", told to stand in shield wall") +
                       (_variant == SquadVariant.Unalerted ? ", then left unalerted" : string.Empty) + "; player side " + (team?.Side.ToString() ?? "?");
            Log.Info(_tag + "squad test: " + note + "; their state: " + DescribeAll(mission) + ".");
            if (_men.Count == 0 || _formation == null || orders == null)
            {
                _phase = Phase.Judged;
                Note = "squad test FAILED (" + note + ")";
                Log.Warn(_tag + Note + ".");
            }

            return note;
        }

        /// <summary>Every mission tick while the battle runs and the check is not judged yet.</summary>
        public void Tick(Mission mission, AutotestBattleLogic logic)
        {
            if (_phase != Phase.Holding && _phase != Phase.Charged) return;
            var now = mission.CurrentTime;
            var alive = 0;
            var alert = 0;
            var nearest = float.MaxValue;
            foreach (var man in _men)
            {
                if (man == null || !man.IsActive()) continue;
                alive++;
                if (man.IsAlarmed()) alert++;
                var d = NearestEnemy(man, mission);
                if (d < nearest) nearest = d;
                if (_phase != Phase.Charged) continue;
                var action = man.GetCurrentActionType(1);
                if (IsMeleeAttack(action)) _attackFrames++;
                if (IsThrow(action)) _throwFrames++;
                if (action == Agent.ActionCodeType.DefendShield) _defendFrames++;
                if (d <= ReachDistance)
                {
                    _reachFrames++;
                    if (_contactAt < 0f) _contactAt = now;
                }
            }

            if (_unalertedAt >= 0f && _alertAgainAt < 0f && alive > 0 && alert == alive)
            {
                _alertAgainAt = now;
                Log.Info(_tag + "squad: all " + alive + " men are alert again " + Seconds(now - _unalertedAt) + " s after being left unalerted (" +
                         (_phase == Phase.Charged ? Seconds(now - _chargedAt) + " s after the Charge" : "before the Charge") + ").");
            }

            var enemies = CountEnemies(mission);
            if (now >= _nextSample && _sampleLines < MaxSampleLines && (_phase == Phase.Charged || nearest <= 40f))
            {
                _sampleLines++;
                Log.Info(_tag + "squad " + (_phase == Phase.Charged ? "after Charge +" + Seconds(now - _chargedAt) : "holding " + Seconds(now - _holdSince)) +
                         " s (mission " + Seconds(now) + " s), nearest looter " + Metres(nearest) + ", " + enemies + " looter(s) up: " + DescribeAll(mission) + ".");
            }

            if (now >= _nextSample) _nextSample = now + (_phase == Phase.Charged ? ChargeSampleSeconds : HoldSampleSeconds);

            if (_phase == Phase.Holding)
            {
                if (alive == 0)
                {
                    Judge(mission, logic, "the squad was gone before the Charge");
                    return;
                }

                var timedOut = now - _holdSince >= HoldCapSeconds;
                if (nearest > ChargeDistance && !timedOut && enemies > 0) return;
                _chargeReason = enemies == 0 ? "no looters left" : timedOut ? "hold cap " + HoldCapSeconds + " s reached, nearest looter " + Metres(nearest)
                    : "a looter within " + Metres(nearest);
                OrderCharge(mission);
                _phase = Phase.Charged;
                _chargedAt = now;
                _hitsAtCharge = logic?.WatchedMeleeHits ?? 0;
                _throwsAtCharge = logic?.WatchedThrows ?? 0;
                _hitsTakenAtCharge = logic?.WatchedHitsTaken ?? 0;
                _downAtCharge = EnemiesDown(mission, logic);
                _nextSample = now;
                Log.Info(_tag + "squad: " + (LineBeforeCharge ? "line (F2 F1) and " : string.Empty) + "Charge ordered (F1 F3) after holding " +
                         Seconds(now - _holdSince) + " s (" + _chargeReason + "); " +
                         (logic?.WatchedThrows ?? 0) + " javelin(s) thrown and " + (logic?.WatchedHitsTaken ?? 0) + " hit(s) taken while holding; state: " +
                         DescribeAll(mission) + ".");
                return;
            }

            var sinceCharge = now - _chargedAt;
            if (alive == 0) Judge(mission, logic, "the squad is gone");
            else if (enemies == 0) Judge(mission, logic, "no looters left");
            else if (_contactAt >= 0f && now - _contactAt >= JudgeAfterContactSeconds) Judge(mission, logic, JudgeAfterContactSeconds + " s after first contact");
            else if (sinceCharge >= JudgeCapSeconds) Judge(mission, logic, JudgeCapSeconds + " s after the Charge");
        }

        /// <summary>Called when the battle ends before the check was judged.</summary>
        public void Abandon(Mission mission, AutotestBattleLogic logic)
        {
            if (_phase == Phase.Holding || _phase == Phase.Charged) Judge(mission, logic, "the battle ended");
        }

        private void OrderCharge(Mission mission)
        {
            var orders = mission.PlayerTeam?.PlayerOrderController;
            if (orders == null || _formation == null) return;
            orders.ClearSelectedFormations();
            orders.SelectFormation(_formation);
            if (LineBeforeCharge) orders.SetOrder(OrderType.ArrangementLine);
            orders.SetOrder(OrderType.Charge);
            orders.ClearSelectedFormations();
        }

        /// <summary>Looters killed, knocked out or routed so far.</summary>
        private static int EnemiesDown(Mission mission, AutotestBattleLogic logic)
        {
            var side = mission.PlayerTeam?.Side ?? BattleSideEnum.None;
            var enemy = logic?.For(side == BattleSideEnum.Attacker ? BattleSideEnum.Defender : BattleSideEnum.Attacker);
            return enemy == null ? 0 : enemy.Killed + enemy.Wounded + enemy.Routed;
        }

        private void Judge(Mission mission, AutotestBattleLogic logic, string when)
        {
            var hits = (logic?.WatchedMeleeHits ?? 0) - _hitsAtCharge;
            var throws = (logic?.WatchedThrows ?? 0) - _throwsAtCharge;
            var taken = (logic?.WatchedHitsTaken ?? 0) - _hitsTakenAtCharge;
            var attacked = hits > 0 || throws > 0 || _attackFrames > 0 || _throwFrames > 0;
            string verdict;
            if (_chargedAt < 0f) verdict = "inconclusive (no Charge was ordered: " + when + ")";
            else if (_unalertedAt >= 0f && _alertAgainAt < 0f && Settings.On(K.TacticsTroopWake))
                verdict = "FAILED (the men were left unalerted and nothing woke them, although tactics.troop_wake is on)";
            else if (attacked) verdict = "PASS";
            else if (_reachFrames > 0 || taken > 0) verdict = "FAILED (the squad never attacked after the Charge although the looters reached it)";
            else verdict = "inconclusive (no looter came within " + Metres(ReachDistance) + " after the Charge)";

            var alarms = logic == null || logic.WatchedAlarmChanges.Count == 0 ? "none" : string.Join("; ", logic.WatchedAlarmChanges);
            var down = EnemiesDown(mission, logic) - _downAtCharge;
            var woke = _unalertedAt < 0f ? string.Empty
                : _alertAgainAt < 0f ? "; the men were never all alert again"
                : "; all alert again " + Seconds(_alertAgainAt - _unalertedAt) + " s after being left unalerted";
            Note = "squad test " + verdict + " (" + Variant + ", " + _men.Count + " sellswords; judged " + when +
                   (_chargedAt >= 0f ? ", " + Seconds(mission.CurrentTime - _chargedAt) + " s after the Charge" : string.Empty) + "; after the Charge " + hits +
                   " melee hit(s) made, " + throws + " javelin(s) thrown, " + _attackFrames + " attack frame(s), " + _throwFrames + " throw frame(s), " +
                   _defendFrames + " shield-up frame(s), " + taken + " hit(s) taken, " + down + " looter(s) down, " + _reachFrames +
                   " frame(s) with a looter within reach; alert changes: " + alarms + woke + ")";
            _phase = Phase.Judged;
            if (verdict.StartsWith("FAILED", StringComparison.Ordinal)) Log.Warn(_tag + Note + ".");
            else Log.Info(_tag + Note + ".");
            Log.Info(_tag + "squad state at the verdict: " + DescribeAll(mission) + ".");
        }

        private string DescribeAll(Mission mission)
        {
            if (_men.Count == 0) return "nobody";
            var text = new StringBuilder();
            for (var i = 0; i < _men.Count; i++)
            {
                if (i > 0) text.Append(" | ");
                text.Append('#').Append(i + 1).Append(' ').Append(Describe(_men[i], mission));
            }

            return text.ToString();
        }

        private static string Describe(Agent a, Mission mission)
        {
            if (a == null) return "missing";
            if (!a.IsActive()) return "out (" + a.State + ")";
            var flags = a.AIStateFlags;
            var alarm = flags & Agent.AIStateFlag.AlarmStateMask;
            var paused = (flags & Agent.AIStateFlag.Paused) != 0;
            var f = a.Formation;
            var place = f == null
                ? "no formation"
                : f.FormationIndex + " " + f.GetReadonlyMovementOrderReference().OrderEnum + "/" + f.ArrangementOrder.OrderEnum +
                  (f.IsAIControlled ? " AI-led" : string.Empty);
            var wielded = a.GetPrimaryWieldedItemIndex();
            var weapon = wielded == EquipmentIndex.None ? "nothing" : (a.Equipment[wielded].Item?.StringId ?? "?") + "x" + a.Equipment[wielded].Amount;
            var javelins = 0;
            for (var slot = EquipmentIndex.Weapon0; slot <= EquipmentIndex.Weapon3; slot++)
            {
                var w = a.Equipment[slot];
                if (!w.IsEmpty && w.IsAnyConsumable() && !w.IsAnyAmmo()) javelins += w.Amount;
            }

            var scripted = a.GetScriptedFlags();
            return "alert " + AlarmName(alarm) + (paused ? " PAUSED" : string.Empty) + ", " + a.Controller + ", " + place +
                   (a.IsDetachedFromFormation ? ", detached" : string.Empty) + (scripted != Agent.AIScriptedFrameFlags.None ? ", scripted " + scripted : string.Empty) +
                   (a.IsRunningAway ? ", RUNNING AWAY" : string.Empty) + ", wields " + weapon + ", javelins " + javelins + ", action " + a.GetCurrentActionType(1) +
                   ", hp " + (int)a.Health + ", looter " + Metres(NearestEnemy(a, mission));
        }

        private static string AlarmName(Agent.AIStateFlag alarm)
        {
            switch (alarm)
            {
                case Agent.AIStateFlag.None:
                    return "none";
                case Agent.AIStateFlag.Cautious:
                    return "cautious";
                case Agent.AIStateFlag.PatrollingCautious:
                    return "patrolling";
                case Agent.AIStateFlag.Alarmed:
                    return "alarmed";
                default:
                    return alarm.ToString();
            }
        }

        private static bool IsMeleeAttack(Agent.ActionCodeType action) =>
            action == Agent.ActionCodeType.ReadyMelee || action == Agent.ActionCodeType.ReleaseMelee || action == Agent.ActionCodeType.WeaponBash ||
            action == Agent.ActionCodeType.Kick;

        private static bool IsThrow(Agent.ActionCodeType action) =>
            action == Agent.ActionCodeType.ReadyRanged || action == Agent.ActionCodeType.ReleaseRanged || action == Agent.ActionCodeType.ReleaseThrowing;

        private static float NearestEnemy(Agent agent, Mission mission)
        {
            var best = float.MaxValue;
            var team = agent.Team;
            if (team == null) return best;
            var position = agent.Position;
            foreach (var other in mission.Agents)
            {
                if (other == null || !other.IsHuman || !other.IsActive() || other.Team == null || !other.Team.IsEnemyOf(team)) continue;
                var d = other.Position.Distance(position);
                if (d < best) best = d;
            }

            return best;
        }

        private static int CountEnemies(Mission mission)
        {
            var team = mission.PlayerTeam;
            if (team == null) return 0;
            var count = 0;
            foreach (var other in mission.Agents)
            {
                if (other != null && other.IsHuman && other.IsActive() && other.Team != null && other.Team.IsEnemyOf(team) && !other.IsRunningAway) count++;
            }

            return count;
        }

        private static string Metres(float value) =>
            value >= float.MaxValue / 2 ? "none" : value.ToString("0.0", CultureInfo.InvariantCulture) + " m";

        private static string Seconds(float value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
