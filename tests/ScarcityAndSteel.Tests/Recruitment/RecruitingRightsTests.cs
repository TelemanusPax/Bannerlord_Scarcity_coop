using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class RecruitingRightsTests
    {
        private static RightsRequest Ai(int relation) => new RightsRequest
        {
            RequesterIsPlayer = false,
            RequesterClanTier = 3,
            HasOwner = true,
            Relation = relation
        };

        private static RightsRequest Player(int relation, int tier = 3) => new RightsRequest
        {
            RequesterIsPlayer = true,
            RequesterClanTier = tier,
            HasOwner = true,
            Relation = relation
        };

        private static RightsDecision Decide(RightsRequest request) => RecruitingRights.Decide(request, RightsRules.Defaults);

        [Theory]
        [InlineData(10, RightsOutcome.Free)]
        [InlineData(55, RightsOutcome.Free)]
        [InlineData(9, RightsOutcome.Paid)]
        [InlineData(0, RightsOutcome.Paid)]
        [InlineData(-10, RightsOutcome.Paid)]
        [InlineData(-11, RightsOutcome.Refused)]
        [InlineData(-100, RightsOutcome.Refused)]
        public void Relation_bands_follow_the_decision(int relation, RightsOutcome expected)
        {
            var decision = Decide(Ai(relation));
            Assert.Equal(expected, decision.Outcome);
            if (expected == RightsOutcome.Paid) Assert.Equal(1.0, decision.FeeFraction, 9);
            if (expected == RightsOutcome.Refused) Assert.Equal(RightsRefusal.Relation, decision.Refusal);
        }

        [Fact]
        public void Own_clan_always_has_rights()
        {
            var request = Player(-100, tier: 0);
            request.RequesterClanOwnsSettlement = true;
            request.AtWar = true;
            Assert.Equal(RightsOutcome.Free, Decide(request).Outcome);
        }

        [Fact]
        public void Players_need_clan_tier_two()
        {
            Assert.Equal(RightsRefusal.ClanTier, Decide(Player(100, tier: 1)).Refusal);
            Assert.Equal(RightsOutcome.Free, Decide(Player(100, tier: 2)).Outcome);
            // The tier gate is for players only.
            var ai = Ai(100);
            ai.RequesterClanTier = 0;
            Assert.Equal(RightsOutcome.Free, Decide(ai).Outcome);
        }

        [Fact]
        public void War_refuses_even_good_friends()
        {
            var request = Ai(100);
            request.AtWar = true;
            var decision = Decide(request);
            Assert.False(decision.CanRecruit);
            Assert.Equal(RightsRefusal.AtWar, decision.Refusal);
        }

        [Fact]
        public void Settlement_without_owner_is_free()
        {
            var request = Ai(-100);
            request.HasOwner = false;
            Assert.Equal(RightsOutcome.Free, Decide(request).Outcome);
        }

        [Fact]
        public void Partner_policy_applies_between_players_only()
        {
            var rules = RightsRules.Defaults;
            var request = Player(-50);
            request.OwnerIsOtherPlayer = true;

            rules.Partner = PartnerPolicy.RelationBased;
            Assert.Equal(RightsRefusal.Relation, RecruitingRights.Decide(request, rules).Refusal);
            rules.Partner = PartnerPolicy.AlwaysGrant;
            Assert.Equal(RightsOutcome.Free, RecruitingRights.Decide(request, rules).Outcome);
            rules.Partner = PartnerPolicy.NeverGrant;
            var friend = Player(100);
            friend.OwnerIsOtherPlayer = true;
            Assert.Equal(RightsRefusal.PartnerRefuses, RecruitingRights.Decide(friend, rules).Refusal);

            // An AI lord asking a player's fief uses the relation rule whatever the policy.
            var ai = Ai(50);
            ai.OwnerIsOtherPlayer = true;
            Assert.Equal(RightsOutcome.Free, RecruitingRights.Decide(ai, rules).Outcome);

            // The clan-tier gate still comes first.
            var lowTier = Player(100, tier: 1);
            lowTier.OwnerIsOtherPlayer = true;
            rules.Partner = PartnerPolicy.AlwaysGrant;
            Assert.Equal(RightsRefusal.ClanTier, RecruitingRights.Decide(lowTier, rules).Refusal);
        }

        [Fact]
        public void Policy_setting_maps_to_choice_order()
        {
            Assert.Equal(PartnerPolicy.RelationBased, RecruitingRights.PolicyFromSetting(0));
            Assert.Equal(PartnerPolicy.AlwaysGrant, RecruitingRights.PolicyFromSetting(1));
            Assert.Equal(PartnerPolicy.NeverGrant, RecruitingRights.PolicyFromSetting(2));
            Assert.Equal(PartnerPolicy.RelationBased, RecruitingRights.PolicyFromSetting(7));
        }

        [Fact]
        public void Fee_is_a_share_of_the_price()
        {
            Assert.Equal(20, RecruitingRights.Fee(20, 1.0));
            Assert.Equal(25, RecruitingRights.Fee(50, 0.5));
            Assert.Equal(0, RecruitingRights.Fee(50, 0));
            Assert.Equal(0, RecruitingRights.Fee(0, 1));
            Assert.Equal(int.MaxValue, RecruitingRights.Fee(int.MaxValue, 10));

            // A zero fee percentage turns paid rights into free rights.
            var rules = RightsRules.Defaults;
            rules.FeePercent = 0;
            Assert.Equal(RightsOutcome.Free, RecruitingRights.Decide(Ai(0), rules).Outcome);
        }

        [Fact]
        public void Messages_match_the_spec()
        {
            Assert.Equal("Lord Derthert has not granted you the rights to recruit from this fief.",
                RecruitingRights.NoRightsMessage("Derthert", false, false));
            Assert.Equal("Lady Rhagaea has not granted you the rights to recruit from this village.",
                RecruitingRights.NoRightsMessage("Rhagaea", true, true));
            Assert.Contains("tier 2", RecruitingRights.ClanTierMessage(2));
        }
    }
}
