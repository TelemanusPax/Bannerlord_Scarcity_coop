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

        [Theory]
        [InlineData(100)]
        [InlineData(0)]
        [InlineData(-100)]
        public void A_fief_kept_to_its_own_clan_refuses_every_other_lord(int relation)
        {
            var request = Ai(relation);
            request.ClosedByOwner = true;
            Assert.Equal(RightsOutcome.Refused, Decide(request).Outcome);
            Assert.Equal(RightsRefusal.FiefClosed, Decide(request).Refusal);

            request.RequesterClanOwnsSettlement = true;
            Assert.Equal(RightsOutcome.Free, Decide(request).Outcome);
        }

        [Theory]
        [InlineData(PartnerDecision.None, true, RightsOutcome.Refused)]
        [InlineData(PartnerDecision.Refused, true, RightsOutcome.Refused)]
        [InlineData(PartnerDecision.Granted, true, RightsOutcome.Free)]
        [InlineData(PartnerDecision.Granted, false, RightsOutcome.Refused)]
        public void A_closed_fief_opens_for_the_other_player_only_by_the_owners_own_answer(PartnerDecision answer,
            bool answersCount, RightsOutcome expected)
        {
            var request = Player(100);
            request.ClosedByOwner = true;
            request.OwnerIsOtherPlayer = true;
            request.PartnerDecision = answer;
            var rules = RightsRules.Defaults;
            rules.PartnerRequests = answersCount;
            rules.Partner = PartnerPolicy.AlwaysGrant; // the campaign's default never opens a closed fief
            Assert.Equal(expected, RecruitingRights.Decide(request, rules).Outcome);
        }

        [Fact]
        public void The_refusal_at_a_closed_fief_says_why()
        {
            Assert.Equal("Lord Derthert has not granted you the rights to recruit from this village. "
                         + "Scarcity & Steel: he lets only his own clan recruit here.",
                RecruitingRights.RefusalMessage(RightsRefusal.FiefClosed, "Derthert", false, true, 50, RightsRules.Defaults, 3, false));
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

        private static RightsRequest Partner(int relation, PartnerDecision decision, int tier = 3)
        {
            var request = Player(relation, tier);
            request.OwnerIsOtherPlayer = true;
            request.PartnerDecision = decision;
            return request;
        }

        [Theory]
        [InlineData(PartnerPolicy.RelationBased)]
        [InlineData(PartnerPolicy.AlwaysGrant)]
        [InlineData(PartnerPolicy.NeverGrant)]
        public void The_owners_answer_beats_policy_and_relation(PartnerPolicy policy)
        {
            var rules = RightsRules.Defaults;
            rules.Partner = policy;

            Assert.Equal(RightsOutcome.Free, RecruitingRights.Decide(Partner(-100, PartnerDecision.Granted), rules).Outcome);
            Assert.Equal(RightsOutcome.Free, RecruitingRights.Decide(Partner(0, PartnerDecision.Granted), rules).Outcome);
            var refused = RecruitingRights.Decide(Partner(100, PartnerDecision.Refused), rules);
            Assert.False(refused.CanRecruit);
            Assert.Equal(RightsRefusal.PartnerRefuses, refused.Refusal);
        }

        [Fact]
        public void Without_an_answer_the_policy_still_decides()
        {
            var rules = RightsRules.Defaults;
            rules.Partner = PartnerPolicy.RelationBased;
            Assert.Equal(RightsOutcome.Paid, RecruitingRights.Decide(Partner(0, PartnerDecision.None), rules).Outcome);
            Assert.Equal(RightsRefusal.Relation, RecruitingRights.Decide(Partner(-50, PartnerDecision.None), rules).Refusal);
            rules.Partner = PartnerPolicy.AlwaysGrant;
            Assert.Equal(RightsOutcome.Free, RecruitingRights.Decide(Partner(-50, PartnerDecision.None), rules).Outcome);
            rules.Partner = PartnerPolicy.NeverGrant;
            Assert.Equal(RightsRefusal.PartnerRefuses, RecruitingRights.Decide(Partner(50, PartnerDecision.None), rules).Refusal);
        }

        [Fact]
        public void Answers_are_ignored_when_in_game_answers_are_off()
        {
            var rules = RightsRules.Defaults;
            Assert.True(rules.PartnerRequests);
            rules.PartnerRequests = false;
            rules.Partner = PartnerPolicy.NeverGrant;
            Assert.Equal(RightsRefusal.PartnerRefuses, RecruitingRights.Decide(Partner(50, PartnerDecision.Granted), rules).Refusal);
            rules.Partner = PartnerPolicy.AlwaysGrant;
            Assert.Equal(RightsOutcome.Free, RecruitingRights.Decide(Partner(-50, PartnerDecision.Refused), rules).Outcome);
            rules.Partner = PartnerPolicy.RelationBased;
            Assert.Equal(RightsOutcome.Paid, RecruitingRights.Decide(Partner(0, PartnerDecision.Granted), rules).Outcome);
        }

        [Fact]
        public void Answers_apply_between_players_only()
        {
            var rules = RightsRules.Defaults;

            // An AI requester at a player's fief: relation rule.
            var ai = Ai(-50);
            ai.OwnerIsOtherPlayer = true;
            ai.PartnerDecision = PartnerDecision.Granted;
            Assert.Equal(RightsRefusal.Relation, RecruitingRights.Decide(ai, rules).Refusal);

            // A player at an AI lord's fief: a stray answer means nothing.
            var player = Player(-50);
            player.PartnerDecision = PartnerDecision.Granted;
            Assert.Equal(RightsRefusal.Relation, RecruitingRights.Decide(player, rules).Refusal);
        }

        [Fact]
        public void Own_clan_tier_and_war_come_before_the_answer()
        {
            var rules = RightsRules.Defaults;

            var ownClan = Partner(-100, PartnerDecision.Refused, tier: 0);
            ownClan.RequesterClanOwnsSettlement = true;
            Assert.Equal(RightsOutcome.Free, RecruitingRights.Decide(ownClan, rules).Outcome);

            Assert.Equal(RightsRefusal.ClanTier, RecruitingRights.Decide(Partner(100, PartnerDecision.Granted, tier: 1), rules).Refusal);

            var war = Partner(100, PartnerDecision.Granted);
            war.AtWar = true;
            Assert.Equal(RightsRefusal.AtWar, RecruitingRights.Decide(war, rules).Refusal);
        }

        [Fact]
        public void A_fief_answer_beats_the_all_fiefs_answer_in_the_rules()
        {
            var table = new PartnerRightsTable();
            table.Set("owner", "player", PartnerRightsTable.AllFiefs, PartnerDecision.Refused, 1);
            table.Set("owner", "player", "town_A", PartnerDecision.Granted, 2);
            var rules = RightsRules.Defaults;
            rules.Partner = PartnerPolicy.AlwaysGrant;

            var atTown = Partner(0, table.Get("owner", "player", "town_A"));
            var atVillage = Partner(0, table.Get("owner", "player", "village_B"));
            var elsewhere = Partner(0, table.Get("another_owner", "player", "town_C"));
            Assert.Equal(RightsOutcome.Free, RecruitingRights.Decide(atTown, rules).Outcome);
            Assert.Equal(RightsRefusal.PartnerRefuses, RecruitingRights.Decide(atVillage, rules).Refusal);
            Assert.Equal(RightsOutcome.Free, RecruitingRights.Decide(elsewhere, rules).Outcome);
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
            Assert.Equal(
                "Scarcity & Steel: your clan needs tier 2 to recruit in towns and villages; it is tier 0 now (renown raises the clan tier).",
                RecruitingRights.ClanTierMessage(2, 0));
        }

        [Fact]
        public void Refusal_messages_name_the_real_reason()
        {
            var rules = RightsRules.Defaults;

            // Bug report: a clan-less player (tier 0) saw "You have 0. You need 0."; the tier rule now says so.
            var tier = RecruitingRights.RefusalMessage(RightsRefusal.ClanTier, "Derthert", false, true, 0, rules, 0, false);
            Assert.Contains("needs tier 2", tier);
            Assert.Contains("it is tier 0", tier);
            Assert.DoesNotContain("You need 0", tier);

            Assert.Equal("Lord Derthert has not granted you the rights to recruit from this fief. "
                         + "Scarcity & Steel: your relation with him is -15; he sells recruiting rights from -10 and grants them without a fee from 10.",
                RecruitingRights.RefusalMessage(RightsRefusal.Relation, "Derthert", false, false, -15, rules, 3, false));
            Assert.Equal("Lady Rhagaea has not granted you the rights to recruit from this village. "
                         + "Scarcity & Steel: you are at war with her realm.",
                RecruitingRights.RefusalMessage(RightsRefusal.AtWar, "Rhagaea", true, true, 40, rules, 3, false));
            Assert.Contains("she refused your request",
                RecruitingRights.RefusalMessage(RightsRefusal.PartnerRefuses, "Rhagaea", true, true, 40, rules, 3, true));
            Assert.Contains("Never grant",
                RecruitingRights.RefusalMessage(RightsRefusal.PartnerRefuses, "Rhagaea", true, true, 40, rules, 3, false));
            Assert.Equal(string.Empty, RecruitingRights.RefusalReason(RightsRefusal.None, false, 0, rules, false));
        }
    }
}
