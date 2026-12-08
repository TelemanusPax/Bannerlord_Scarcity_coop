using ScarcityAndSteel.Core.Cavalry;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Cavalry
{
    /// <summary>
    /// What the cavalry logic is doing with one rider (indexed by Agent.Index; <see cref="Agent"/> guards against
    /// index reuse). Main thread only. Nothing here is saved: it lives for one battle.
    /// </summary>
    internal struct RiderRecord
    {
        public Agent Agent;
        public FormationSession Session;

        /// <summary>Logic tick in which the rider was last seen in a formation (unseen riders are released).</summary>
        public int SeenTick;

        public RiderPhase Phase;

        /// <summary>Carries a couchable lance (only those cycle).</summary>
        public bool CanCycle;

        /// <summary>We gave the agent a scripted position (released with DisableScriptedMovement).</summary>
        public bool Scripted;

        /// <summary>We switched off automatic target selection (switched back on when released).</summary>
        public bool TargetLocked;

        /// <summary>The target we locked the agent onto.</summary>
        public Agent Target;

        /// <summary>Spread-targets assignment for the current charge (locked while the rider is charging).</summary>
        public Agent Assigned;

        /// <summary>The "ride at full speed" flag last written for the agent.</summary>
        public bool FullSpeed;

        /// <summary>Riding to a slot behind the player under Follow Me.</summary>
        public bool Following;

        /// <summary>Slot in the re-form line or the Follow Me column, valid while SlotStamp matches the session's.</summary>
        public int File, Rank, SlotStamp;

        /// <summary>Push through crowds: until when, and towards which point.</summary>
        public float PushUntil;

        public Vec2 PushPoint;

        public float NextLanceTry;

        // Last scripted order, so an identical one is not re-issued every tick.
        public Vec2 LastPos;
        public int LastFlags;
        public float ReissueAt;
    }

    /// <summary>Per-formation state of the cavalry logic (one per formation that has had local riders).</summary>
    internal sealed class FormationSession
    {
        public readonly CycleChargeMachine Machine = new CycleChargeMachine();

        public FormationSession(Formation formation)
        {
            Formation = formation;
        }

        public Formation Formation { get; }

        /// <summary>Enemy foot formation charged in the current cycle.</summary>
        public Formation Target;

        /// <summary>A new target (e.g. the AI re-targeted) taken over at the next re-charge.</summary>
        public Formation PendingTarget;

        /// <summary>Charge axis of the current cycle (unit vector, towards the enemy).</summary>
        public Vec2 Axis;

        /// <summary>Re-form point of the current cycle.</summary>
        public Vec2 Reform;

        /// <summary>Formation-level full-gallop gate (with hysteresis).</summary>
        public bool Gallop;

        public bool AssignTargets;
        public bool AssignSlots;

        /// <summary>Slot layout shared by the re-form line and the Follow Me column (one is active at a time).</summary>
        public int SlotStamp, Files = 1, Ranks = 1;

        /// <summary>Counts from the last rider pass, fed to the formation machine.</summary>
        public int Participants, Passed, Ready;

        // Follow Me.
        public bool Following;
        public Agent Leader;
        public Vec2 FollowDirection;
        public int FollowCount;
        public float FollowNextAssign;

        public int SeenTick;

        /// <summary>Back to vanilla: no cycle, no follow (rider records are released separately).</summary>
        public void Stop()
        {
            Machine.Reset();
            PendingTarget = null;
            Gallop = false;
            AssignTargets = false;
            AssignSlots = false;
            Participants = 0;
            Passed = 0;
            Ready = 0;
            Following = false;
            Leader = null;
        }
    }

    /// <summary>A man on foot who panicked after a charging horse knocked him over or pushed him back.</summary>
    internal struct FearEntry
    {
        public Agent Agent;

        /// <summary>Where the horse was when it hit him (he runs away from it).</summary>
        public Vec2 From;

        /// <summary>When he starts running (after getting up if knocked down) and when he returns to his ranks.</summary>
        public float Start, Until;

        /// <summary>His scripted flee is active.</summary>
        public bool Running;
    }
}
