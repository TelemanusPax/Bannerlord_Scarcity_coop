using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    /// <summary>Middle-earth: whom a player allows to recruit in all their fiefs (DECISIONS ME18).</summary>
    public class RecruitAllowTableTests
    {
        private const string Mine = "player_faction";
        private const string Partner = "clan_partner";

        [Fact]
        public void A_realm_covers_its_clans_and_a_clan_its_lords()
        {
            var table = new RecruitAllowTable();
            Assert.False(table.Allows(Mine, "lord_1", "clan_a", "gondor"));
            Assert.True(table.Set(Mine, AllowKind.Realm, "gondor", true));
            Assert.True(table.Allows(Mine, "lord_1", "clan_a", "gondor"));
            Assert.False(table.Allows(Mine, "lord_2", "clan_b", "rohan"));
            Assert.True(table.Set(Mine, AllowKind.Clan, "clan_b", true));
            Assert.True(table.Allows(Mine, "lord_2", "clan_b", "rohan"));
            Assert.True(table.Set(Mine, AllowKind.Lord, "lord_3", true));
            Assert.True(table.Allows(Mine, "lord_3", null, null));
            Assert.False(table.Allows(Partner, "lord_3", null, null)); // each owner has their own list
        }

        [Fact]
        public void Denying_takes_one_entry_away()
        {
            var table = new RecruitAllowTable();
            table.Set(Mine, AllowKind.Realm, "gondor", true);
            table.Set(Mine, AllowKind.Lord, "lord_1", true);
            Assert.True(table.Set(Mine, AllowKind.Realm, "gondor", false));
            Assert.False(table.Allows(Mine, "lord_2", "clan_a", "gondor"));
            Assert.True(table.Allows(Mine, "lord_1", "clan_a", "gondor"));
            Assert.Single(table.Entries(Mine));
            table.Set(Mine, AllowKind.Lord, "lord_1", false);
            Assert.True(table.IsEmpty);
        }

        [Fact]
        public void The_text_round_trips_sorted_and_escaped()
        {
            var table = new RecruitAllowTable();
            table.Set(Mine, AllowKind.Lord, "odd|id;*%", true);
            table.Set(Mine, AllowKind.Realm, "gondor", true);
            table.Set(Partner, AllowKind.Clan, "clan_b", true);
            var text = table.Serialize();
            Assert.StartsWith("v1;", text);
            var read = RecruitAllowTable.Parse(text, out var problem);
            Assert.Null(problem);
            Assert.Equal(text, read.Serialize());
            Assert.True(read.Allows(Mine, "odd|id;*%", null, null));
            Assert.Equal("K,H", KindsOf(read));
            Assert.Equal("v1;clan_partner|C|clan_b", table.Serialize(Partner));
        }

        private static string KindsOf(RecruitAllowTable table)
        {
            var kinds = new System.Collections.Generic.List<string>();
            foreach (var entry in table.Entries(Mine)) kinds.Add(entry.Key == AllowKind.Realm ? "K" : entry.Key == AllowKind.Clan ? "C" : "H");
            return string.Join(",", kinds);
        }

        [Fact]
        public void Bad_text_and_bad_ids_change_nothing()
        {
            Assert.True(RecruitAllowTable.Parse(null, out var none).IsEmpty);
            Assert.Null(none);
            Assert.True(RecruitAllowTable.Parse("v9;x|K|y", out var unknown).IsEmpty);
            Assert.NotNull(unknown);
            var read = RecruitAllowTable.Parse("v1;a|K|gondor;broken;a|Z|x", out var skipped);
            Assert.Equal(1, read.Count);
            Assert.Contains("2 unreadable entries", skipped);
            var table = new RecruitAllowTable();
            Assert.False(table.Set("", AllowKind.Lord, "x", true));
            Assert.False(table.Set(Mine, AllowKind.Lord, "bad\nid", true));
            Assert.True(table.IsEmpty);
        }

        [Fact]
        public void A_players_game_takes_one_owners_list_from_the_host()
        {
            var host = new RecruitAllowTable();
            host.Set(Partner, AllowKind.Realm, "rohan", true);
            var mine = new RecruitAllowTable();
            mine.Set(Mine, AllowKind.Lord, "lord_1", true);
            Assert.True(mine.ReplaceOwner(Partner, RecruitAllowTable.Parse(host.Serialize(Partner), out _)));
            Assert.False(mine.ReplaceOwner(Partner, host)); // nothing new
            Assert.True(mine.Allows(Partner, null, null, "rohan"));
            Assert.True(mine.Allows(Mine, "lord_1", null, null));
        }

        [Fact]
        public void A_requests_key_names_its_kind_and_id()
        {
            Assert.Equal("C|clan_b", RecruitAllowTable.Key(AllowKind.Clan, "clan_b"));
            Assert.True(RecruitAllowTable.TryParseKey("K|gondor", out var kind, out var id));
            Assert.Equal(AllowKind.Realm, kind);
            Assert.Equal("gondor", id);
            Assert.False(RecruitAllowTable.TryParseKey("X|gondor", out _, out _));
            Assert.False(RecruitAllowTable.TryParseKey("K|", out _, out _));
        }

        [Fact]
        public void A_players_fiefs_are_closed_until_they_open_them_in_Middle_earth()
        {
            const string town = "town_ES2";
            const string village = "village_ES2_1";
            var table = new FiefRecruitingTable();
            Assert.True(table.IsClosed(Mine, town, defaultClosed: true));
            Assert.True(table.IsClosedByDefault(Mine, defaultClosed: true));
            Assert.False(table.IsClosed(Mine, town)); // Calradia: open
            Assert.True(table.Set(Mine, village, false, defaultClosed: true));
            Assert.False(table.IsClosed(Mine, village, defaultClosed: true));
            Assert.True(table.IsClosed(Mine, town, defaultClosed: true));
            Assert.Equal(FiefAccessState.Mixed, table.StateOf(Mine, new[] { town, village }, defaultClosed: true));
            Assert.True(table.Set(Mine, FiefRecruitingTable.AllFiefs, false, defaultClosed: true));
            Assert.False(table.IsClosed(Mine, town, defaultClosed: true));
            Assert.False(table.IsClosed(Mine, "town_won_later", defaultClosed: true));
            Assert.True(table.Set(Mine, FiefRecruitingTable.AllFiefs, true, defaultClosed: true));
            Assert.True(table.IsEmpty); // closed is what holds without an entry
        }
    }
}
