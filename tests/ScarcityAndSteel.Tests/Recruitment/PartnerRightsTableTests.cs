using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class PartnerRightsTableTests
    {
        private const string Owner = "lord_player_a";
        private const string Requester = "Created_17";
        private const string Town = "town_V1";
        private const string Village = "village_V1_2";
        private const string All = PartnerRightsTable.AllFiefs;

        [Fact]
        public void Unanswered_means_none()
        {
            var table = new PartnerRightsTable();
            Assert.Equal(PartnerDecision.None, table.Get(Owner, Requester, Town));
            Assert.False(table.HasAny(Owner, Requester));
            Assert.Equal(0, table.Count);
        }

        [Fact]
        public void A_fief_answer_beats_the_all_fiefs_answer()
        {
            var table = new PartnerRightsTable();
            Assert.True(table.Set(Owner, Requester, All, PartnerDecision.Granted, 10));
            Assert.True(table.Set(Owner, Requester, Village, PartnerDecision.Refused, 11));

            Assert.Equal(PartnerDecision.Refused, table.Get(Owner, Requester, Village));
            Assert.Equal(PartnerDecision.Granted, table.Get(Owner, Requester, Town));
            Assert.True(table.TryGetEffective(Owner, Requester, Village, out var entry));
            Assert.Equal(11, entry.Day);
            Assert.False(entry.IsAllFiefs);
        }

        [Fact]
        public void A_later_all_fiefs_answer_replaces_earlier_fief_answers()
        {
            var table = new PartnerRightsTable();
            table.Set(Owner, Requester, Village, PartnerDecision.Refused, 1);
            table.Set(Owner, Requester, Town, PartnerDecision.Granted, 2);
            table.Set(Owner, Requester, All, PartnerDecision.Granted, 3);

            Assert.Equal(1, table.Count);
            Assert.Equal(PartnerDecision.Granted, table.Get(Owner, Requester, Village));
            Assert.False(table.TryGetExact(Owner, Requester, Village, out _));
            Assert.True(table.TryGetExact(Owner, Requester, All, out var all));
            Assert.True(all.IsAllFiefs);
        }

        [Fact]
        public void Withdrawing_falls_back_step_by_step()
        {
            var table = new PartnerRightsTable();
            table.Set(Owner, Requester, All, PartnerDecision.Refused, 1);
            table.Set(Owner, Requester, Town, PartnerDecision.Granted, 2);

            // Withdrawing the fief answer leaves the all-fiefs answer in force there.
            Assert.True(table.Set(Owner, Requester, Town, PartnerDecision.None, 3));
            Assert.Equal(PartnerDecision.Refused, table.Get(Owner, Requester, Town));

            // Withdrawing for all fiefs clears every answer to this player: the policy decides again.
            table.Set(Owner, Requester, Village, PartnerDecision.Granted, 4);
            Assert.True(table.Set(Owner, Requester, All, PartnerDecision.None, 5));
            Assert.Equal(PartnerDecision.None, table.Get(Owner, Requester, Town));
            Assert.Equal(PartnerDecision.None, table.Get(Owner, Requester, Village));
            Assert.False(table.HasAny(Owner, Requester));
        }

        [Fact]
        public void Answers_are_per_owner_and_per_requester()
        {
            var table = new PartnerRightsTable();
            table.Set(Owner, Requester, All, PartnerDecision.Granted, 1);
            Assert.Equal(PartnerDecision.None, table.Get("other_owner", Requester, Town));
            Assert.Equal(PartnerDecision.None, table.Get(Owner, "someone_else", Town));
            Assert.True(table.HasAny(Owner, Requester));
            Assert.False(table.HasAny(Requester, Owner));
        }

        [Fact]
        public void Unusable_ids_change_nothing()
        {
            var table = new PartnerRightsTable();
            Assert.False(table.Set(null, Requester, Town, PartnerDecision.Granted, 1));
            Assert.False(table.Set(Owner, "", Town, PartnerDecision.Granted, 1));
            Assert.False(table.Set(Owner, Requester, "bad\nid", PartnerDecision.Granted, 1));
            Assert.False(table.Set(Owner, Owner, Town, PartnerDecision.Granted, 1));
            Assert.False(table.Set(Owner, Requester, Town, (PartnerDecision)7, 1));
            Assert.False(table.Set(Owner, Requester, new string('x', 201), PartnerDecision.Granted, 1));
            Assert.Equal(0, table.Count);
            Assert.Equal(PartnerDecision.None, table.Get(null, Requester, Town));
            Assert.Equal(PartnerDecision.None, table.Get(Owner, Requester, null));
        }

        [Fact]
        public void Negative_days_are_stored_as_zero()
        {
            var table = new PartnerRightsTable();
            table.Set(Owner, Requester, Town, PartnerDecision.Granted, -5);
            Assert.True(table.TryGetExact(Owner, Requester, Town, out var entry));
            Assert.Equal(0, entry.Day);
        }

        [Fact]
        public void Serialisation_round_trips_and_is_stable()
        {
            var table = new PartnerRightsTable();
            table.Set("b|owner;%*", Requester, "town|x;y%z*", PartnerDecision.Granted, 120);
            table.Set(Owner, Requester, All, PartnerDecision.Refused, 7);
            table.Set(Owner, "z_req", Village, PartnerDecision.Granted, 0);

            var text = table.Serialize();
            Assert.StartsWith("v1;", text);
            var parsed = PartnerRightsTable.Parse(text, out var problem);
            Assert.Null(problem);
            Assert.Equal(3, parsed.Count);
            Assert.Equal(text, parsed.Serialize());
            Assert.Equal(PartnerDecision.Granted, parsed.Get("b|owner;%*", Requester, "town|x;y%z*"));
            Assert.Equal(PartnerDecision.Refused, parsed.Get(Owner, Requester, Town));
            Assert.Equal(PartnerDecision.Granted, parsed.Get(Owner, "z_req", Village));

            // Same content, different insertion order: same text.
            var other = new PartnerRightsTable();
            other.Set(Owner, "z_req", Village, PartnerDecision.Granted, 0);
            other.Set(Owner, Requester, All, PartnerDecision.Refused, 7);
            other.Set("b|owner;%*", Requester, "town|x;y%z*", PartnerDecision.Granted, 120);
            Assert.Equal(text, other.Serialize());
        }

        [Fact]
        public void An_escaped_star_is_a_settlement_not_all_fiefs()
        {
            var table = new PartnerRightsTable();
            table.Set(Owner, Requester, "*x", PartnerDecision.Refused, 1);
            var parsed = PartnerRightsTable.Parse(table.Serialize(), out _);
            Assert.Equal(PartnerDecision.Refused, parsed.Get(Owner, Requester, "*x"));
            Assert.Equal(PartnerDecision.None, parsed.Get(Owner, Requester, Town));
        }

        [Fact]
        public void Empty_or_missing_save_text_gives_an_empty_table()
        {
            Assert.Equal(0, PartnerRightsTable.Parse(null, out var a).Count);
            Assert.Null(a);
            Assert.Equal(0, PartnerRightsTable.Parse("   ", out var b).Count);
            Assert.Null(b);
            Assert.Equal(0, PartnerRightsTable.Parse(new PartnerRightsTable().Serialize(), out var c).Count);
            Assert.Null(c);
        }

        [Fact]
        public void Unknown_format_and_bad_entries_are_reported()
        {
            var unknown = PartnerRightsTable.Parse("v9;a|b|c|G|1", out var problem);
            Assert.Equal(0, unknown.Count);
            Assert.Contains("unknown format", problem);

            var mixed = PartnerRightsTable.Parse(
                "v1;a|b|town_1|G|3;a|b|town_2|X|3;a|a|town_3|G|1;a|b|town_4|R|-1;a|b|%zz|G|1;broken;a|b|*|R|9", out problem);
            Assert.Equal(2, mixed.Count);
            Assert.Equal("5 unreadable entries skipped", problem);
            Assert.Equal(PartnerDecision.Granted, mixed.Get("a", "b", "town_1"));
            Assert.Equal(PartnerDecision.Refused, mixed.Get("a", "b", "town_9"));
        }

        [Fact]
        public void ReplaceWith_copies_entries()
        {
            var source = new PartnerRightsTable();
            source.Set(Owner, Requester, Town, PartnerDecision.Granted, 1);
            var target = new PartnerRightsTable();
            target.Set("x", "y", Village, PartnerDecision.Refused, 1);

            target.ReplaceWith(source);
            Assert.Equal(1, target.Count);
            Assert.Equal(PartnerDecision.Granted, target.Get(Owner, Requester, Town));
            Assert.Equal(PartnerDecision.None, target.Get("x", "y", Village));

            // A copy: later changes to the source don't leak.
            source.Clear();
            Assert.Equal(1, target.Count);
            target.ReplaceWith(null);
            Assert.Equal(0, target.Count);
        }
    }
}
