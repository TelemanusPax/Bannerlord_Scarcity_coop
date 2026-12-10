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

        private static SkillSlot Slot(string id, int level, double extra) => new SkillSlot(id, level, Req(level) + extra);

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
        [InlineData("101", 101)]
        [InlineData("1000", 1000)]
        [InlineData("2334", 2334)]
        public void Level_counts_from_1_to_the_highest_level_are_read(string levels, int expected)
        {
            Assert.True(SkillRequests.TryParse("[sns:skill:Player_1:Riding:" + levels + "]", out var parsed));
            Assert.Equal(expected, parsed.Levels);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("00")]
        [InlineData("05")]
        [InlineData("2335")]
        [InlineData("9999")]
        [InlineData("10000")]
        [InlineData("02334")]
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
        [InlineData(2335)]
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
        [InlineData(2335)]
        public void Raises_outside_1_to_the_highest_level_are_refused(int levels)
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
        public void A_player_who_joined_another_players_clan_develops_its_companions_and_family()
        {
            var facts = AllGood;
            facts.SenderPlaysHero = false;
            facts.HeroIsOtherPlayer = false;
            facts.SenderLeadsHeroClan = false;
            facts.SenderInHeroClan = true;
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(SkillSpendRequest.Raise("companion_1", "Medicine", 5), facts));
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(SkillSpendRequest.Auto("companion_1"), facts));
            // ...but never the other player's own character, even in the same clan.
            facts.HeroIsOtherPlayer = true;
            Assert.Equal(SkillRequestProblem.NotYours, SkillRequests.Check(SkillSpendRequest.Raise("companion_1", "Medicine", 5), facts));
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
            var facts = SkillRequests.WithPoolFacts(AllGood, RidingPlusOne, slots, Req, Max, AutoInvestMode.EarningSkill);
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
            var facts = SkillRequests.WithPoolFacts(AllGood, RidingPlusOne, slots, Req, Max, AutoInvestMode.EarningSkill);
            Assert.True(facts.SkillKnown);
            Assert.False(facts.Affordable);
            Assert.Equal(SkillRequestProblem.NotEnoughXp, SkillRequests.Check(RidingPlusOne, facts));
        }

        [Fact]
        public void A_skill_at_the_cap_is_refused_as_such()
        {
            var slots = new[] { Slot("Riding", Max, 0), Slot("Trade", 50, 1e9) };
            var facts = SkillRequests.WithPoolFacts(AllGood, RidingPlusOne, slots, Req, Max, AutoInvestMode.EarningSkill);
            Assert.True(facts.AtMaxLevel);
            Assert.False(facts.Affordable);
            Assert.Equal(SkillRequestProblem.AtMaxLevel, SkillRequests.Check(RidingPlusOne, facts));
        }

        [Fact]
        public void Skill_ids_match_exactly()
        {
            var slots = new[] { Slot("Riding", 20, 1e9) };
            var facts = SkillRequests.WithPoolFacts(AllGood, SkillSpendRequest.Raise("Player_1", "riding", 1), slots, Req, Max, AutoInvestMode.EarningSkill);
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
            var facts = SkillRequests.WithPoolFacts(AllGood, RidingPlusOne, null, Req, Max, AutoInvestMode.EarningSkill);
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
            var slots = new List<SkillSlot> { Slot("Riding", 30, 0), Slot("Trade", 50, step + 10) };
            var before = slots.Select(s => s.Clone()).ToList();
            var facts = SkillRequests.WithPoolFacts(AllGood, SkillSpendRequest.Auto("Player_1"), slots, Req, Max, AutoInvestMode.BestSkills);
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
            var slots = new[] { Slot("Riding", 30, 0), Slot("Trade", 50, step * 0.5) };
            var facts = SkillRequests.WithPoolFacts(AllGood, SkillSpendRequest.Auto("Player_1"), slots, Req, Max, AutoInvestMode.BestSkills);
            Assert.False(facts.Affordable);
            Assert.Equal(SkillRequestProblem.NothingToSpend, SkillRequests.Check(SkillSpendRequest.Auto("Player_1"), facts));
        }

        [Fact]
        public void Automatic_spending_follows_the_mode()
        {
            // Trade holds enough of its own XP for its next level; the lowest of the three best skills can't be paid for.
            var tradeStep = Req(51) - Req(50);
            Assert.True(Req(181) - Req(180) > tradeStep + 1); // the curve gets steeper
            var slots = new[] { Slot("Riding", 200, 0), Slot("Bow", 190, 0), Slot("Athletics", 180, 0), Slot("Trade", 50, tradeStep + 1) };
            var best = SkillRequests.WithPoolFacts(AllGood, SkillSpendRequest.Auto("Player_1"), slots, Req, Max, AutoInvestMode.BestSkills);
            var earning = SkillRequests.WithPoolFacts(AllGood, SkillSpendRequest.Auto("Player_1"), slots, Req, Max, AutoInvestMode.EarningSkill);
            Assert.False(best.Affordable); // best-skills mode saves the XP for Athletics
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
            Assert.Equal("Skill tree: Rolf's pool can't pay for the next level of Riding yet.",
                SkillRequests.ProblemText(SkillRequestProblem.NotEnoughXp, "Rolf", "Riding"));
            Assert.Equal("Skill tree: that character's pool can't pay for the next level of that skill yet.",
                SkillRequests.ProblemText(SkillRequestProblem.NotEnoughXp));
            Assert.Equal("Skill tree: Rolf's Riding is already at the maximum level.",
                SkillRequests.ProblemText(SkillRequestProblem.AtMaxLevel, " Rolf ", "Riding"));
            Assert.Equal("Skill tree: nothing affordable to spend for Rolf right now.",
                SkillRequests.ProblemText(SkillRequestProblem.NothingToSpend, "Rolf"));
        }

        [Fact]
        public void Result_notes_read_naturally()
        {
            Assert.Equal("Skill tree: Rolf: Riding +2 (now 57).", SkillRequests.RaisedText("Rolf", "Riding", 2, 57));
            Assert.Equal("Skill tree: ?: ? +1 (now 21).", SkillRequests.RaisedText(null, " ", 1, 21));
            Assert.Equal("Skill tree: Rolf: spent automatically, 1 level.", SkillRequests.AutoSpentText("Rolf", 1));
            Assert.Equal("Skill tree: Rolf: spent automatically, 3 levels.", SkillRequests.AutoSpentText("Rolf", 3));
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
                         SkillRequestProblem.AtMaxLevel, SkillRequestProblem.NotEnoughXp, SkillRequestProblem.NothingToSpend,
                         SkillRequestProblem.UnknownPerk, SkillRequestProblem.PerkAlreadyPicked, SkillRequestProblem.PerkOtherChosen,
                         SkillRequestProblem.PerkSkillTooLow, SkillRequestProblem.PerkEarlierTierFirst, SkillRequestProblem.SecondPerkOff,
                         SkillRequestProblem.SecondPerkNeedsFirst, SkillRequestProblem.SecondPerkPriceChanged, SkillRequestProblem.SecondPerkNotEnoughXp
                     })
            {
                Assert.False(SkillRequests.ClosesRequests(SkillRequests.ProblemText(problem, "Rolf", "Riding")), problem.ToString());
            }

            Assert.False(SkillRequests.ClosesRequests(SkillRequests.RaisedText("Rolf", "Riding", 1, 2)));
            Assert.False(SkillRequests.ClosesRequests(SkillRequests.PerkPickedText("Rolf", "Nomadic Traditions")));
            Assert.False(SkillRequests.ClosesRequests(SkillRequests.SecondPerkPickedText("Rolf", "Nomadic Traditions", 635)));
            Assert.False(SkillRequests.ClosesRequests(null));
            Assert.False(SkillRequests.ClosesRequests(string.Empty));
        }

        [Fact]
        public void Notes_are_recognised_by_their_exact_prefix()
        {
            Assert.True(SkillRequests.IsNote("Skill tree: anything"));
            Assert.False(SkillRequests.IsNote("skill tree: anything"));
            Assert.False(SkillRequests.IsNote("Skill pool: anything")); // the old window's prefix
            Assert.False(SkillRequests.IsNote("[Chat] Skill tree: anything"));
            Assert.False(SkillRequests.IsNote(null));
            Assert.Equal("anything", SkillRequests.WithoutPrefix("Skill tree: anything"));
            Assert.Equal("other text", SkillRequests.WithoutPrefix("other text"));
            Assert.Equal(string.Empty, SkillRequests.WithoutPrefix(null));
            Assert.True(SkillRequests.IsNote(SkillRequests.HostIgnoredText));
        }

        // ---------------------------------------------------------------- perk picks

        private static readonly SkillSpendRequest PickNomadic = SkillSpendRequest.Perk("Player_1", "RidingNomadicTraditions");

        /// <summary>Everything the server checks for a perk pick is fine.</summary>
        private static SkillRequestFacts PerkGood()
        {
            var facts = AllGood;
            facts.CanPickPerks = true;
            facts.PerkKnown = true;
            facts.PerkCheck = PerkPickProblem.None;
            return facts;
        }

        /// <summary>Two tiers of a made-up skill: 25 (A or B), 50 (C or D).</summary>
        private static IReadOnlyList<PerkTier> Tiers() => SkillTree.BuildTiers(new[]
        {
            new PerkInfo("A", 25, "B"), new PerkInfo("B", 25, "A"), new PerkInfo("C", 50, "D"), new PerkInfo("D", 50, "C")
        });

        [Fact]
        public void Perk_tags_are_short_and_round_trip()
        {
            var tag = SkillRequests.FormatTag(PickNomadic);
            Assert.Equal("[sns:skill:Player_1:+RidingNomadicTraditions]", tag);
            Assert.True(SkillRequests.MightContainRequest(tag));
            Assert.True(SkillRequests.TryParse(tag, out var parsed));
            Assert.True(parsed.IsPerk);
            Assert.False(parsed.IsAuto);
            Assert.Equal("Player_1", parsed.HeroId);
            Assert.Equal("RidingNomadicTraditions", parsed.PerkId);
            Assert.Equal(SkillRequests.PerkSkill, parsed.SkillId);
            Assert.Equal(0, parsed.Levels);
        }

        [Fact]
        public void The_longest_perk_tag_fits_coops_chat_limit()
        {
            var id = new string('a', SkillRequests.MaxIdLength);
            var tag = SkillRequests.FormatTag(SkillSpendRequest.Perk(id, id));
            Assert.NotNull(tag);
            Assert.True(tag.Length <= RightsChat.ClientMessageLength, tag.Length + " characters");
            Assert.True(SkillRequests.TryParse(tag, out var parsed));
            Assert.Equal(id, parsed.PerkId);
        }

        [Theory]
        [InlineData("[sns:skill:Player_1:+]")]
        [InlineData("[sns:skill:Player_1:++Perk]")]
        [InlineData("[sns:skill:Player_1:+Perk:0]")]
        [InlineData("[sns:skill:Player_1:+Perk:05]")]
        [InlineData("[sns:skill:Player_1:+Perk:-5]")]
        [InlineData("[sns:skill:Player_1:+Perk:+5]")]
        [InlineData("[sns:skill:Player_1:+Perk:5.0]")]
        [InlineData("[sns:skill:Player_1:+Perk:1000000000000]")]
        [InlineData("[sns:skill:Player_1:+Perk:]")]
        [InlineData("[sns:skill:Player_1:+Perk:5:5]")]
        [InlineData("[sns:skill:Player_1:++Perk:5]")]
        [InlineData("[sns:skill:Player_1:+:5]")]
        [InlineData("[sns:skill:*:+Perk:5]")]
        [InlineData("[sns:skill:Player_1:+Per k]")]
        [InlineData("[sns:skill:Player_1:+*]")]
        [InlineData("[sns:skill:Player_1:Perk+]")]
        [InlineData("[sns:skill:Player_1: +Perk]")]
        [InlineData("[sns:skill:*:+Perk]")]
        [InlineData("[sns:skill:+Perk]")]
        [InlineData("[sns:skill:Player_1:+Perk] thanks")]
        public void Malformed_perk_tags_are_rejected(string message)
        {
            Assert.False(SkillRequests.TryParse(message, out _));
        }

        [Fact]
        public void Odd_perk_requests_cannot_be_formatted()
        {
            Assert.Null(SkillRequests.FormatTag(SkillSpendRequest.Perk("Player_1", null)));
            Assert.Null(SkillRequests.FormatTag(SkillSpendRequest.Perk("Player_1", "Per k")));
            Assert.Null(SkillRequests.FormatTag(SkillSpendRequest.Perk("Player 1", "Perk")));
            var withLevels = SkillSpendRequest.Perk("Player_1", "Perk");
            withLevels.Levels = 2;
            Assert.False(SkillRequests.IsValid(withLevels));
            var raiseWithPerk = SkillSpendRequest.Raise("Player_1", "Riding", 2);
            raiseWithPerk.PerkId = "Perk";
            Assert.False(SkillRequests.IsValid(raiseWithPerk));
            Assert.True(SkillRequests.IsValid(PickNomadic));
        }

        [Fact]
        public void Perk_tags_never_parse_as_rights_tags()
        {
            var tag = SkillRequests.FormatTag(PickNomadic);
            Assert.False(RightsChat.TryParse(tag, out _, out _));
            Assert.False(RightsChat.TryParse("Some words. " + tag, out _, out _));
        }

        [Fact]
        public void A_good_perk_pick_passes_without_pool_facts()
        {
            var facts = PerkGood();
            facts.PoolOn = false; // perks are picked in the tree whether or not the pool is on
            facts.CanSpend = false;
            facts.HeroPooled = false;
            facts.SkillKnown = false;
            facts.Affordable = false;
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(PickNomadic, facts));
        }

        [Fact]
        public void Perk_picks_check_requests_then_authority_then_hero_then_perk()
        {
            var facts = PerkGood();
            facts.RequestsOn = false;
            facts.CanPickPerks = false;
            facts.HeroFound = false;
            facts.PerkKnown = false;
            Assert.Equal(SkillRequestProblem.RequestsOff, SkillRequests.Check(PickNomadic, facts));
            facts.RequestsOn = true;
            Assert.Equal(SkillRequestProblem.CannotSpend, SkillRequests.Check(PickNomadic, facts));
            facts.CanPickPerks = true;
            Assert.Equal(SkillRequestProblem.UnknownHero, SkillRequests.Check(PickNomadic, facts));
            facts.HeroFound = true;
            Assert.Equal(SkillRequestProblem.UnknownPerk, SkillRequests.Check(PickNomadic, facts));
        }

        [Fact]
        public void Perk_picks_follow_the_same_ownership_rules()
        {
            var facts = PerkGood();
            facts.SenderPlaysHero = false;
            facts.HeroIsOtherPlayer = false;
            facts.SenderLeadsHeroClan = true;
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(SkillSpendRequest.Perk("companion_1", "Perk"), facts));
            facts.SenderLeadsHeroClan = false;
            Assert.Equal(SkillRequestProblem.NotYours, SkillRequests.Check(SkillSpendRequest.Perk("lord_1_1", "Perk"), facts));
            facts.SenderLeadsHeroClan = true;
            facts.HeroIsOtherPlayer = true;
            Assert.Equal(SkillRequestProblem.NotYours, SkillRequests.Check(SkillSpendRequest.Perk("Player_2", "Perk"), facts));
        }

        [Theory]
        [InlineData(PerkPickProblem.AlreadyPicked, SkillRequestProblem.PerkAlreadyPicked)]
        [InlineData(PerkPickProblem.OtherChosen, SkillRequestProblem.PerkOtherChosen)]
        [InlineData(PerkPickProblem.SkillTooLow, SkillRequestProblem.PerkSkillTooLow)]
        [InlineData(PerkPickProblem.EarlierTierFirst, SkillRequestProblem.PerkEarlierTierFirst)]
        [InlineData(PerkPickProblem.UnknownPerk, SkillRequestProblem.UnknownPerk)]
        public void The_trees_verdict_becomes_the_answer(PerkPickProblem verdict, SkillRequestProblem expected)
        {
            var facts = PerkGood();
            facts.PerkCheck = verdict;
            Assert.Equal(expected, SkillRequests.Check(PickNomadic, facts));
        }

        [Fact]
        public void Perk_facts_come_from_the_tree()
        {
            var picked = new HashSet<string>();
            var request = SkillSpendRequest.Perk("Player_1", "C");
            var facts = SkillRequests.WithPerkFacts(PerkGood(), request, Tiers(), 60, picked.Contains);
            Assert.True(facts.PerkKnown);
            Assert.Equal(PerkPickProblem.EarlierTierFirst, facts.PerkCheck); // tier 25 has no pick yet

            picked.Add("B");
            facts = SkillRequests.WithPerkFacts(PerkGood(), request, Tiers(), 60, picked.Contains);
            Assert.Equal(PerkPickProblem.None, facts.PerkCheck);
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(request, facts));

            facts = SkillRequests.WithPerkFacts(PerkGood(), request, Tiers(), 49, picked.Contains);
            Assert.Equal(SkillRequestProblem.PerkSkillTooLow, SkillRequests.Check(request, facts));

            facts = SkillRequests.WithPerkFacts(PerkGood(), SkillSpendRequest.Perk("Player_1", "A"), Tiers(), 60, picked.Contains);
            Assert.Equal(SkillRequestProblem.PerkOtherChosen, SkillRequests.Check(SkillSpendRequest.Perk("Player_1", "A"), facts));

            facts = SkillRequests.WithPerkFacts(PerkGood(), SkillSpendRequest.Perk("Player_1", "Z"), Tiers(), 60, picked.Contains);
            Assert.False(facts.PerkKnown);
            Assert.Equal(SkillRequestProblem.UnknownPerk, SkillRequests.Check(SkillSpendRequest.Perk("Player_1", "Z"), facts));
        }

        [Fact]
        public void Perk_facts_never_keep_stale_answers()
        {
            var facts = SkillRequests.WithPerkFacts(PerkGood(), PickNomadic, null, 60, _ => false);
            Assert.False(facts.PerkKnown);
            Assert.Equal(PerkPickProblem.UnknownPerk, facts.PerkCheck);
            facts = SkillRequests.WithPerkFacts(PerkGood(), RidingPlusOne, Tiers(), 60, _ => false);
            Assert.False(facts.PerkKnown);
            Assert.True(facts.HeroFound); // the other facts are left alone
        }

        [Fact]
        public void Pool_facts_ignore_perk_picks()
        {
            var slots = new[] { Slot("Riding", 20, 1e9) };
            var facts = SkillRequests.WithPoolFacts(PerkGood(), PickNomadic, slots, Req, Max, AutoInvestMode.EarningSkill);
            Assert.False(facts.SkillKnown);
            Assert.False(facts.Affordable);
            Assert.True(facts.PerkKnown);
        }

        [Fact]
        public void Perk_notes_name_the_hero_and_perk()
        {
            Assert.Equal("Skill tree: Rolf took Nomadic Traditions.", SkillRequests.PerkPickedText("Rolf", "Nomadic Traditions"));
            Assert.Equal("Skill tree: Rolf already has Nomadic Traditions.",
                SkillRequests.ProblemText(SkillRequestProblem.PerkAlreadyPicked, "Rolf", "Nomadic Traditions"));
            Assert.Equal("Skill tree: that character's skill is still too low for that perk.",
                SkillRequests.ProblemText(SkillRequestProblem.PerkSkillTooLow));
            Assert.True(SkillRequests.IsNote(SkillRequests.PerkPickedText("Rolf", "Nomadic Traditions")));
        }

        // ---------------------------------------------------------------- second perks of a tier

        private static readonly SkillSpendRequest SecondB = SkillSpendRequest.SecondPerk("Player_1", "B", 635);

        /// <summary>Everything the server checks for a second perk is fine.</summary>
        private static SkillRequestFacts SecondGood()
        {
            var facts = PerkGood();
            facts.SecondPerksOn = true;
            facts.SecondCost = 635;
            facts.SecondAffordable = true;
            return facts;
        }

        [Fact]
        public void Second_perk_tags_carry_the_price_and_round_trip()
        {
            var tag = SkillRequests.FormatTag(SecondB);
            Assert.Equal("[sns:skill:Player_1:+B:635]", tag);
            Assert.True(SkillRequests.TryParse(tag, out var parsed));
            Assert.True(parsed.IsPerk);
            Assert.True(parsed.IsSecondPerk);
            Assert.Equal("B", parsed.PerkId);
            Assert.Equal(635, parsed.Cost);
            Assert.Equal(0, parsed.Levels);
            Assert.False(SkillRequests.TryParse(SkillRequests.FormatTag(PickNomadic), out var plain) && plain.IsSecondPerk);
            Assert.False(RightsChat.TryParse(tag, out _, out _));
        }

        [Fact]
        public void The_largest_price_and_longest_ids_fit_coops_chat_limit()
        {
            var id = new string('a', SkillRequests.MaxIdLength);
            var tag = SkillRequests.FormatTag(SkillSpendRequest.SecondPerk(id, id, SkillRequests.MaxPerkCost));
            Assert.NotNull(tag);
            Assert.True(tag.Length <= RightsChat.ClientMessageLength, tag.Length + " characters");
            Assert.True(SkillRequests.TryParse(tag, out var parsed));
            Assert.Equal(SkillRequests.MaxPerkCost, parsed.Cost);
        }

        [Fact]
        public void Prices_out_of_range_cannot_be_formatted()
        {
            Assert.Null(SkillRequests.FormatTag(SkillSpendRequest.SecondPerk("Player_1", "B", SkillRequests.MaxPerkCost + 1)));
            Assert.Null(SkillRequests.FormatTag(SkillSpendRequest.SecondPerk("Player_1", "B", -1)));
            Assert.Equal("[sns:skill:Player_1:+B]", SkillRequests.FormatTag(SkillSpendRequest.SecondPerk("Player_1", "B", 0)));
            var raiseWithCost = SkillSpendRequest.Raise("Player_1", "Riding", 2);
            raiseWithCost.Cost = 5;
            Assert.False(SkillRequests.IsValid(raiseWithCost));
            var autoWithCost = SkillSpendRequest.Auto("Player_1");
            autoWithCost.Cost = 5;
            Assert.False(SkillRequests.IsValid(autoWithCost));
        }

        [Fact]
        public void A_good_second_perk_passes()
        {
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(SecondB, SecondGood()));
        }

        [Fact]
        public void Second_perks_need_the_setting_the_pool_and_a_working_host()
        {
            var facts = SecondGood();
            facts.SecondPerksOn = false;
            Assert.Equal(SkillRequestProblem.SecondPerkOff, SkillRequests.Check(SecondB, facts));
            facts = SecondGood();
            facts.PoolOn = false;
            Assert.Equal(SkillRequestProblem.SecondPerkOff, SkillRequests.Check(SecondB, facts));
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(PickNomadic, facts)); // free picks don't need the pool
            facts = SecondGood();
            facts.CanSpend = false;
            Assert.Equal(SkillRequestProblem.CannotSpend, SkillRequests.Check(SecondB, facts));
            facts = SecondGood();
            facts.RequestsOn = false;
            facts.SecondPerksOn = false;
            Assert.Equal(SkillRequestProblem.RequestsOff, SkillRequests.Check(SecondB, facts));
        }

        [Fact]
        public void Second_perks_check_ownership_then_pool_then_perk_then_price()
        {
            var facts = SecondGood();
            facts.SenderPlaysHero = false;
            facts.SenderLeadsHeroClan = false;
            facts.HeroPooled = false;
            facts.PerkKnown = false;
            facts.SecondCost = 900;
            facts.SecondAffordable = false;
            Assert.Equal(SkillRequestProblem.NotYours, SkillRequests.Check(SecondB, facts));
            facts.SenderLeadsHeroClan = true;
            Assert.Equal(SkillRequestProblem.NotPooled, SkillRequests.Check(SecondB, facts));
            facts.HeroPooled = true;
            Assert.Equal(SkillRequestProblem.UnknownPerk, SkillRequests.Check(SecondB, facts));
            facts.PerkKnown = true;
            Assert.Equal(SkillRequestProblem.SecondPerkPriceChanged, SkillRequests.Check(SecondB, facts));
            facts.SecondCost = 600; // cheaper than offered: fine, the host charges its own price
            Assert.Equal(SkillRequestProblem.SecondPerkNotEnoughXp, SkillRequests.Check(SecondB, facts));
            facts.SecondAffordable = true;
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(SecondB, facts));
            facts.SecondCost = 0;
            Assert.Equal(SkillRequestProblem.SecondPerkPriceChanged, SkillRequests.Check(SecondB, facts));
        }

        [Theory]
        [InlineData(PerkPickProblem.AlreadyPicked, SkillRequestProblem.PerkAlreadyPicked)]
        [InlineData(PerkPickProblem.FirstPerkMissing, SkillRequestProblem.SecondPerkNeedsFirst)]
        [InlineData(PerkPickProblem.SkillTooLow, SkillRequestProblem.PerkSkillTooLow)]
        [InlineData(PerkPickProblem.UnknownPerk, SkillRequestProblem.UnknownPerk)]
        public void The_trees_second_pick_verdict_becomes_the_answer(PerkPickProblem verdict, SkillRequestProblem expected)
        {
            var facts = SecondGood();
            facts.PerkCheck = verdict;
            Assert.Equal(expected, SkillRequests.Check(SecondB, facts));
        }

        [Fact]
        public void Second_perk_facts_come_from_the_tree_and_the_pool()
        {
            var picked = new HashSet<string>();
            var facts = SkillRequests.WithPerkFacts(SecondGood(), SecondB, Tiers(), 30, picked.Contains);
            Assert.Equal(PerkPickProblem.FirstPerkMissing, facts.PerkCheck);
            picked.Add("A");
            facts = SkillRequests.WithPerkFacts(SecondGood(), SecondB, Tiers(), 30, picked.Contains);
            Assert.Equal(PerkPickProblem.None, facts.PerkCheck);

            var slots = new[] { Slot("Riding", 30, 400), Slot("Trade", 10, 235) };
            facts = SkillRequests.WithSecondPerkPrice(facts, SecondB, Tiers(), slots, Req, 10);
            Assert.Equal(635, facts.SecondCost); // 10% of the 6,350 XP to level 25
            Assert.True(facts.SecondAffordable);
            Assert.Equal(SkillRequestProblem.None, SkillRequests.Check(SecondB, facts));

            slots[1] = Slot("Trade", 10, 234);
            facts = SkillRequests.WithSecondPerkPrice(facts, SecondB, Tiers(), slots, Req, 10);
            Assert.False(facts.SecondAffordable);
            Assert.Equal(SkillRequestProblem.SecondPerkNotEnoughXp, SkillRequests.Check(SecondB, facts));

            facts = SkillRequests.WithSecondPerkPrice(facts, SecondB, Tiers(), slots, Req, 20);
            Assert.Equal(1270, facts.SecondCost);
            Assert.Equal(SkillRequestProblem.SecondPerkPriceChanged, SkillRequests.Check(SecondB, facts));
        }

        [Fact]
        public void Second_perk_price_facts_never_keep_stale_answers()
        {
            var facts = SkillRequests.WithSecondPerkPrice(SecondGood(), SecondB, null, new[] { Slot("Riding", 30, 1e6) }, Req, 10);
            Assert.Equal(0, facts.SecondCost);
            Assert.False(facts.SecondAffordable);
            facts = SkillRequests.WithSecondPerkPrice(SecondGood(), PickNomadic, Tiers(), new[] { Slot("Riding", 30, 1e6) }, Req, 10);
            Assert.Equal(0, facts.SecondCost);
            facts = SkillRequests.WithSecondPerkPrice(SecondGood(), SkillSpendRequest.SecondPerk("Player_1", "Z", 5), Tiers(),
                new[] { Slot("Riding", 30, 1e6) }, Req, 10);
            Assert.Equal(0, facts.SecondCost);
            Assert.False(facts.SecondAffordable);
        }

        [Fact]
        public void Second_perk_notes_name_the_hero_perk_and_price()
        {
            Assert.Equal("Skill tree: Rolf also took Nomadic Traditions (6,350 XP from the pool).",
                SkillRequests.SecondPerkPickedText("Rolf", "Nomadic Traditions", 6350));
            Assert.Equal("Skill tree: Rolf must take the other perk of the pair to Nomadic Traditions first.",
                SkillRequests.ProblemText(SkillRequestProblem.SecondPerkNeedsFirst, "Rolf", "Nomadic Traditions"));
            Assert.Equal("Skill tree: Rolf's pool can't pay for Nomadic Traditions yet.",
                SkillRequests.ProblemText(SkillRequestProblem.SecondPerkNotEnoughXp, "Rolf", "Nomadic Traditions"));
            Assert.Equal("635 XP", SkillRequests.Xp(635));
            Assert.Equal("385,110 XP", SkillRequests.Xp(385110));
        }
    }
}
