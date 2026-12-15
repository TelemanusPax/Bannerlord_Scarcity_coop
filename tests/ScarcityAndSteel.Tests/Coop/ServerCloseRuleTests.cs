using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Coop;
using Xunit;

namespace ScarcityAndSteel.Tests.Coop
{
    /// <summary>When the co-op server the host's game started closes itself.</summary>
    public class ServerCloseRuleTests
    {
        private const double Wait = 600;

        private readonly ServerCloseRule _rule = new ServerCloseRule();

        private double? Update(double now, bool hostRuns, bool connected, bool hostQuit = true) => _rule.Update(now, hostRuns, hostQuit, connected, Wait);

        [Fact]
        public void It_stays_while_the_hosts_game_runs()
        {
            Assert.Null(Update(0, true, false));
            Assert.Null(Update(100, true, true));
            Assert.Null(Update(90000, true, false));
            Assert.True(_rule.EverConnected);
        }

        [Fact]
        public void The_host_quits_last_it_closes_soon()
        {
            Update(0, true, true);
            Assert.Null(Update(10, false, true)); // the host's own connection ends a moment after the game
            Assert.Equal(29, Update(11, false, false));
            Assert.Equal(1, Update(39, false, false));
            Assert.Equal(0, Update(40, false, false));
            Assert.Equal(0, Update(500, false, false));
        }

        [Fact]
        public void The_friend_plays_on_after_the_host_quit()
        {
            Update(0, true, true);
            for (var now = 10; now < 5000; now += 10) Assert.Null(Update(now, false, true));
            // The friend's connection dropped, or they left: they get the long wait to come back.
            Assert.Equal(Wait - 10, Update(5000, false, false));
            Assert.Null(Update(5100, false, true));
            Assert.Equal(Wait - 100, Update(5200, false, false));
            Assert.Equal(0, Update(5100 + Wait, false, false));
        }

        [Fact]
        public void After_a_crash_the_host_has_time_to_come_back()
        {
            Update(0, true, true);
            Assert.Equal(Wait, Update(10, false, false, hostQuit: false));
            Assert.Equal(Wait - 300, Update(310, false, false, hostQuit: false));
            // The host is back from a new game, which this server doesn't watch, and leaves again.
            Assert.Null(Update(320, false, true));
            Assert.Equal(Wait - 1, Update(321, false, false));
        }

        [Fact]
        public void Nobody_ever_joined_it_closes_soon_with_nothing_to_save()
        {
            Assert.Equal(ServerCloseRule.QuitWaitSeconds, Update(50, false, false));
            Assert.Equal(0, Update(80, false, false));
            Assert.False(_rule.EverConnected);
        }

        [Fact]
        public void A_short_wait_setting_shortens_the_quit_wait_too()
        {
            Assert.Equal(10, _rule.Update(5, false, true, false, 10));
            Assert.Equal(0, _rule.Update(15, false, true, false, 10));
        }

        [Theory]
        [InlineData(0, true)]
        [InlineData(-1, true)]
        [InlineData(1, false)] // Task Manager
        [InlineData(unchecked((int)0xC0000005), false)] // access violation
        [InlineData(unchecked((int)0xE0434352), false)] // unhandled .NET exception
        public void Exit_codes(int code, bool quit) => Assert.Equal(quit, ServerCloseRule.IsQuit(code));

        [Fact]
        public void The_hosts_process_id_from_the_command_line()
        {
            Assert.Equal(4711, ServerCloseRule.OwnerProcessId(new[] { "Bannerlord.exe", "/singleplayer", "/server", "/CoopOwner", "4711", "/coopvisibility", "None" }));
            Assert.Equal(0, ServerCloseRule.OwnerProcessId(new[] { "Bannerlord.exe", "/singleplayer", "/server" }));
            Assert.Equal(0, ServerCloseRule.OwnerProcessId(new[] { "/server", "/coopowner" }));
            Assert.Equal(0, ServerCloseRule.OwnerProcessId(new[] { "/coopowner", "/server" }));
            Assert.Equal(0, ServerCloseRule.OwnerProcessId(new[] { "/coopowner", "-5" }));
            Assert.Equal(0, ServerCloseRule.OwnerProcessId(null));
        }

        [Fact]
        public void Three_saves_take_turns()
        {
            var saves = new Dictionary<string, DateTime> { ["my save"] = new DateTime(2026, 1, 1) };
            Assert.Equal("coop_closed_1", ServerCloseRule.SaveName("coop_closed_", saves));
            saves["coop_closed_1"] = new DateTime(2026, 12, 1);
            Assert.Equal("coop_closed_2", ServerCloseRule.SaveName("coop_closed_", saves));
            saves["coop_closed_2"] = new DateTime(2026, 12, 2);
            saves["coop_closed_3"] = new DateTime(2026, 12, 3);
            Assert.Equal("coop_closed_1", ServerCloseRule.SaveName("coop_closed_", saves));
            saves["coop_closed_1"] = new DateTime(2026, 12, 4);
            Assert.Equal("coop_closed_2", ServerCloseRule.SaveName("coop_closed_", saves));
            // A deleted one is used again; times that can't be read count as the oldest.
            saves.Remove("coop_closed_3");
            Assert.Equal("coop_closed_3", ServerCloseRule.SaveName("coop_closed_", saves));
            saves["coop_closed_3"] = DateTime.MinValue;
            Assert.Equal("coop_closed_3", ServerCloseRule.SaveName("coop_closed_", saves));
            Assert.Equal("coop_closed_1", ServerCloseRule.SaveName("coop_closed_", null));
        }
    }
}
