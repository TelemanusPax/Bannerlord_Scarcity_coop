using System.Threading.Tasks;
using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class FiefRecruitingTableTests
    {
        private const string Mine = "player_faction";
        private const string Other = "clan_battania_2";
        private const string Town = "town_B1";
        private const string Village = "castle_village_V3_1";
        private const string SecondVillage = "castle_village_V3_2";
        private const string All = FiefRecruitingTable.AllFiefs;

        [Fact]
        public void Fiefs_are_open_until_their_clan_closes_them()
        {
            var table = new FiefRecruitingTable();
            Assert.True(table.IsEmpty);
            Assert.False(table.IsClosed(Mine, Town));
            Assert.False(table.IsClosed(null, Town));
            Assert.False(table.IsClosed(Mine, null));
            Assert.False(table.IsClosedByDefault(Mine));
            Assert.Equal(FiefAccessState.Open, table.StateOf(Mine, new[] { Town, Village }));
        }

        [Fact]
        public void Closing_all_fiefs_holds_for_that_clan_only_and_for_fiefs_won_later()
        {
            var table = new FiefRecruitingTable();
            Assert.True(table.Set(Mine, All, true));
            Assert.True(table.IsClosed(Mine, Town));
            Assert.True(table.IsClosed(Mine, "town_taken_next_year"));
            Assert.True(table.IsClosedByDefault(Mine));
            Assert.False(table.IsClosed(Other, Town)); // the same town once it belongs to somebody else
            Assert.Equal(FiefAccessState.Closed, table.StateOf(Mine, new[] { Town, Village }));
        }

        [Fact]
        public void A_fiefs_own_choice_beats_the_clan_wide_one()
        {
            var table = new FiefRecruitingTable();
            table.Set(Mine, All, true);
            table.Set(Mine, Village, false);
            Assert.False(table.IsClosed(Mine, Village));
            Assert.True(table.IsClosed(Mine, Town));
            Assert.Equal(FiefAccessState.Mixed, table.StateOf(Mine, new[] { Town, Village }));
            Assert.Equal(FiefAccessState.Open, table.StateOf(Mine, new[] { Village }));
        }

        [Fact]
        public void A_later_clan_wide_choice_replaces_the_choices_for_single_fiefs()
        {
            var table = new FiefRecruitingTable();
            table.Set(Mine, Village, true);
            table.Set(Mine, SecondVillage, true);
            Assert.Equal(2, table.Count);

            table.Set(Mine, All, false);
            Assert.True(table.IsEmpty);
            Assert.False(table.IsClosed(Mine, Village));

            table.Set(Mine, All, true);
            table.Set(Mine, Village, false);
            table.Set(Mine, All, true);
            Assert.Equal(1, table.Count);
            Assert.True(table.IsClosed(Mine, Village));
        }

        [Fact]
        public void Choosing_what_applies_anyway_keeps_no_entry()
        {
            var table = new FiefRecruitingTable();
            table.Set(Mine, Village, true);
            table.Set(Mine, Village, false);
            Assert.True(table.IsEmpty);

            table.Set(Mine, All, true);
            table.Set(Mine, Village, true);
            Assert.Equal(1, table.Count);
        }

        [Theory]
        [InlineData(null, Village)]
        [InlineData("", Village)]
        [InlineData(Mine, null)]
        [InlineData(Mine, "")]
        [InlineData(Mine, "with\nnewline")]
        public void Unusable_ids_change_nothing(string clan, string settlement)
        {
            var table = new FiefRecruitingTable();
            Assert.False(table.Set(clan, settlement, true));
            Assert.True(table.IsEmpty);
        }

        [Fact]
        public void The_saved_text_brings_everything_back()
        {
            var table = new FiefRecruitingTable();
            table.Set(Mine, All, true);
            table.Set(Mine, Village, false);
            table.Set(Other, Town, true);
            table.Set("odd|id;with%signs*", "fief|x;y", true);

            var text = table.Serialize();
            var loaded = FiefRecruitingTable.Parse(text, out var problem);
            Assert.Null(problem);
            Assert.Equal(text, loaded.Serialize());
            Assert.Equal(4, loaded.Count);
            Assert.True(loaded.IsClosed(Mine, Town));
            Assert.False(loaded.IsClosed(Mine, Village));
            Assert.True(loaded.IsClosed(Other, Town));
            Assert.True(loaded.IsClosed("odd|id;with%signs*", "fief|x;y"));
        }

        [Fact]
        public void The_saved_text_is_stable()
        {
            var table = new FiefRecruitingTable();
            table.Set(Mine, SecondVillage, true);
            table.Set(Mine, Village, true);
            table.Set(Other, All, true);
            Assert.Equal("v1;clan_battania_2|*|C;player_faction|castle_village_V3_1|C;player_faction|castle_village_V3_2|C", table.Serialize());
            Assert.Equal("v1;clan_battania_2|*|C", table.Serialize(Other));
            Assert.Equal("v1", table.Serialize("clan_without_choices"));
            Assert.Equal("v1", new FiefRecruitingTable().Serialize());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("v1")]
        [InlineData("v1;")]
        public void Nothing_saved_means_everything_open(string text)
        {
            var table = FiefRecruitingTable.Parse(text, out var problem);
            Assert.Null(problem);
            Assert.True(table.IsEmpty);
        }

        [Theory]
        [InlineData("v2;a|b|C", 0)]
        [InlineData("garbage", 0)]
        [InlineData("v1;a|b", 0)]
        [InlineData("v1;a|b|X", 0)]
        [InlineData("v1;|b|C", 0)]
        [InlineData("v1;a||C", 0)]
        [InlineData("v1;a|b|C;a|%Z|C", 1)]
        public void Unreadable_text_is_skipped_and_reported(string text, int kept)
        {
            var table = FiefRecruitingTable.Parse(text, out var problem);
            Assert.NotNull(problem);
            Assert.Equal(kept, table.Count);
        }

        [Fact]
        public void One_clans_answer_replaces_only_that_clans_choices()
        {
            var mine = new FiefRecruitingTable();
            mine.Set(Mine, All, true);
            mine.Set(Other, Town, true);

            var answer = new FiefRecruitingTable();
            answer.Set(Other, Village, true);
            Assert.True(mine.ReplaceClan(Other, answer));
            Assert.True(mine.IsClosed(Mine, Town));
            Assert.False(mine.IsClosed(Other, Town));
            Assert.True(mine.IsClosed(Other, Village));
            Assert.False(mine.ReplaceClan(Other, answer)); // nothing new

            Assert.True(mine.ReplaceClan(Other, new FiefRecruitingTable()));
            Assert.False(mine.IsClosed(Other, Village));
        }

        [Fact]
        public void Replacing_the_table_copies_it()
        {
            var source = new FiefRecruitingTable();
            source.Set(Mine, All, true);
            var copy = new FiefRecruitingTable();
            copy.ReplaceWith(source);
            source.Set(Mine, All, false);
            Assert.True(copy.IsClosed(Mine, Town));
            copy.ReplaceWith(null);
            Assert.True(copy.IsEmpty);
        }

        [Fact]
        public async Task Readers_on_other_threads_never_see_a_half_made_change()
        {
            // The village is closed in every state the writer publishes; a reader must never find it open.
            var table = new FiefRecruitingTable();
            table.Set(Mine, All, true);
            var stop = false;
            var opened = 0;
            var reader = Task.Run(() =>
            {
                while (!System.Threading.Volatile.Read(ref stop))
                    if (!table.IsClosed(Mine, Village)) opened++;
            });
            for (var i = 0; i < 20000; i++)
            {
                table.Set(Mine, "fief_" + i % 50, i % 2 == 0);
                if (i % 100 == 0) table.Set(Mine, All, true);
            }

            System.Threading.Volatile.Write(ref stop, true);
            await reader;
            Assert.Equal(0, opened);
        }
    }
}
