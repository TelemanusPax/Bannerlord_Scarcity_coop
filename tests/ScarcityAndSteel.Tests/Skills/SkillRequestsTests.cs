using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Skills;
using Xunit;

namespace ScarcityAndSteel.Tests.Skills
{
    public class SkillRequestsTests
    {
        private const int Max = 300;

        private static double Req(int level) => SkillXpCurve.XpRequired(level, false);

        private static SkillSlot Slot(string id, int level, double extra, int focus = 0) => new SkillSlot(id, level, Req(level) + extra, focus);

        /// <summary>Everything the server checks is fine: the sender's own character, pooled, skill known and affordable.</summary>
        private static readonly SkillRequestFacts AllGood = new SkillRequestFacts
        {
            RequestsOn = true,
            PoolOn = true,
            CanSpend = true,
            HeroFound = true,
            SenderPlaysHero = true,
            HeroIsOtherPlayer = false,
            SenderLeadsHeroClan = true,
            HeroPooled = true,
            SkillKnown = true,
            AtMaxLevel = false,
            Affordable = true
        };

        private static readonly SkillSpendRequest RidingPlusOne = SkillSpendRequest.Raise("Player_1", "Riding", 1);

        // ---------------------------------------------------------------- tag format

        [Fact]
        public void Tags_are_short_and_readable()
        {
            Assert.Equal("[sns:skill:Player_1:Riding:5]", SkillRequests.FormatTag(SkillSpendRequest.Raise("Player_1", "Riding", 5)));
            Assert.Equal("[sns:skill:Player_1:*]", SkillRequests.FormatTag(SkillSpendRequest.Auto("Player_1")));
        }

        [Theory]
        [InlineData("Player_1", "Riding", 1)]
        [InlineData("Player_1", "Riding", 5)]
        [InlineData("CharacterObject_123", "OneHanded", 100)]
        [InlineData("lord_1_1.child-2", "Crafting", 42)]
        public void Raise_requests_round_trip(string hero, string skill, int levels)
        {
            var tag = SkillRequests.FormatTag(SkillSpendRequest.Raise(hero, skill, levels));
            Assert.NotNull(tag);
            Assert.True(SkillRequests.MightContainRequest(tag));
            Assert.True(SkillRequests.TryParse(tag, out var parsed));
            Assert.False(parsed.IsAuto);
            Assert.Equal(hero, parsed.HeroId);
            Assert.Equal(skill, parsed.SkillId);
            Assert.Equal(levels, parsed.Levels);
        }

        [Fact]
        public void Automatic_requests_round_trip()
        {
            var tag = SkillRequests.FormatTag(SkillSpendRequest.Auto("Player_7"));
            Assert.True(SkillRequests.TryParse(tag, out var parsed));
            Assert.True(parsed.IsAuto);
            Assert.Equal("Player_7", parsed.HeroId);
            Assert.Equal(SkillRequests.AutoSkill, parsed.SkillId);
            Assert.Equal(0, parsed.Levels);
        }

        [Fact]
        public void Surrounding_whitespace_is_ignored()
        {
            Assert.True(SkillRequests.TryParse("  [sns:skill:Player_1:Riding:2] \n", out var parsed));
            Assert.Equal("Riding", parsed.SkillId);
            Assert.Equal(2, parsed.Levels);
        }

        [Fact]
        public void The_longest_tag_fits_coops_chat_limit()
        {
            var id = new string('a', SkillRequests.MaxIdLength);
            var tag = SkillRequests.FormatTag(SkillSpendRequest.Raise(id, id, SkillRequests.MaxLevels));
            Assert.NotNull(tag);
            Assert.True(tag.Length <= RightsChat.ClientMessageLength, tag.Length + " characters");
            Assert.True(SkillRequests.TryParse(tag, out var parsed));
            Assert.Equal(id, parsed.HeroId);
        }

        // ---------------------------------------------------------------- distinct from the recruiting-rights tags

        [Fact]
        public void Skill_tags_never_parse_as_rights_tags()
        {
            foreach (var tag in new[]
                     {
                         SkillRequests.FormatTag(SkillSpendRequest.Raise("Player_1", "Riding", 5)),
                         SkillRequests.FormatTag(SkillSpendRequest.Auto("Player_1")),
                         SkillRequests.FormatTag(SkillSpendRequest.Raise("grant", "town_V1", 1))
                     })
            {
                Assert.False(RightsChat.TryParse(tag, out _, out _), tag);
                Assert.False(RightsChat.TryParse("Some words. " + tag, out _, out _), tag);
            }
        }

        [Theory]
        [InlineData(RightsMessageKind.Ask, "town_V1")]
        [InlineData(RightsMessageKind.Grant, "*")]
        [InlineData(RightsMessageKind.Refuse, "village_V1_2")]
        [InlineData(RightsMessageKind.Withdraw, "*")]
        public void Rights_tags_never_parse_as_skill_requests(RightsMessageKind kind, string settlement)
        {
            var tag = new RightsChatTag { Kind = kind, SettlementId = settlement, OwnerId = "lord_a", RequesterId = "Player_1" };
            foreach (var text in new[] { RightsChat.FormatTag(tag), RightsChat.FormatTag(tag.AsConfirmed(12)), RightsChat.Compose("Hello.", tag) })
            {
                Assert.False(SkillRequests.MightContainRequest(text), text);
                Assert.False(SkillRequests.TryParse(text, out _), text);
            }
        }

        // ---------------------------------------------------------------- malformed input

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("hello")]
        [InlineData("[sns:skill:]")]
        [InlineData("[sns:skill:Player_1]")]
        [InlineData("[sns:skill:Player_1:]")]
        [InlineData("[sns:skill:Player_1:Riding]")]
        [InlineData("[sns:skill::Riding:5]")]
        [InlineData("[sns:skill:Player_1::5]")]
        [InlineData("[sns:skill:Player_1:Riding:]")]
        [InlineData("[sns:skill:Player_1:Riding:5")]
        [InlineData("sns:skill:Player_1:Riding:5]")]
        [InlineData("[sns:skill:Player_1:Riding:5]]")]
        [InlineData("[sns:skill:Player_1:Riding:5:6]")]
        [InlineData("[sns:skill:Player_1:*:5]")]
        [InlineData("[sns:skill:*:Riding:5]")]
        [InlineData("[sns:skill:*]")]
        [InlineData("[sns:skill:Player_1:**]")]
        [InlineData("[SNS:SKILL:Player_1:Riding:5]")]
        [InlineData("[sns:skill: Player_1:Riding:5]")]
        [InlineData("[sns:skill:Player 1:Riding:5]")]
        [InlineData("[sns:skill:Player_1:Riding:5] please")]
        [InlineData("please [sns:skill:Player_1:Riding:5]")]
        [InlineData("[sns:skill:Player_1:Riding:5][sns:skill:Player_1:Riding:5]")]
        [InlineData("[sns:ask:town_V1:lord_a:Player_1]")]
        public void Malformed_messages_are_rejected(string message)
        {
            Assert.False(SkillRequests.TryParse(message, out var request));
            Assert.Null(request.HeroId);
            Assert.Null(request.SkillId);
        }

        [Theory]
        [InlineData("1", 1)]
        [InlineData("5", 5)]
        [InlineData("99", 99)]
        [InlineData("100", 100)]
        public void Level_counts_from_1_to_100_are_read(string levels, int expected)
        {
            Assert.True(SkillRequests.TryParse("[sns:skill:Player_1:Riding:" + levels + "]", out var parsed));
            Assert.Equal(expected, parsed.Levels);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("00")]
        [InlineData("05")]
        [InlineData("101")]
        [InlineData("999")]
        [InlineData("1000")]
        [InlineData("99999999999")]
        [InlineData("+5")]
        [InlineData("-1")]
        [InlineData(" 5")]
        [InlineData("5 ")]
        [InlineData("5.0")]
        [InlineData("1e2")]
        [InlineData("0x5")]
        [InlineData("five")]
        [InlineData("٥")] // Arabic-Indic digit five
        [InlineData("５")] // full-width digit five
        public void Level_counts_out_of_range_or_odd_are_rejected(string levels)
        {
            Assert.False(SkillRequests.TryParse("[sns:skill:Player_1:Riding:" + levels + "]", out _));
        }

        // ---------------------------------------------------------------- ids and formatting

        [Theory]
        [InlineData("Player_1")]
        [InlineData("a")]
        [InlineData("lord_1_1.child-2")]
        [InlineData("ABCxyz0189_-.")]
        public void Plain_ids_are_safe(string id)
        {
            Assert.True(SkillRequests.IsSafeId(id));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Player 1")]
        [InlineData("Player:1")]
        [InlineData("Player]1")]
        [InlineData("Player[1")]
        [InlineData("*")]
        [InlineData("Päyer")]
        [InlineData("Player\n1")]
        [InlineData("Player\t1")]
        public void Odd_ids_are_unsafe(string id)
        {
            Assert.False(SkillRequests.IsSafeId(id));
            Assert.Null(SkillRequests.FormatTag(SkillSpendRequest.Raise(id, "Riding", 1)));
            Assert.Null(SkillRequests.FormatTag(SkillSpendRequest.Auto(id)));
        }

        [Fact]
        public void Ids_are_limited_to_64_characters()
        {
            Assert.True(SkillRequests.IsSafeId(new string('x', SkillRequests.MaxIdLength)));
            Assert.False(SkillRequests.IsSafeId(new string('x', SkillRequests.MaxIdLength + 1)));
            var tooLong = "[sns:skill:" + new string('x', SkillRequests.MaxIdLength + 1) + ":Riding:1]";
            Assert.False(SkillRequests.TryParse(tooLong, out _));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(101)]
        [InlineData(int.MaxValue)]
        [InlineData(int.MinValue)]
        public void Requests_outside_the_level_bounds_cannot_be_formatted(int levels)
        {
            var request = SkillSpendRequest.Raise("Player_1", "Riding", levels);
            Assert.False(SkillRequests.IsValid(request));
            Assert.Null(SkillRequests.FormatTag(request));
        }

        [Fact]
        public void An_automatic_request_carries_no_level_count()
        {
            var odd = new SkillSpendRequest { HeroId = "Player_1", SkillId = SkillRequests.AutoSkill, Levels = 3 };
            Assert.True(odd.IsAuto);
            Assert.False(SkillRequests.IsValid(odd));
            Assert.Null(SkillRequests.FormatTag(odd));
            Assert.True(SkillRequests.IsValid(SkillSpendRequest.Auto("Player_1")));
        }

        [Fact]
        public void Might_contain_request_only_looks_for_the_skill_tag_start()
        {
            Assert.True(SkillRequests.MightContainRequest("hi [sns:skill:x"));
            Assert.False(SkillRequests.MightContainRequest(null));
            Assert.False(SkillRequests.MightContainRequest("[sns:ask:town_V1:lord_a:Player_1]"));
            Assert.False(SkillRequests.MightContainRequest("[SNS:SKILL:Player_1:*]"));
        }

        // ---------------------------------------------------------------- the server's check

        [Fact]
        public void A_good_request_passes()
        {
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(RidingPlusOne, AllGood));
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(SkillSpendRequest.Auto("Player_1"), AllGood));
        }

        [Fact]
        public void Campaign_wide_problems_come_first()
        {
            // Nothing known about the hero or skill at all: the campaign-wide answer still wins.
            Assert.Equal(SkillRequestProblem.RequestsOff, SkillRequests.Check(RidingPlusOne, default));

            var facts = AllGood;
            facts.RequestsOn = false;
            facts.PoolOn = false;
            facts.CanSpend = false;
            Assert.Equal(SkillRequestProblem.RequestsOff, SkillRequests.Check(RidingPlusOne, facts));
            facts.RequestsOn = true;
            Assert.Equal(SkillRequestProblem.PoolOff, SkillRequests.Check(RidingPlusOne, facts));
            facts.PoolOn = true;
            Assert.Equal(SkillRequestProblem.CannotSpend, SkillRequests.Check(RidingPlusOne, facts));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        [InlineData(101)]
        public void Raises_outside_1_to_100_levels_are_refused(int levels)
        {
            var facts = AllGood;
            facts.HeroFound = false;
            Assert.Equal(SkillRequestProblem.BadLevels, SkillRequests.Check(SkillSpendRequest.Raise("Player_1", "Riding", levels), facts));
        }

        [Fact]
        public void An_automatic_request_with_levels_is_refused()
        {
            var odd = new SkillSpendRequest { HeroId = "Player_1", SkillId = SkillRequests.AutoSkill, Levels = 1 };
            Assert.Equal(SkillRequestProblem.BadLevels, SkillRequests.Check(odd, AllGood));
        }

        [Fact]
        public void Unknown_heroes_are_refused()
        {
            var facts = AllGood;
            facts.HeroFound = false;
            Assert.Equal(SkillRequestProblem.UnknownHero, SkillRequests.Check(RidingPlusOne, facts));
            Assert.Equal(SkillRequestProblem.UnknownHero, SkillRequests.Check(SkillSpendRequest.Raise("Player 1", "Riding", 1), AllGood));
            Assert.Equal(SkillRequestProblem.UnknownHero, SkillRequests.Check(SkillSpendRequest.Raise(null, "Riding", 1), AllGood));
        }

        [Fact]
        public void The_sender_may_spend_their_own_character_whatever_the_clan_facts()
        {
            var facts = AllGood;
            facts.SenderPlaysHero = true;
            facts.SenderLeadsHeroClan = false;
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(RidingPlusOne, facts));
        }

        [Fact]
        public void The_sender_may_spend_companions_and_family_of_their_own_clan()
        {
            var facts = AllGood;
            facts.SenderPlaysHero = false;
            facts.HeroIsOtherPlayer = false;
            facts.SenderLeadsHeroClan = true;
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(SkillSpendRequest.Raise("companion_1", "Medicine", 5), facts));
        }

        [Fact]
        public void Heroes_of_other_clans_are_not_yours()
        {
            var facts = AllGood;
            facts.SenderPlaysHero = false;
            facts.HeroIsOtherPlayer = false;
            facts.SenderLeadsHeroClan = false;
            Assert.Equal(SkillRequestProblem.NotYours, SkillRequests.Check(RidingPlusOne, facts));
            Assert.Equal(SkillRequestProblem.NotYours, SkillRequests.Check(SkillSpendRequest.Auto("lord_1_1"), facts));
        }

        [Fact]
        public void Another_players_character_is_never_yours_even_in_your_clan()
        {
            var facts = AllGood;
            facts.SenderPlaysHero = false;
            facts.HeroIsOtherPlayer = true;
            facts.SenderLeadsHeroClan = true;
            Assert.Equal(SkillRequestProblem.NotYours, SkillRequests.Check(RidingPlusOne, facts));
        }

        [Fact]
        public void Heroes_without_a_pool_are_refused()
        {
            var facts = AllGood;
            facts.HeroPooled = false;
            Assert.Equal(SkillRequestProblem.NotPooled, SkillRequests.Check(RidingPlusOne, facts));
            Assert.Equal(SkillRequestProblem.NotPooled, SkillRequests.Check(SkillSpendRequest.Auto("Player_1"), facts));
        }

        [Fact]
        public void Raises_check_skill_then_cap_then_cost()
        {
            var facts = AllGood;
            facts.SkillKnown = false;
            facts.AtMaxLevel = true;
            facts.Affordable = false;
            Assert.Equal(SkillRequestProblem.UnknownSkill, SkillRequests.Check(RidingPlusOne, facts));
            facts.SkillKnown = true;
            Assert.Equal(SkillRequestProblem.AtMaxLevel, SkillRequests.Check(RidingPlusOne, facts));
            facts.AtMaxLevel = false;
            Assert.Equal(SkillRequestProblem.NotEnoughXp, SkillRequests.Check(RidingPlusOne, facts));
            Assert.Equal(SkillRequestProblem.UnknownSkill, SkillRequests.Check(SkillSpendRequest.Raise("Player_1", "Rid ing", 1), AllGood));
        }

        [Fact]
        public void Automatic_requests_only_ask_whether_anything_is_affordable()
        {
            var facts = AllGood;
            facts.SkillKnown = false;
            facts.AtMaxLevel = true;
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(SkillSpendRequest.Auto("Player_1"), facts));
            facts.Affordable = false;
            Assert.Equal(SkillRequestProblem.NothingToSpend, SkillRequests.Check(SkillSpendRequest.Auto("Player_1"), facts));
        }

        // ---------------------------------------------------------------- pool facts from the pool's own maths

        [Fact]
        public void A_raise_the_pool_pays_for_is_affordable()
        {
            var step = Req(21) - Req(20);
            var slots = new[] { Slot("Riding", 20, 0), Slot("Trade", 50, step + 1) };
            var facts = SkillRequests.WithPoolFacts(AllGood, RidingPlusOne, slots, Req, Max, AutoInvestMode.ByFocus);
            Assert.True(facts.SkillKnown);
            Assert.False(facts.AtMaxLevel);
            Assert.True(facts.Affordable);
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(RidingPlusOne, facts));
            Assert.Equal(SkillPool.CanRaise(slots, 0, Req, Max), facts.Affordable);
        }

        [Fact]
        public void A_raise_the_pool_cannot_pay_for_is_refused()
        {
            var step = Req(21) - Req(20);
            var slots = new[] { Slot("Riding", 20, 0), Slot("Trade", 50, step * 0.5) };
            var facts = SkillRequests.WithPoolFacts(AllGood, RidingPlusOne, slots, Req, Max, AutoInvestMode.ByFocus);
            Assert.True(facts.SkillKnown);
            Assert.False(facts.Affordable);
            Assert.Equal(SkillRequestProblem.NotEnoughXp, SkillRequests.Check(RidingPlusOne, facts));
        }

        [Fact]
        public void A_skill_at_the_cap_is_refused_as_such()
        {
            var slots = new[] { Slot("Riding", Max, 0), Slot("Trade", 50, 1e9) };
            var facts = SkillRequests.WithPoolFacts(AllGood, RidingPlusOne, slots, Req, Max, AutoInvestMode.ByFocus);
            Assert.True(facts.AtMaxLevel);
            Assert.False(facts.Affordable);
            Assert.Equal(SkillRequestProblem.AtMaxLevel, SkillRequests.Check(RidingPlusOne, facts));
        }

        [Fact]
        public void Skill_ids_match_exactly()
        {
            var slots = new[] { Slot("Riding", 20, 1e9) };
            var facts = SkillRequests.WithPoolFacts(AllGood, SkillSpendRequest.Raise("Player_1", "riding", 1), slots, Req, Max, AutoInvestMode.ByFocus);
            Assert.False(facts.SkillKnown);
            Assert.Equal(SkillRequestProblem.UnknownSkill, SkillRequests.Check(SkillSpendRequest.Raise("Player_1", "riding", 1), facts));
            Assert.Equal(0, SkillRequests.IndexOf(slots, "Riding"));
            Assert.Equal(-1, SkillRequests.IndexOf(slots, "riding"));
            Assert.Equal(-1, SkillRequests.IndexOf(null, "Riding"));
            Assert.Equal(-1, SkillRequests.IndexOf(slots, null));
        }

        [Fact]
        public void Pool_facts_never_keep_stale_answers()
        {
            var facts = SkillRequests.WithPoolFacts(AllGood, RidingPlusOne, null, Req, Max, AutoInvestMode.ByFocus);
            Assert.False(facts.SkillKnown);
            Assert.False(facts.AtMaxLevel);
            Assert.False(facts.Affordable);
            Assert.True(facts.HeroFound); // the other facts are left alone
            Assert.True(facts.SenderPlaysHero);
        }

        [Fact]
        public void Automatic_spending_is_affordable_when_it_would_buy_a_level_and_the_slots_stay_untouched()
        {
            var step = Req(31) - Req(30);
            var slots = new List<SkillSlot> { Slot("Riding", 30, 0, focus: 2), Slot("Trade", 50, step + 10) };
            var before = slots.Select(s => s.Clone()).ToList();
            var facts = SkillRequests.WithPoolFacts(AllGood, SkillSpendRequest.Auto("Player_1"), slots, Req, Max, AutoInvestMode.ByFocus);
            Assert.True(facts.Affordable);
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(SkillSpendRequest.Auto("Player_1"), facts));
            for (var i = 0; i < slots.Count; i++)
            {
                Assert.Equal(before[i].Level, slots[i].Level);
                Assert.Equal(before[i].Xp, slots[i].Xp, 9);
            }
        }

        [Fact]
        public void Automatic_spending_with_nothing_affordable_is_refused()
        {
            var step = Req(31) - Req(30);
            var slots = new[] { Slot("Riding", 30, 0, focus: 2), Slot("Trade", 50, step * 0.5) };
            var facts = SkillRequests.WithPoolFacts(AllGood, SkillSpendRequest.Auto("Player_1"), slots, Req, Max, AutoInvestMode.ByFocus);
            Assert.False(facts.Affordable);
            Assert.Equal(SkillRequestProblem.NothingToSpend, SkillRequests.Check(SkillSpendRequest.Auto("Player_1"), facts));
        }

        [Fact]
        public void Automatic_spending_follows_the_mode()
        {
            // Trade holds enough of its own XP for its next level, the focused skill can't be paid for.
            var tradeStep = Req(51) - Req(50);
            Assert.True(Req(201) - Req(200) > tradeStep + 1); // the curve gets steeper
            var slots = new[] { Slot("Riding", 200, 0, focus: 1), Slot("Trade", 50, tradeStep + 1) };
            var byFocus = SkillRequests.WithPoolFacts(AllGood, SkillSpendRequest.Auto("Player_1"), slots, Req, Max, AutoInvestMode.ByFocus);
            var earning = SkillRequests.WithPoolFacts(AllGood, SkillSpendRequest.Auto("Player_1"), slots, Req, Max, AutoInvestMode.EarningSkill);
            Assert.False(byFocus.Affordable); // focus mode saves the XP for Riding
            Assert.True(earning.Affordable); // earning mode levels Trade from its own XP
        }

        // ---------------------------------------------------------------- notes

        [Fact]
        public void Every_problem_has_a_prefixed_note()
        {
            foreach (SkillRequestProblem problem in Enum.GetValues(typeof(SkillRequestProblem)))
            {
                var text = SkillRequests.ProblemText(problem, "Rolf", "Riding");
                if (problem == SkillRequestProblem.None)
                {
                    Assert.Equal(string.Empty, text);
                    continue;
                }

                Assert.StartsWith(SkillRequests.NotePrefix, text);
                Assert.True(SkillRequests.IsNote(text), problem.ToString());
                Assert.True(text.Length > SkillRequests.NotePrefix.Length + 10, problem.ToString());
                Assert.True(text.Length <= RightsChat.MaxMessageLength, problem.ToString());
                Assert.DoesNotContain("[sns:", text);
            }
        }

        [Fact]
        public void Notes_name_the_hero_and_skill_when_known()
        {
            Assert.Equal("Skill pool: Rolf's pool can't pay for the next level of Riding yet.",
                SkillRequests.ProblemText(SkillRequestProblem.NotEnoughXp, "Rolf", "Riding"));
            Assert.Equal("Skill pool: that character's pool can't pay for the next level of that skill yet.",
                SkillRequests.ProblemText(SkillRequestProblem.NotEnoughXp));
            Assert.Equal("Skill pool: Rolf's Riding is already at the maximum level.",
                SkillRequests.ProblemText(SkillRequestProblem.AtMaxLevel, " Rolf ", "Riding"));
            Assert.Equal("Skill pool: nothing affordable to spend for Rolf right now.",
                SkillRequests.ProblemText(SkillRequestProblem.NothingToSpend, "Rolf"));
        }

        [Fact]
        public void Result_notes_read_naturally()
        {
            Assert.Equal("Skill pool: Rolf: Riding +2 (now 57).", SkillRequests.RaisedText("Rolf", "Riding", 2, 57));
            Assert.Equal("Skill pool: ?: ? +1 (now 21).", SkillRequests.RaisedText(null, " ", 1, 21));
            Assert.Equal("Skill pool: Rolf: spent automatically, 1 level.", SkillRequests.AutoSpentText("Rolf", 1));
            Assert.Equal("Skill pool: Rolf: spent automatically, 3 levels.", SkillRequests.AutoSpentText("Rolf", 3));
            Assert.True(SkillRequests.IsNote(SkillRequests.RaisedText("Rolf", "Riding", 2, 57)));
        }

        [Fact]
        public void Campaign_wide_refusals_close_requests_for_the_session()
        {
            Assert.True(SkillRequests.ClosesRequests(SkillRequests.ProblemText(SkillRequestProblem.RequestsOff)));
            Assert.True(SkillRequests.ClosesRequests(SkillRequests.ProblemText(SkillRequestProblem.PoolOff)));
            Assert.True(SkillRequests.ClosesRequests(SkillRequests.ProblemText(SkillRequestProblem.CannotSpend)));
            Assert.True(SkillRequests.ClosesRequests(SkillRequests.HostIgnoredText));

            foreach (var problem in new[]
                     {
                         SkillRequestProblem.Unreadable, SkillRequestProblem.BadLevels, SkillRequestProblem.UnknownHero,
                         SkillRequestProblem.NotYours, SkillRequestProblem.NotPooled, SkillRequestProblem.UnknownSkill,
                         SkillRequestProblem.AtMaxLevel, SkillRequestProblem.NotEnoughXp, SkillRequestProblem.NothingToSpend
                     })
            {
                Assert.False(SkillRequests.ClosesRequests(SkillRequests.ProblemText(problem, "Rolf", "Riding")), problem.ToString());
            }

            Assert.False(SkillRequests.ClosesRequests(SkillRequests.RaisedText("Rolf", "Riding", 1, 2)));
            Assert.False(SkillRequests.ClosesRequests(null));
            Assert.False(SkillRequests.ClosesRequests(string.Empty));
        }

        [Fact]
        public void Notes_are_recognised_by_their_exact_prefix()
        {
            Assert.True(SkillRequests.IsNote("Skill pool: anything"));
            Assert.False(SkillRequests.IsNote("skill pool: anything"));
            Assert.False(SkillRequests.IsNote("[Chat] Skill pool: anything"));
            Assert.False(SkillRequests.IsNote(null));
            Assert.Equal("anything", SkillRequests.WithoutPrefix("Skill pool: anything"));
            Assert.Equal("other text", SkillRequests.WithoutPrefix("other text"));
            Assert.Equal(string.Empty, SkillRequests.WithoutPrefix(null));
            Assert.True(SkillRequests.IsNote(SkillRequests.HostIgnoredText));
        }
    }
}
