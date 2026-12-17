using System;
using ScarcityAndSteel.Core.Coop;
using Xunit;

namespace ScarcityAndSteel.Tests.Coop
{
    /// <summary>The speed of a co-op player's fast-forward beside a server that may be slower.</summary>
    public class PaceKeeperTests
    {
        private const double Full = 4;

        /// <summary>Campaign seconds in a real second at the normal speed.</summary>
        private const double Normal = 0.25;

        /// <summary>
        /// A player's calendar as the hosted tests showed it: it may lead the server's by a third of a second's progress,
        /// is slowed by up to a quarter beyond that, stands still from three times that lead until it is down to three
        /// quarters of it, and runs at up to double speed when it is behind.
        /// </summary>
        private sealed class Session
        {
            private const double Step = 0.01;

            private readonly PaceKeeper _keeper;
            private double _server;
            private double _player;
            private bool _halted;

            public Session(PaceKeeper keeper)
            {
                _keeper = keeper;
            }

            public double SecondsStill { get; private set; }

            public double Speed => _keeper?.Speed ?? Full;

            /// <summary>Lets real seconds pass with a server that runs at this multiple of the normal speed.</summary>
            public void Run(double seconds, double serverSpeed)
            {
                SecondsStill = 0;
                for (double t = 0; t < seconds; t += Step)
                {
                    _server += Normal * serverSpeed * Step;
                    var wanted = Normal * Speed * Step;
                    var limit = Normal * Speed * 0.35;
                    var lead = _player - _server;
                    if (_halted && lead <= limit * 0.75) _halted = false;
                    if (lead > limit * 3) _halted = true;
                    double passed;
                    if (_halted) passed = 0;
                    else if (lead > limit) passed = wanted - Math.Min(wanted * 0.25, (lead - limit) / 1.5 * Step);
                    else if (lead < -limit) passed = wanted + Math.Min(wanted, (-lead - limit) / 1.5 * Step);
                    else passed = wanted;
                    if (_halted) SecondsStill += Step;
                    _player += passed;
                    _keeper?.Frame(Step, wanted, passed);
                }
            }
        }

        [Fact]
        public void Without_it_the_map_stands_still_half_of_the_time_beside_a_slow_server()
        {
            var session = new Session(null);
            session.Run(60, 1.6);
            Assert.InRange(session.SecondsStill, 20, 40);
        }

        [Theory]
        [InlineData(1.2)]
        [InlineData(1.6)]
        [InlineData(2.5)]
        [InlineData(3.5)]
        public void The_speed_settles_at_the_servers_and_the_map_never_stops_again(double serverSpeed)
        {
            var session = new Session(new PaceKeeper(Full));
            session.Run(15, serverSpeed);
            Assert.True(session.SecondsStill < 3);
            for (int i = 0; i < 6; i++)
            {
                session.Run(10, serverSpeed);
                Assert.Equal(0, session.SecondsStill);
                Assert.InRange(session.Speed, serverSpeed * 0.85, serverSpeed * 1.15);
            }
        }

        [Fact]
        public void A_server_that_keeps_up_leaves_the_speed_alone()
        {
            var session = new Session(new PaceKeeper(Full));
            session.Run(60, Full);
            Assert.Equal(Full, session.Speed);
            Assert.Equal(0, session.SecondsStill);
        }

        [Fact]
        public void The_full_speed_is_back_soon_after_the_server_can_run_it()
        {
            var session = new Session(new PaceKeeper(Full));
            session.Run(30, 1.2);
            session.Run(8, Full);
            Assert.Equal(Full, session.Speed, 1);
            Assert.Equal(0, session.SecondsStill);
        }

        [Fact]
        public void It_never_falls_below_the_normal_speed_or_rises_above_the_one_asked_for()
        {
            var keeper = new PaceKeeper(8);
            for (int i = 0; i < 1000; i++) keeper.Frame(0.02, 1, 0);
            Assert.Equal(PaceKeeper.Lowest, keeper.Speed);
            for (int i = 0; i < 1000; i++) keeper.Frame(0.02, 1, 2);
            Assert.Equal(8, keeper.Speed);
        }

        [Fact]
        public void A_faster_fast_forward_begins_at_the_pace_the_map_has_and_rises_to_the_servers()
        {
            var session = new Session(new PaceKeeper(8, Full));
            Assert.Equal(Full, session.Speed);
            session.Run(15, 5.5);
            Assert.Equal(0, session.SecondsStill);
            session.Run(10, 5.5);
            Assert.Equal(0, session.SecondsStill);
            Assert.InRange(session.Speed, 5.5 * 0.85, 5.5 * 1.15);
        }

        [Fact]
        public void A_slower_one_holds_at_once_and_never_begins_below_the_normal_speed()
        {
            Assert.Equal(Full, new PaceKeeper(Full, 7.2).Speed);
            Assert.Equal(PaceKeeper.Lowest, new PaceKeeper(Full, 0.2).Speed);
        }

        [Fact]
        public void One_long_frame_or_a_jump_of_the_calendar_changes_little()
        {
            var keeper = new PaceKeeper(Full);
            keeper.Frame(5, 1, 0); // a loading screen
            Assert.InRange(keeper.Speed, Full * 0.89, Full);
            var before = keeper.Speed;
            keeper.Frame(0.01, 0.01, 500); // the calendar was set to the server's
            Assert.InRange(keeper.Speed, before, before * 1.011);
        }

        [Fact]
        public void A_frame_without_time_changes_nothing()
        {
            var keeper = new PaceKeeper(Full);
            keeper.Frame(0, 1, 0);
            keeper.Frame(0.01, 0, 0);
            Assert.Equal(Full, keeper.Speed);
        }

        [Fact]
        public void A_fast_forward_no_faster_than_the_normal_speed_is_left_alone()
        {
            var keeper = new PaceKeeper(0.5);
            keeper.Frame(0.01, 1, 0);
            Assert.Equal(0.5, keeper.Speed);
        }
    }
}
