using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    /// <summary>
    /// Middle-earth's simpler recruiting rights (DECISIONS ME18): lords of the settlement's realm, or relation above 20
    /// with its lord or its ruler; a player's own fiefs closed to all but those they allow; never a fee.
    /// </summary>
    public class MiddleEarthRightsTests
    {
        private static readonly RightsRules Rules = RightsRules.MiddleEarthDefaults;

        private static RightsRequest Lord(int relation, bool realm = false, bool player = false) => new RightsRequest
        {
            RequesterIsPlayer = player,
            RequesterClanTier = 0,
            HasOwner = true,
            Relation = relation,
            RequesterIsRealmMember = realm
        };

        private static RightsDecision Decide(RightsRequest request) => RecruitingRights.Decide(request, Rules);

        [Theory]
        [InlineData(-100, true)]
        [InlineData(0, true)]
        [InlineData(100, true)]
        public void Lords_of_the_realm_recruit_whatever_their_relation(int relation, bool player)
        {
            Assert.Equal(RightsOutcome.Free, Decide(Lord(relation, realm: true)).Outcome);
            Assert.Equal(RightsOutcome.Free, Decide(Lord(relation, realm: true, player: player)).Outcome);
        }

        [Theory]
        [InlineData(21, RightsOutcome.Free)]
        [InlineData(20, RightsOutcome.Refused)]
        [InlineData(0, RightsOutcome.Refused)]
        [InlineData(-50, RightsOutcome.Refused)]
        public void Outside_the_realm_only_a_relation_above_20_counts(int relation, RightsOutcome expected)
        {
            foreach (var player in new[] { false, true })
            {
                var decision = Decide(Lord(relation, player: player));
                Assert.Equal(expected, decision.Outcome);
                if (expected == RightsOutcome.Refused) Assert.Equal(RightsRefusal.NotRealmOrRelation, decision.Refusal);
            }
        }

        [Fact]
        public void A_good_relation_with_the_realms_ruler_counts_like_one_with_the_lord()
        {
            var request = Lord(0);
            request.RulerRelation = 21;
            Assert.Equal(RightsOutcome.Free, Decide(request).Outcome);
            request.RulerRelation = 20;
            Assert.Equal(RightsOutcome.Refused, Decide(request).Outcome);
        }

        [Fact]
        public void There_is_never_a_fee_and_no_clan_tier()
        {
            for (var relation = -100; relation <= 100; relation++)
                Assert.NotEqual(RightsOutcome.Paid, Decide(Lord(relation, player: true)).Outcome);
            var tierless = Lord(0, realm: true, player: true);
            tierless.RequesterClanTier = 0;
            Assert.Equal(RightsOutcome.Free, Decide(tierless).Outcome);
        }

        [Fact]
        public void A_players_mercenary_clan_is_no_lord_of_the_realm_an_AI_ones_is()
        {
            Assert.True(RecruitingRights.IsRealmMember(sameRealm: true, mercenary: false, requesterIsPlayer: true));
            Assert.False(RecruitingRights.IsRealmMember(sameRealm: true, mercenary: true, requesterIsPlayer: true));
            Assert.True(RecruitingRights.IsRealmMember(sameRealm: true, mercenary: true, requesterIsPlayer: false));
            Assert.False(RecruitingRights.IsRealmMember(sameRealm: false, mercenary: false, requesterIsPlayer: false));
        }

        [Fact]
        public void War_refuses_everybody_but_the_owners_clan()
        {
            var enemy = Lord(100, realm: true);
            enemy.AtWar = true;
            enemy.AllowedByOwner = true;
            Assert.Equal(RightsRefusal.AtWar, Decide(enemy).Refusal);
            enemy.RequesterClanOwnsSettlement = true;
            Assert.Equal(RightsOutcome.Free, Decide(enemy).Outcome);
        }

        [Fact]
        public void A_closed_fief_refuses_even_the_realm_until_its_owner_allows_them()
        {
            var vassal = Lord(100, realm: true);
            vassal.ClosedByOwner = true;
            Assert.Equal(RightsRefusal.FiefClosed, Decide(vassal).Refusal);
            vassal.AllowedByOwner = true;
            Assert.Equal(RightsOutcome.Free, Decide(vassal).Outcome);

            var stranger = Lord(-100);
            stranger.ClosedByOwner = true;
            stranger.AllowedByOwner = true; // allowed by name: the relation doesn't matter
            Assert.Equal(RightsOutcome.Free, Decide(stranger).Outcome);
        }

        [Fact]
        public void The_other_players_answer_in_game_comes_first()
        {
            var partner = Lord(100, realm: true, player: true);
            partner.OwnerIsOtherPlayer = true;
            partner.PartnerDecision = PartnerDecision.Refused;
            Assert.Equal(RightsRefusal.PartnerRefuses, Decide(partner).Refusal);
            partner.PartnerDecision = PartnerDecision.Granted;
            partner.ClosedByOwner = true;
            Assert.Equal(RightsOutcome.Free, Decide(partner).Outcome);
        }

        [Fact]
        public void The_refusal_says_the_rule_and_the_relations()
        {
            var text = RecruitingRights.RefusalMessage(RightsRefusal.NotRealmOrRelation, "Imrahil", false, false, 5, Rules, 0, false, "Denethor", 12);
            Assert.Contains("Lord Imrahil has not granted you the rights", text);
            Assert.Contains("not its mercenaries", text);
            Assert.Contains("above 20", text);
            Assert.Contains("yours is 5 and 12", text);
        }

        [Fact]
        public void Calradia_keeps_its_relation_bands()
        {
            var request = Lord(0);
            Assert.Equal(RightsOutcome.Paid, RecruitingRights.Decide(request, RightsRules.Defaults).Outcome);
            Assert.False(RightsRules.Defaults.Simple);
        }
    }
}
