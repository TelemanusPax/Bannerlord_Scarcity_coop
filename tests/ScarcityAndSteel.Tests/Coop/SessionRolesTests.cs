using ScarcityAndSteel.Core.Coop;
using Xunit;

namespace ScarcityAndSteel.Tests.Coop
{
    public class SessionRolesTests
    {
        [Theory]
        [InlineData(false, null)]
        [InlineData(true, null)]
        [InlineData(false, true)]
        [InlineData(true, true)]
        [InlineData(false, false)]
        public void Without_Coop_the_game_is_local(bool serverProcess, bool? session)
            => Assert.Equal(SessionRole.Local, SessionRoles.Decide(false, serverProcess, session));

        [Theory]
        [InlineData(null)]
        [InlineData(true)]
        [InlineData(false)]
        public void Coops_server_process_is_the_server_whatever_the_session_reads(bool? session)
            => Assert.Equal(SessionRole.Server, SessionRoles.Decide(true, true, session));

        [Fact]
        public void A_game_joined_to_a_session_is_a_client()
            => Assert.Equal(SessionRole.Client, SessionRoles.Decide(true, false, true));

        [Fact]
        public void Coop_enabled_without_a_session_is_plain_single_player()
            => Assert.Equal(SessionRole.Local, SessionRoles.Decide(true, false, false));

        [Fact]
        public void An_unreadable_session_state_counts_as_a_session()
            => Assert.Equal(SessionRole.Client, SessionRoles.Decide(true, false, null));

        [Fact]
        public void A_players_game_with_Coop_enabled_logs_as_a_client_before_any_session()
        {
            Assert.Equal(SessionRole.Local, SessionRoles.Decide(true, false, false));
            Assert.Equal(SessionRole.Client, SessionRoles.LogRole(true, false));
        }

        [Fact]
        public void Coops_server_process_logs_as_the_server()
            => Assert.Equal(SessionRole.Server, SessionRoles.LogRole(true, true));

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Without_Coop_the_log_is_local(bool serverProcess)
            => Assert.Equal(SessionRole.Local, SessionRoles.LogRole(false, serverProcess));
    }
}
