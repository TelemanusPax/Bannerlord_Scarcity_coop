using ScarcityAndSteel.Core.Culture;
using Xunit;

namespace ScarcityAndSteel.Tests.Culture
{
    public class MixtureSerializerTests
    {
        [Fact]
        public void Write_then_read_round_trips()
        {
            var w = new DriftWorld()
                .Add("town_1", SettlementKind.Town, 0, 0, "vlandia", realm: "battania")
                .Add("village_1", SettlementKind.Village, 8, 3, "battania", realm: "battania", bound: "town_1")
                .Add("castle_1", SettlementKind.Castle, 30, 0, "empire")
                .Build();
            w.State.LastStepDay = 1234;
            w.Step(50);

            var text = MixtureSerializer.Write(w.State);
            var read = MixtureSerializer.Read(text, out var problem);
            Assert.Null(problem);
            Assert.NotNull(read);
            Assert.Equal(w.State.Fingerprint(), read.Fingerprint());
            Assert.Equal(text, MixtureSerializer.Write(read));
            Assert.Equal(1284, read.LastStepDay);
            Assert.Null(read.Find("castle_1").RealmCulture);
            Assert.Equal("vlandia", read.Find("town_1").BuilderCulture);
            Assert.Equal(50, read.Find("town_1").TenureDays);
        }

        [Fact]
        public void Unknown_or_missing_data_is_ignored()
        {
            Assert.Null(MixtureSerializer.Read(null, out var problem));
            Assert.NotNull(problem);
            Assert.Null(MixtureSerializer.Read("sns_culture 99\nday 3\n", out problem));
            Assert.Contains("header", problem);
        }

        [Fact]
        public void Bad_lines_are_skipped_and_reported()
        {
            var text = "sns_culture 1\r\n" +
                       "day 77\n" +
                       "s good_town vlandia vlandia 12 300 battania=250000,vlandia=750000\n" +
                       "s short_sum vlandia vlandia 12 300 vlandia=700000\n" +
                       "s negative vlandia vlandia -1 0 vlandia=1000000\n" +
                       "garbage\n" +
                       "s no_realm empire - 0 0 empire=1000000\n";
            var read = MixtureSerializer.Read(text, out var problem);
            Assert.NotNull(read);
            Assert.Equal(77, read.LastStepDay);
            Assert.Equal(2, read.Entries.Count);
            Assert.Equal(250000, read.Find("good_town").PartsOf("battania"));
            Assert.Null(read.Find("no_realm").RealmCulture);
            Assert.Contains("3", problem);
        }
    }
}
