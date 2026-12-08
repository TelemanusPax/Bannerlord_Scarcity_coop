using System;

namespace ScarcityAndSteel.Core.Cavalry
{
    /// <summary>Phase of one cavalry formation's cycle charge.</summary>
    public enum CyclePhase : byte
    {
        /// <summary>Not charging a foot formation: vanilla behaviour.</summary>
        Off = 0,

        /// <summary>Charging: riders gallop in; each rides through once he clashes.</summary>
        Charging = 1,

        /// <summary>At least one rider has gone through; the formation re-forms beyond the enemy.</summary>
        Regrouping = 2,

        /// <summary>A large group of enemy cavalry is close: no new cycle, every rider fights back.</summary>
        Threatened = 3,
    }

    /// <summary>What a formation update asks the game side to do.</summary>
    public enum CycleEvent : byte
    {
        None = 0,

        /// <summary>A charge starts (first charge, or after a threat has gone): pick the axis and targets.</summary>
        Started = 1,

        /// <summary>The first rider went through: the re-form timer runs from now.</summary>
        Regroup = 2,

        /// <summary>Enough riders have re-formed (or the wait ran out): charge again.</summary>
        Recharge = 3,

        /// <summary>The cycle stops (other order, or a threat): release every rider to the game.</summary>
        Released = 4,
    }

    /// <summary>Phase of one rider inside a formation's cycle charge.</summary>
    public enum RiderPhase : byte
    {
        /// <summary>Not steered: vanilla behaviour.</summary>
        Free = 0,

        /// <summary>Charging his own target (vanilla charge movement, spread target).</summary>
        Charging = 1,

        /// <summary>Clashed but does not cycle (no couchable lance, or cycling off): melee as vanilla.</summary>
        Engaged = 2,

        /// <summary>Riding through the enemy towards his re-form slot.</summary>
        RidingThrough = 3,

        /// <summary>Clear of the enemy, riding to his re-form slot.</summary>
        Regrouping = 4,

        /// <summary>At his slot, facing the enemy, waiting for the next charge.</summary>
        Ready = 5,
    }

    /// <summary>Settings for the formation-level machine.</summary>
    public struct CycleTuning
    {
        /// <summary>Share of cycling riders that must be at their slots before the next charge (0..1).</summary>
        public float ReadyFraction;

        /// <summary>Longest wait (s) after the first rider went through before charging again regardless.</summary>
        public float RegroupTimeout;

        /// <summary>Time (s) the threat must have gone before a new cycle starts.</summary>
        public float ThreatClearTime;
    }

    /// <summary>What the game side saw this tick (counts are from the previous rider pass).</summary>
    public struct CycleObservation
    {
        /// <summary>The formation charges a foot formation (Charge, or charge-to-target on infantry/archers).</summary>
        public bool Eligible;

        /// <summary>A large group of enemy cavalry is nearby.</summary>
        public bool Threat;

        /// <summary>Riders taking part in the cycle (couchable lance, not engaged).</summary>
        public int Participants;

        /// <summary>Riders that have gone through (riding through, regrouping or ready).</summary>
        public int Passed;

        /// <summary>Riders at their re-form slots.</summary>
        public int Ready;
    }

    /// <summary>
    /// Formation-level cycle charge: Off → Charging → (first rider through) Regrouping → (enough riders ready, or
    /// timeout) Charging again, and so on. Any other order turns it Off; a cavalry threat holds it in Threatened
    /// (riders fight back) until the threat has gone for a while, then a new charge starts.
    /// </summary>
    public sealed class CycleChargeMachine
    {
        private float _threatGoneSince = -1f;

        public CyclePhase Phase { get; private set; }

        /// <summary>Mission time the current phase began.</summary>
        public float PhaseSince { get; private set; }

        /// <summary>Number of the current charge (1 = first), 0 when off.</summary>
        public int Cycle { get; private set; }

        public void Reset()
        {
            Phase = CyclePhase.Off;
            PhaseSince = 0f;
            Cycle = 0;
            _threatGoneSince = -1f;
        }

        public CycleEvent Update(float now, in CycleObservation o, in CycleTuning t)
        {
            if (!o.Eligible)
            {
                if (Phase == CyclePhase.Off) return CycleEvent.None;
                Reset();
                PhaseSince = now;
                return CycleEvent.Released;
            }

            if (o.Threat)
            {
                _threatGoneSince = -1f;
                if (Phase == CyclePhase.Threatened) return CycleEvent.None;
                Enter(CyclePhase.Threatened, now);
                return CycleEvent.Released;
            }

            switch (Phase)
            {
                case CyclePhase.Off:
                    Enter(CyclePhase.Charging, now);
                    Cycle = 1;
                    return CycleEvent.Started;

                case CyclePhase.Threatened:
                    if (_threatGoneSince < 0f) _threatGoneSince = now;
                    if (now - _threatGoneSince < t.ThreatClearTime) return CycleEvent.None;
                    _threatGoneSince = -1f;
                    Enter(CyclePhase.Charging, now);
                    Cycle++;
                    return CycleEvent.Started;

                case CyclePhase.Charging:
                    if (o.Passed <= 0) return CycleEvent.None;
                    Enter(CyclePhase.Regrouping, now);
                    return CycleEvent.Regroup;

                case CyclePhase.Regrouping:
                    if (o.Ready >= RequiredReady(o.Participants, t.ReadyFraction) || now - PhaseSince >= t.RegroupTimeout)
                    {
                        Enter(CyclePhase.Charging, now);
                        Cycle++;
                        return CycleEvent.Recharge;
                    }

                    return CycleEvent.None;
            }

            return CycleEvent.None;
        }

        /// <summary>Riders that must be at their slots before the next charge (at least one).</summary>
        public static int RequiredReady(int participants, float fraction)
        {
            var f = fraction < 0f ? 0f : fraction > 1f ? 1f : fraction;
            return Math.Max(1, (int)Math.Ceiling(Math.Max(1, participants) * f - 1e-4f));
        }

        private void Enter(CyclePhase phase, float now)
        {
            Phase = phase;
            PhaseSince = now;
        }
    }

    /// <summary>What the game side measured for one rider this tick.</summary>
    public struct RiderObservation
    {
        /// <summary>The rider carries a couchable lance (only those cycle).</summary>
        public bool CanCycle;

        /// <summary>An enemy is within the clash radius.</summary>
        public bool Clashed;

        /// <summary>Position along the charge axis relative to the enemy's centre (m; negative = not yet there).</summary>
        public float Along;

        /// <summary>Half the enemy formation's depth (m).</summary>
        public float EnemyHalfDepth;

        /// <summary>Distance to his re-form slot (m).</summary>
        public float DistanceToSlot;
    }

    /// <summary>Per-rider transitions of the cycle charge.</summary>
    public static class RiderCycle
    {
        /// <summary>Next phase of a rider.</summary>
        /// <param name="current">Phase now.</param>
        /// <param name="formation">The formation's cycle phase.</param>
        /// <param name="cycleEnabled">Cycling is switched on and the formation has enough lancers.</param>
        /// <param name="r">Measurements.</param>
        /// <param name="clearMargin">How far beyond the enemy's rear a rider must be before he turns to his slot.</param>
        /// <param name="arriveRadius">Distance to the slot at which a rider counts as re-formed.</param>
        public static RiderPhase Next(RiderPhase current, CyclePhase formation, bool cycleEnabled, in RiderObservation r,
            float clearMargin, float arriveRadius)
        {
            if (formation == CyclePhase.Off || formation == CyclePhase.Threatened) return RiderPhase.Free;
            var cycles = cycleEnabled && r.CanCycle;

            switch (current)
            {
                case RiderPhase.Free:
                    return RiderPhase.Charging;

                case RiderPhase.Charging:
                    if (!r.Clashed && r.Along < -r.EnemyHalfDepth) return RiderPhase.Charging;
                    return cycles ? RiderPhase.RidingThrough : RiderPhase.Engaged;

                case RiderPhase.Engaged:
                    return RiderPhase.Engaged;

                case RiderPhase.RidingThrough:
                    if (!cycles) return RiderPhase.Engaged;
                    return r.Along >= r.EnemyHalfDepth + clearMargin ? RiderPhase.Regrouping : RiderPhase.RidingThrough;

                case RiderPhase.Regrouping:
                    if (!cycles) return RiderPhase.Engaged;
                    return r.DistanceToSlot <= arriveRadius ? RiderPhase.Ready : RiderPhase.Regrouping;

                case RiderPhase.Ready:
                    return cycles ? RiderPhase.Ready : RiderPhase.Engaged;
            }

            return current;
        }

        /// <summary>The next charge sends every rider still in the cycle back in; engaged riders stay in their melee.</summary>
        public static RiderPhase OnRecharge(RiderPhase current)
        {
            switch (current)
            {
                case RiderPhase.RidingThrough:
                case RiderPhase.Regrouping:
                case RiderPhase.Ready:
                    return RiderPhase.Charging;
                default:
                    return current;
            }
        }

        /// <summary>True for phases that count as "gone through" for the formation machine.</summary>
        public static bool HasPassed(RiderPhase p) => p == RiderPhase.RidingThrough || p == RiderPhase.Regrouping || p == RiderPhase.Ready;

        /// <summary>True for phases in which the rider is moved by scripted positions.</summary>
        public static bool IsScripted(RiderPhase p) => p == RiderPhase.RidingThrough || p == RiderPhase.Regrouping || p == RiderPhase.Ready;
    }
}
