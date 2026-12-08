using ScarcityAndSteel.Core.Cavalry;
using Xunit;

namespace ScarcityAndSteel.Tests.Cavalry
{
    public class CycleChargeMachineTests
    {
        private static readonly CycleTuning Tuning = new CycleTuning { ReadyFraction = 0.6f, RegroupTimeout = 15f, ThreatClearTime = 3f };

        private static CycleObservation Obs(bool eligible = true, bool threat = false, int participants = 10, int passed = 0, int ready = 0) =>
            new CycleObservation { Eligible = eligible, Threat = threat, Participants = participants, Passed = passed, Ready = ready };

        private static CycleEvent Step(CycleChargeMachine m, float now, CycleObservation o) => m.Update(now, in o, in Tuning);

        [Fact]
        public void Stays_off_without_a_charge_order()
        {
            var m = new CycleChargeMachine();
            Assert.Equal(CycleEvent.None, Step(m, 0f, Obs(eligible: false)));
            Assert.Equal(CyclePhase.Off, m.Phase);
            Assert.Equal(0, m.Cycle);
        }

        [Fact]
        public void Full_cycle_charge_regroup_recharge()
        {
            var m = new CycleChargeMachine();
            Assert.Equal(CycleEvent.Started, Step(m, 0f, Obs()));
            Assert.Equal(CyclePhase.Charging, m.Phase);
            Assert.Equal(1, m.Cycle);

            Assert.Equal(CycleEvent.None, Step(m, 1f, Obs(passed: 0)));
            Assert.Equal(CycleEvent.Regroup, Step(m, 2f, Obs(passed: 1)));
            Assert.Equal(CyclePhase.Regrouping, m.Phase);
            Assert.Equal(2f, m.PhaseSince);

            // 60 % of 10 riders must be ready.
            Assert.Equal(CycleEvent.None, Step(m, 5f, Obs(passed: 10, ready: 5)));
            Assert.Equal(CycleEvent.Recharge, Step(m, 6f, Obs(passed: 10, ready: 6)));
            Assert.Equal(CyclePhase.Charging, m.Phase);
            Assert.Equal(2, m.Cycle);
        }

        [Fact]
        public void Recharges_after_the_regroup_timeout_even_if_few_are_ready()
        {
            var m = new CycleChargeMachine();
            Step(m, 0f, Obs());
            Step(m, 1f, Obs(passed: 1));
            Assert.Equal(CycleEvent.None, Step(m, 15.9f, Obs(passed: 3, ready: 1)));
            Assert.Equal(CycleEvent.Recharge, Step(m, 16f, Obs(passed: 3, ready: 1)));
            Assert.Equal(2, m.Cycle);
        }

        [Fact]
        public void Any_other_order_releases_the_riders()
        {
            var m = new CycleChargeMachine();
            Step(m, 0f, Obs());
            Step(m, 1f, Obs(passed: 2));
            Assert.Equal(CycleEvent.Released, Step(m, 2f, Obs(eligible: false)));
            Assert.Equal(CyclePhase.Off, m.Phase);
            Assert.Equal(0, m.Cycle);
            Assert.Equal(CycleEvent.None, Step(m, 3f, Obs(eligible: false)));

            // A new charge order starts afresh.
            Assert.Equal(CycleEvent.Started, Step(m, 4f, Obs()));
            Assert.Equal(1, m.Cycle);
        }

        [Fact]
        public void Enemy_cavalry_threat_holds_new_cycles_until_it_has_gone_for_a_while()
        {
            var m = new CycleChargeMachine();
            Step(m, 0f, Obs());
            Assert.Equal(CycleEvent.Released, Step(m, 1f, Obs(threat: true)));
            Assert.Equal(CyclePhase.Threatened, m.Phase);
            Assert.Equal(CycleEvent.None, Step(m, 2f, Obs(threat: true)));

            // Threat gone at t=3; a flicker back at t=4 restarts the clear timer.
            Assert.Equal(CycleEvent.None, Step(m, 3f, Obs()));
            Assert.Equal(CycleEvent.None, Step(m, 4f, Obs(threat: true)));
            Assert.Equal(CycleEvent.None, Step(m, 5f, Obs()));
            Assert.Equal(CycleEvent.None, Step(m, 7.9f, Obs()));
            Assert.Equal(CycleEvent.Started, Step(m, 8f, Obs()));
            Assert.Equal(CyclePhase.Charging, m.Phase);
            Assert.Equal(2, m.Cycle);
        }

        [Fact]
        public void Threat_from_off_does_not_start_a_cycle()
        {
            var m = new CycleChargeMachine();
            Assert.Equal(CycleEvent.Released, Step(m, 0f, Obs(threat: true)));
            Assert.Equal(CyclePhase.Threatened, m.Phase);
            Assert.Equal(0, m.Cycle);
        }

        [Theory]
        [InlineData(10, 0.6f, 6)]
        [InlineData(5, 1f, 5)]
        [InlineData(3, 0.5f, 2)]
        [InlineData(0, 0.6f, 1)]
        [InlineData(10, 0f, 1)]
        [InlineData(10, 2f, 10)]
        public void Required_ready_riders(int participants, float fraction, int expected)
        {
            Assert.Equal(expected, CycleChargeMachine.RequiredReady(participants, fraction));
        }
    }

    public class RiderCycleTests
    {
        private const float Margin = 10f;
        private const float Arrive = 8f;

        private static RiderObservation R(bool canCycle = true, bool clashed = false, float along = -100f, float halfDepth = 5f,
            float distanceToSlot = 100f) =>
            new RiderObservation { CanCycle = canCycle, Clashed = clashed, Along = along, EnemyHalfDepth = halfDepth, DistanceToSlot = distanceToSlot };

        private static RiderPhase Next(RiderPhase current, RiderObservation r, CyclePhase formation = CyclePhase.Charging, bool enabled = true) =>
            RiderCycle.Next(current, formation, enabled, in r, Margin, Arrive);

        [Theory]
        [InlineData(CyclePhase.Off)]
        [InlineData(CyclePhase.Threatened)]
        public void Riders_are_free_when_the_formation_is_not_cycling(CyclePhase formation)
        {
            Assert.Equal(RiderPhase.Free, Next(RiderPhase.Regrouping, R(), formation));
            Assert.Equal(RiderPhase.Free, Next(RiderPhase.Engaged, R(), formation));
        }

        [Fact]
        public void Free_riders_join_the_charge()
        {
            Assert.Equal(RiderPhase.Charging, Next(RiderPhase.Free, R()));
            Assert.Equal(RiderPhase.Charging, Next(RiderPhase.Free, R(), CyclePhase.Regrouping));
        }

        [Fact]
        public void Lancer_rides_through_after_the_clash()
        {
            Assert.Equal(RiderPhase.Charging, Next(RiderPhase.Charging, R(along: -30f)));
            Assert.Equal(RiderPhase.RidingThrough, Next(RiderPhase.Charging, R(clashed: true, along: -30f)));
            // Reaching the enemy's front without touching anyone also counts.
            Assert.Equal(RiderPhase.RidingThrough, Next(RiderPhase.Charging, R(along: -5f)));
        }

        [Fact]
        public void Riders_without_a_couchable_lance_stay_in_melee()
        {
            Assert.Equal(RiderPhase.Engaged, Next(RiderPhase.Charging, R(canCycle: false, clashed: true)));
            Assert.Equal(RiderPhase.Engaged, Next(RiderPhase.Engaged, R(canCycle: false)));
            Assert.Equal(RiderPhase.Engaged, Next(RiderPhase.Charging, R(clashed: true), enabled: false));
        }

        [Fact]
        public void Riding_through_turns_to_regrouping_once_clear_of_the_enemy()
        {
            Assert.Equal(RiderPhase.RidingThrough, Next(RiderPhase.RidingThrough, R(along: 14f)));
            Assert.Equal(RiderPhase.Regrouping, Next(RiderPhase.RidingThrough, R(along: 15f)));
        }

        [Fact]
        public void Regrouping_rider_is_ready_at_his_slot()
        {
            Assert.Equal(RiderPhase.Regrouping, Next(RiderPhase.Regrouping, R(distanceToSlot: 9f)));
            Assert.Equal(RiderPhase.Ready, Next(RiderPhase.Regrouping, R(distanceToSlot: 8f)));
            Assert.Equal(RiderPhase.Ready, Next(RiderPhase.Ready, R(distanceToSlot: 20f)));
        }

        [Fact]
        public void Switching_cycling_off_mid_cycle_hands_riders_to_melee()
        {
            Assert.Equal(RiderPhase.Engaged, Next(RiderPhase.RidingThrough, R(), enabled: false));
            Assert.Equal(RiderPhase.Engaged, Next(RiderPhase.Regrouping, R(), enabled: false));
            Assert.Equal(RiderPhase.Engaged, Next(RiderPhase.Ready, R(), enabled: false));
        }

        [Theory]
        [InlineData(RiderPhase.RidingThrough, RiderPhase.Charging)]
        [InlineData(RiderPhase.Regrouping, RiderPhase.Charging)]
        [InlineData(RiderPhase.Ready, RiderPhase.Charging)]
        [InlineData(RiderPhase.Engaged, RiderPhase.Engaged)]
        [InlineData(RiderPhase.Charging, RiderPhase.Charging)]
        [InlineData(RiderPhase.Free, RiderPhase.Free)]
        public void Recharge_sends_the_cycling_riders_back_in(RiderPhase before, RiderPhase after)
        {
            Assert.Equal(after, RiderCycle.OnRecharge(before));
        }

        [Fact]
        public void Passed_and_scripted_phases()
        {
            Assert.True(RiderCycle.HasPassed(RiderPhase.RidingThrough));
            Assert.True(RiderCycle.HasPassed(RiderPhase.Ready));
            Assert.False(RiderCycle.HasPassed(RiderPhase.Charging));
            Assert.False(RiderCycle.HasPassed(RiderPhase.Engaged));
            Assert.True(RiderCycle.IsScripted(RiderPhase.Regrouping));
            Assert.False(RiderCycle.IsScripted(RiderPhase.Charging));
        }
    }
}
