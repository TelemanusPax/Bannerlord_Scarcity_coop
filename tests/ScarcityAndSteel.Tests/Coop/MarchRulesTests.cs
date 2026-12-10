using System;
using ScarcityAndSteel.Core.Coop;
using Xunit;

namespace ScarcityAndSteel.Tests.Coop
{
    public class MarchRulesTests
    {
        /// <summary>A follower escorting a present, friendly leader on the open map.</summary>
        private static MarchFacts Marching() => new MarchFacts
        {
            CoopClient = true,
            FeatureOn = true,
            LeaderPresent = true,
            EscortingLeader = true,
            CanReachLeader = true,
            JoinBattlesOn = true,
            JoinDistance = 3,
            Distance = 1,
            ResumeSeconds = 1
        };

        private static MarchFacts IdleFor(double seconds)
        {
            var f = Marching();
            f.EscortingLeader = false;
            f.Idle = true;
            f.IdleSeconds = seconds;
            return f;
        }

        private static MarchFacts InBattle(double distance)
        {
            var f = Marching();
            f.LeaderInFieldBattle = true;
            f.Distance = distance;
            return f;
        }

        [Fact]
        public void Escorting_a_free_leader_needs_no_order()
            => Assert.Equal(MarchAction.None, MarchRules.Decide(Marching()).Action);

        [Fact]
        public void No_facts_do_nothing()
            => Assert.Equal(MarchAction.None, MarchRules.Decide(null).Action);

        [Theory]
        [InlineData(nameof(MarchFacts.CoopClient), MarchStopReason.SessionEnded)]
        [InlineData(nameof(MarchFacts.FeatureOn), MarchStopReason.FeatureOff)]
        [InlineData(nameof(MarchFacts.LeaderPresent), MarchStopReason.LeaderGone)]
        public void Missing_conditions_stop_the_march(string fact, MarchStopReason reason)
        {
            var f = Marching();
            typeof(MarchFacts).GetProperty(fact).SetValue(f, false);
            var decision = MarchRules.Decide(f);
            Assert.Equal(MarchAction.Stop, decision.Action);
            Assert.Equal(reason, decision.Reason);
        }

        [Theory]
        [InlineData(nameof(MarchFacts.AtWar), MarchStopReason.AtWar)]
        [InlineData(nameof(MarchFacts.LeaderInArmy), MarchStopReason.LeaderInArmy)]
        [InlineData(nameof(MarchFacts.LeaderInSiege), MarchStopReason.LeaderInSiege)]
        [InlineData(nameof(MarchFacts.OwnPartyInArmy), MarchStopReason.OwnPartyInArmy)]
        public void Wars_armies_and_sieges_stop_the_march_even_while_busy(string fact, MarchStopReason reason)
        {
            var f = Marching();
            f.Busy = true;
            typeof(MarchFacts).GetProperty(fact).SetValue(f, true);
            var decision = MarchRules.Decide(f);
            Assert.Equal(MarchAction.Stop, decision.Action);
            Assert.Equal(reason, decision.Reason);
        }

        [Fact]
        public void A_lost_session_wins_over_every_other_reason()
        {
            var f = Marching();
            f.CoopClient = false;
            f.FeatureOn = false;
            f.LeaderPresent = false;
            f.AtWar = true;
            Assert.Equal(MarchStopReason.SessionEnded, MarchRules.Decide(f).Reason);
        }

        [Fact]
        public void A_busy_party_gets_no_order()
        {
            var f = IdleFor(100);
            f.Busy = true;
            f.LeaderInFieldBattle = true;
            Assert.Equal(MarchAction.None, MarchRules.Decide(f).Action);
        }

        [Fact]
        public void An_idle_party_follows_again_after_the_resume_delay()
        {
            Assert.Equal(MarchAction.None, MarchRules.Decide(IdleFor(0.5)).Action);
            Assert.Equal(MarchAction.Escort, MarchRules.Decide(IdleFor(1)).Action);
        }

        [Fact]
        public void A_zero_resume_delay_follows_at_once()
        {
            var f = IdleFor(0);
            f.ResumeSeconds = 0;
            Assert.Equal(MarchAction.Escort, MarchRules.Decide(f).Action);
        }

        [Fact]
        public void An_idle_party_waits_while_the_leader_is_in_a_settlement_or_out_of_reach()
        {
            var inTown = IdleFor(10);
            inTown.LeaderInSettlement = true;
            Assert.Equal(MarchAction.None, MarchRules.Decide(inTown).Action);

            var unreachable = IdleFor(10);
            unreachable.CanReachLeader = false;
            Assert.Equal(MarchAction.None, MarchRules.Decide(unreachable).Action);
        }

        [Fact]
        public void A_follower_stops_outside_when_the_leader_enters_a_settlement()
        {
            var f = Marching();
            f.LeaderInSettlement = true;
            Assert.Equal(MarchAction.WaitOutside, MarchRules.Decide(f).Action);
        }

        [Fact]
        public void The_players_own_order_pauses_the_march()
        {
            var f = Marching();
            f.EscortingLeader = false; // e.g. going to a point the player clicked
            Assert.Equal(MarchAction.Pause, MarchRules.Decide(f).Action);
        }

        [Fact]
        public void A_nearby_field_battle_is_joined_once()
        {
            Assert.Equal(MarchAction.JoinBattle, MarchRules.Decide(InBattle(2.9)).Action);
            Assert.Equal(MarchAction.JoinBattle, MarchRules.Decide(InBattle(3)).Action);

            var tried = InBattle(1);
            tried.BattleAlreadyTried = true;
            Assert.Equal(MarchAction.None, MarchRules.Decide(tried).Action);
        }

        [Fact]
        public void A_far_battle_is_approached_by_following_only()
            => Assert.Equal(MarchAction.None, MarchRules.Decide(InBattle(3.1)).Action);

        [Fact]
        public void Battles_are_left_to_the_player_when_switched_off_or_unreachable()
        {
            var off = InBattle(1);
            off.JoinBattlesOn = false;
            Assert.Equal(MarchAction.None, MarchRules.Decide(off).Action);

            var unreachable = InBattle(1);
            unreachable.CanReachLeader = false;
            Assert.False(MarchRules.ShouldJoin(unreachable));
            Assert.Equal(MarchAction.None, MarchRules.Decide(unreachable).Action);
        }

        [Fact]
        public void A_player_order_during_the_leaders_battle_pauses_instead_of_joining_again()
        {
            var f = InBattle(1);
            f.BattleAlreadyTried = true;
            f.EscortingLeader = false;
            Assert.Equal(MarchAction.Pause, MarchRules.Decide(f).Action);
        }

        [Fact]
        public void On_the_way_to_the_battle_nothing_changes()
        {
            var f = InBattle(1);
            f.EscortingLeader = false;
            f.OurEngageOrder = true;
            f.BattleAlreadyTried = true;
            Assert.Equal(MarchAction.None, MarchRules.Decide(f).Action);
        }

        [Fact]
        public void When_the_battle_ends_before_arrival_the_march_follows_instead_of_meeting_the_leader()
        {
            var f = Marching();
            f.EscortingLeader = false;
            f.OurEngageOrder = true;
            Assert.Equal(MarchAction.Escort, MarchRules.Decide(f).Action);

            f.LeaderInSettlement = true;
            Assert.Equal(MarchAction.WaitOutside, MarchRules.Decide(f).Action);

            f.LeaderInSettlement = false;
            f.CanReachLeader = false;
            Assert.Equal(MarchAction.WaitOutside, MarchRules.Decide(f).Action);
        }

        [Fact]
        public void Only_a_stop_carries_a_reason()
        {
            Assert.Equal(MarchStopReason.None, new MarchDecision(MarchAction.Escort, MarchStopReason.AtWar).Reason);
            Assert.Equal(MarchStopReason.AtWar, MarchDecision.Stop(MarchStopReason.AtWar).Reason);
            Assert.Equal("Stop(AtWar)", MarchDecision.Stop(MarchStopReason.AtWar).ToString());
        }

        [Fact]
        public void Lines_are_marked_as_the_mods()
        {
            Assert.EndsWith("(Scarcity & Steel)", MarchRules.OfferLine);
            Assert.EndsWith("(Scarcity & Steel)", MarchRules.LeaveLine);
            Assert.Equal("Ana marches with your party (Scarcity & Steel)", MarchRules.LeaderNoticeStart("Ana"));
            Assert.Equal("Ana goes their own way (Scarcity & Steel)", MarchRules.LeaderNoticeStop("Ana"));
            Assert.Contains("Bo's party", MarchRules.OfferReply("Bo"));
            Assert.Contains("the other player", MarchRules.Resumed(null));
        }

        [Fact]
        public void Every_stop_reason_has_its_own_text_and_the_leader_is_told_unless_gone_or_following_us()
        {
            foreach (MarchStopReason reason in Enum.GetValues(typeof(MarchStopReason)))
            {
                var text = MarchRules.Stopped(reason, "Bo");
                Assert.Contains("Bo", text);
                if (reason == MarchStopReason.None) continue;
                Assert.NotEqual(MarchRules.Stopped(MarchStopReason.None, "Bo"), text);
                var silent = reason == MarchStopReason.SessionEnded || reason == MarchStopReason.LeaderGone
                             || reason == MarchStopReason.LeaderFollowsUs;
                Assert.Equal(!silent, MarchRules.TellsLeader(reason));
            }
        }

        [Fact]
        public void A_leader_who_follows_us_ends_a_march_that_is_not_following_yet()
        {
            foreach (var f in new[] { IdleFor(100), IdleFor(0), Marching() })
            {
                f.EscortingLeader = false;
                f.LeaderFollowsUs = true;
                var decision = MarchRules.Decide(f);
                Assert.Equal(MarchAction.Stop, decision.Action);
                Assert.Equal(MarchStopReason.LeaderFollowsUs, decision.Reason);
            }
        }

        [Fact]
        public void When_both_follow_each_other_exactly_one_player_gives_way()
        {
            var keeps = Marching();
            keeps.LeaderFollowsUs = true;
            Assert.Equal(MarchAction.None, MarchRules.Decide(keeps).Action);

            var yields = Marching();
            yields.LeaderFollowsUs = true;
            yields.YieldsOnMutualFollow = true;
            Assert.Equal(MarchStopReason.LeaderFollowsUs, MarchRules.Decide(yields).Reason);
        }

        [Fact]
        public void The_players_own_order_is_not_replaced_by_the_leaders_battle()
        {
            var f = InBattle(1);
            f.EscortingLeader = false;
            f.Idle = false;
            Assert.Equal(MarchAction.Pause, MarchRules.Decide(f).Action);
        }

        [Fact]
        public void An_idle_party_joins_the_leaders_battle_after_the_resume_delay()
        {
            var early = InBattle(1);
            early.EscortingLeader = false;
            early.Idle = true;
            early.IdleSeconds = 0.5;
            Assert.Equal(MarchAction.None, MarchRules.Decide(early).Action);

            var late = InBattle(1);
            late.EscortingLeader = false;
            late.Idle = true;
            late.IdleSeconds = 1;
            Assert.Equal(MarchAction.JoinBattle, MarchRules.Decide(late).Action);
        }

        [Fact]
        public void Waiting_text_names_the_settlement_when_known()
        {
            Assert.Contains("Pravend", MarchRules.Waiting("Bo", "Pravend"));
            Assert.Contains("a settlement", MarchRules.Waiting("Bo", null));
        }

        [Theory]
        [InlineData("!march stop", true)]
        [InlineData("  !March   STOP ", true)]
        [InlineData("!march off", true)]
        [InlineData("!unfollow", true)]
        [InlineData("!march", false)]
        [InlineData("!march stop now", false)]
        [InlineData("march stop", false)]
        [InlineData("!grant all", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void Stop_command_is_recognised(string text, bool expected)
        {
            Assert.Equal(expected, MarchRules.IsStopCommand(text));
        }

        [Fact]
        public void Messages_tell_how_to_stop()
        {
            Assert.True(MarchRules.IsStopCommand(MarchRules.StopCommand));
            Assert.Contains(MarchRules.StopCommand, MarchRules.Started("Bo"));
            Assert.Contains(MarchRules.StopCommand, MarchRules.Paused("Bo"));
            Assert.Contains(MarchRules.StopCommand, MarchRules.OfferReply("Bo"));
            Assert.Contains(MarchRules.StopCommand, MarchRules.NotMarching);
        }

        [Fact]
        public void Without_the_chat_hook_messages_say_to_talk_instead_of_typing()
        {
            foreach (var text in new[] { MarchRules.Started("Bo", false), MarchRules.Paused("Bo", false), MarchRules.OfferReply("Bo", false) })
            {
                Assert.DoesNotContain(MarchRules.StopCommand, text);
                Assert.Contains("talk to Bo", text);
            }
        }

        [Fact]
        public void A_leftover_follow_order_is_explained()
            => Assert.Contains("Bo's party", MarchRules.LeftoverReleased("Bo"));
    }
}
