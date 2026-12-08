using System.Collections.Generic;
using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class RightsChatTests
    {
        private static RightsChatTag Tag(RightsMessageKind kind, string settlement = "town_V1",
            string owner = "lord_a", string requester = "Created_17")
            => new RightsChatTag { Kind = kind, SettlementId = settlement, OwnerId = owner, RequesterId = requester };

        private static readonly RightsTagFacts AllTrue = new RightsTagFacts
        {
            SenderMatches = true,
            RecipientMatches = true,
            SettlementKnown = true,
            OwnerHoldsFief = true
        };

        [Fact]
        public void Tag_format_is_short_and_readable()
        {
            Assert.Equal("[sns:ask:town_V1:lord_a:Created_17]", RightsChat.FormatTag(Tag(RightsMessageKind.Ask)));
            Assert.Equal("[sns:grant:*:lord_a:Created_17:d42]",
                RightsChat.FormatTag(Tag(RightsMessageKind.Grant, PartnerRightsTable.AllFiefs).AsConfirmed(42)));
        }

        [Theory]
        [InlineData(RightsMessageKind.Ask, "town_V1")]
        [InlineData(RightsMessageKind.Grant, "village_V1_2")]
        [InlineData(RightsMessageKind.Refuse, "*")]
        [InlineData(RightsMessageKind.Withdraw, "*")]
        public void Tags_round_trip(RightsMessageKind kind, string settlement)
        {
            var tag = Tag(kind, settlement);
            var text = RightsChat.Compose("Some words.", tag);
            Assert.True(RightsChat.TryParse(text, out var parsed, out var shown));
            Assert.Equal("Some words.", shown);
            Assert.Equal(kind, parsed.Kind);
            Assert.Equal(settlement, parsed.SettlementId);
            Assert.Equal("lord_a", parsed.OwnerId);
            Assert.Equal("Created_17", parsed.RequesterId);
            Assert.False(parsed.Confirmed);

            var confirmed = RightsChat.Compose(shown, parsed.AsConfirmed(1234), RightsChat.MaxMessageLength);
            Assert.True(RightsChat.TryParse(confirmed, out var stamped, out var again));
            Assert.True(stamped.Confirmed);
            Assert.Equal(1234, stamped.Day);
            Assert.Equal("Some words.", again);
        }

        [Fact]
        public void Odd_ids_are_escaped()
        {
            var tag = Tag(RightsMessageKind.Grant, "town:[x] *y%", "lord a", "req z");
            var text = RightsChat.FormatTag(tag);
            Assert.Equal(1, CountOf(text, ']'));
            Assert.True(RightsChat.TryParse("hi " + text, out var parsed, out var shown));
            Assert.Equal("hi", shown);
            Assert.Equal("town:[x] *y%", parsed.SettlementId);
            Assert.Equal("lord a", parsed.OwnerId);
            Assert.Equal("req z", parsed.RequesterId);
            Assert.False(parsed.IsAllFiefs);
        }

        private static int CountOf(string text, char c)
        {
            var n = 0;
            foreach (var ch in text)
                if (ch == c) n++;
            return n;
        }

        [Theory]
        [InlineData("just chatting")]
        [InlineData("[sns:grant:town_V1:lord_a]")]
        [InlineData("[sns:grant:town_V1:lord_a:Created_17:d1:x]")]
        [InlineData("[sns:steal:town_V1:lord_a:Created_17]")]
        [InlineData("[sns:grant:town_V1:lord_a:Created_17:x5]")]
        [InlineData("[sns:grant:town_V1:lord_a:Created_17:d-5]")]
        [InlineData("[sns:grant:town_V1:lord_a:Created_17")]
        [InlineData("[sns:grant::lord_a:Created_17]")]
        [InlineData("[sns:grant:to*wn:lord_a:Created_17]")]
        [InlineData("[sns:grant:town%zz:lord_a:Created_17]")]
        [InlineData("[sns:ask:*:lord_a:Created_17]")]
        [InlineData("[SNS:grant:town_V1:lord_a:Created_17]")]
        public void Malformed_tags_are_ordinary_chat(string text)
        {
            Assert.False(RightsChat.TryParse(text, out _, out var shown));
            Assert.Equal(text, shown);
        }

        [Fact]
        public void The_last_tag_counts_and_the_text_around_it_is_kept()
        {
            var first = RightsChat.FormatTag(Tag(RightsMessageKind.Refuse));
            var second = RightsChat.FormatTag(Tag(RightsMessageKind.Grant));
            Assert.True(RightsChat.TryParse("a " + first + " b " + second + " c", out var tag, out var shown));
            Assert.Equal(RightsMessageKind.Grant, tag.Kind);
            Assert.Equal("a " + first + " b c", shown);
        }

        [Fact]
        public void Compose_shortens_the_words_never_the_tag()
        {
            var tag = Tag(RightsMessageKind.Ask);
            var formatted = RightsChat.FormatTag(tag);
            var text = RightsChat.Compose(new string('w', 500), tag);
            Assert.Equal(RightsChat.ClientMessageLength, text.Length);
            Assert.EndsWith(" " + formatted, text);
            Assert.Contains("...", text);
            Assert.True(RightsChat.TryParse(text, out var parsed, out _));
            Assert.Equal(RightsMessageKind.Ask, parsed.Kind);

            Assert.Equal(formatted, RightsChat.Compose("   ", tag));
            Assert.Null(RightsChat.Compose("x", Tag(RightsMessageKind.Ask, new string('t', 200)), 100));
        }

        [Fact]
        public void A_client_message_still_fits_after_the_server_stamp()
        {
            var tag = Tag(RightsMessageKind.Grant, new string('s', 60), new string('o', 60), new string('r', 60));
            var client = RightsChat.Compose(new string('w', 400), tag);
            Assert.True(client.Length <= RightsChat.ClientMessageLength);
            Assert.True(RightsChat.TryParse(client, out var parsed, out var shown));
            var server = RightsChat.Compose(shown, parsed.AsConfirmed(int.MaxValue), RightsChat.MaxMessageLength);
            Assert.NotNull(server);
            Assert.True(server.Length <= RightsChat.MaxMessageLength);
            Assert.Equal(shown, server.Substring(0, shown.Length));
        }

        [Fact]
        public void Answers_map_to_decisions()
        {
            Assert.Equal(PartnerDecision.Granted, Tag(RightsMessageKind.Grant).Decision);
            Assert.Equal(PartnerDecision.Refused, Tag(RightsMessageKind.Refuse).Decision);
            Assert.Equal(PartnerDecision.None, Tag(RightsMessageKind.Withdraw).Decision);
            Assert.True(Tag(RightsMessageKind.Withdraw).IsAnswer);
            Assert.False(Tag(RightsMessageKind.Ask).IsAnswer);
            Assert.Equal(0, Tag(RightsMessageKind.Grant).AsConfirmed(-3).Day);
        }

        [Fact]
        public void The_server_check_order()
        {
            var tag = Tag(RightsMessageKind.Grant);
            Assert.Equal(RightsTagProblem.None, RightsChat.Check(tag, AllTrue));
            Assert.Equal(RightsTagProblem.ForgedConfirmation, RightsChat.Check(tag.AsConfirmed(1), AllTrue));
            Assert.Equal(RightsTagProblem.SameHero, RightsChat.Check(Tag(RightsMessageKind.Grant, owner: "x", requester: "x"), AllTrue));

            var facts = AllTrue;
            facts.OwnerHoldsFief = false;
            Assert.Equal(RightsTagProblem.NotOwner, RightsChat.Check(tag, facts));
            facts.SettlementKnown = false;
            Assert.Equal(RightsTagProblem.UnknownSettlement, RightsChat.Check(tag, facts));
            // All fiefs needs no settlement, only at least one fief.
            Assert.Equal(RightsTagProblem.NotOwner, RightsChat.Check(Tag(RightsMessageKind.Grant, PartnerRightsTable.AllFiefs), facts));
            facts.RecipientMatches = false;
            Assert.Equal(RightsTagProblem.WrongRecipient, RightsChat.Check(tag, facts));
            facts.SenderMatches = false;
            Assert.Equal(RightsTagProblem.WrongSender, RightsChat.Check(tag, facts));
            Assert.Equal(RightsTagProblem.ForgedConfirmation, RightsChat.Check(tag.AsConfirmed(1), facts));
        }

        [Fact]
        public void Every_problem_has_a_note()
        {
            foreach (RightsTagProblem problem in System.Enum.GetValues(typeof(RightsTagProblem)))
            {
                var text = RightsChat.ProblemText(problem, RightsMessageKind.Ask);
                if (problem == RightsTagProblem.None) Assert.Equal(string.Empty, text);
                else Assert.StartsWith("Recruiting rights: ", text);
            }

            Assert.NotEqual(RightsChat.ProblemText(RightsTagProblem.NotOwner, RightsMessageKind.Ask),
                RightsChat.ProblemText(RightsTagProblem.NotOwner, RightsMessageKind.Grant));
        }

        [Fact]
        public void Readable_texts()
        {
            Assert.Equal("May I have recruiting rights at Pravend?", RightsChat.AskText("Pravend"));
            Assert.Equal("I grant you recruiting rights at Pravend.", RightsChat.AnswerText(RightsMessageKind.Grant, "Pravend"));
            Assert.Equal("I grant you recruiting rights at all my fiefs.", RightsChat.AnswerText(RightsMessageKind.Grant, null));
            Assert.Equal("I refuse you recruiting rights at Pravend.", RightsChat.AnswerText(RightsMessageKind.Refuse, "Pravend"));
            Assert.Contains("withdraw", RightsChat.AnswerText(RightsMessageKind.Withdraw, ""));
            Assert.Contains("granted", RightsChat.FallbackText(PartnerPolicy.AlwaysGrant));
            Assert.Contains("refused", RightsChat.FallbackText(PartnerPolicy.NeverGrant));
            Assert.Contains("relation", RightsChat.FallbackText(PartnerPolicy.RelationBased));
        }

        [Theory]
        [InlineData("!grant", RightsMessageKind.Grant, "")]
        [InlineData("  !GRANT   Pravend  ", RightsMessageKind.Grant, "Pravend")]
        [InlineData("!refuse all", RightsMessageKind.Refuse, "all")]
        [InlineData("!Withdraw Ocs Hall", RightsMessageKind.Withdraw, "Ocs Hall")]
        public void Typed_commands_are_recognised(string text, RightsMessageKind kind, string argument)
        {
            Assert.True(RightsChat.TryParseCommand(text, out var parsedKind, out var parsedArgument));
            Assert.Equal(kind, parsedKind);
            Assert.Equal(argument, parsedArgument);
        }

        [Theory]
        [InlineData("grant")]
        [InlineData("!granted")]
        [InlineData("!ask Pravend")]
        [InlineData("hello !grant")]
        [InlineData("")]
        [InlineData(null)]
        public void Other_text_is_not_a_command(string text)
        {
            Assert.False(RightsChat.TryParseCommand(text, out _, out _));
        }

        [Fact]
        public void All_fiefs_argument()
        {
            Assert.True(RightsChat.IsAllFiefsArgument("all"));
            Assert.True(RightsChat.IsAllFiefsArgument(" ALL "));
            Assert.True(RightsChat.IsAllFiefsArgument("*"));
            Assert.False(RightsChat.IsAllFiefsArgument("Allkhuur"));
            Assert.False(RightsChat.IsAllFiefsArgument(""));
            Assert.False(RightsChat.IsAllFiefsArgument(null));
        }

        [Fact]
        public void Fiefs_match_by_id_name_or_unique_prefix()
        {
            var fiefs = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("town_V1", "Pravend"),
                new KeyValuePair<string, string>("village_V1_1", "Praven Hill"),
                new KeyValuePair<string, string>("village_V1_2", "Ocs Hall"),
                new KeyValuePair<string, string>("town_V2", "Ocs")
            };

            Assert.Equal(FiefMatch.Found, RightsChat.MatchFief("pravend", fiefs, out var id));
            Assert.Equal("town_V1", id);
            Assert.Equal(FiefMatch.Found, RightsChat.MatchFief("VILLAGE_V1_2", fiefs, out id));
            Assert.Equal("village_V1_2", id);
            // An exact name wins over a longer name with the same start.
            Assert.Equal(FiefMatch.Found, RightsChat.MatchFief("Ocs", fiefs, out id));
            Assert.Equal("town_V2", id);
            Assert.Equal(FiefMatch.Found, RightsChat.MatchFief("ocs h", fiefs, out id));
            Assert.Equal("village_V1_2", id);
            Assert.Equal(FiefMatch.Ambiguous, RightsChat.MatchFief("Prav", fiefs, out id));
            Assert.Null(id);
            Assert.Equal(FiefMatch.NotFound, RightsChat.MatchFief("Sargot", fiefs, out id));
            Assert.Null(id);
            Assert.Equal(FiefMatch.NotFound, RightsChat.MatchFief("", fiefs, out _));
            Assert.Equal(FiefMatch.NotFound, RightsChat.MatchFief("Pravend", new List<KeyValuePair<string, string>>(), out _));
        }

        [Fact]
        public void Cheap_precheck()
        {
            Assert.False(RightsChat.MightContainTag(null));
            Assert.False(RightsChat.MightContainTag("hello"));
            Assert.True(RightsChat.MightContainTag("x [sns:"));
        }

        [Fact]
        public void Withdrawing_one_fief_leaves_the_all_fiefs_answer_in_force_there()
        {
            var table = new PartnerRightsTable();
            Assert.True(table.Set("lord_a", "Created_17", PartnerRightsTable.AllFiefs, PartnerDecision.Granted, 1));
            Assert.True(table.Set("lord_a", "Created_17", "town_V1", PartnerDecision.Refused, 2));
            Assert.Equal(PartnerDecision.Refused, table.Get("lord_a", "Created_17", "town_V1"));

            Assert.True(table.Set("lord_a", "Created_17", "town_V1", PartnerDecision.None, 3));
            Assert.Equal(PartnerDecision.Granted, table.Get("lord_a", "Created_17", "town_V1"));
            var allFiefs = table.Get("lord_a", "Created_17", PartnerRightsTable.AllFiefs);
            Assert.Contains("all fiefs", RightsChat.AfterWithdrawText(allFiefs, PartnerPolicy.NeverGrant));
            Assert.Contains("granted", RightsChat.AfterWithdrawText(allFiefs, PartnerPolicy.NeverGrant));
        }

        [Theory]
        [InlineData(PartnerPolicy.AlwaysGrant)]
        [InlineData(PartnerPolicy.NeverGrant)]
        [InlineData(PartnerPolicy.RelationBased)]
        public void Without_an_all_fiefs_answer_a_withdrawal_falls_back_to_the_policy(PartnerPolicy policy)
        {
            Assert.Equal(RightsChat.FallbackText(policy), RightsChat.AfterWithdrawText(PartnerDecision.None, policy));
            Assert.Contains("refused", RightsChat.AfterWithdrawText(PartnerDecision.Refused, policy));
        }
    }
}
