using System;
using ScarcityAndSteel.Setup.Core;
using Xunit;

namespace ScarcityAndSteel.Tests.Setup
{
    /// <summary>What setup remembers of TAOM's files, so that it doesn't read 26 GB at every start.</summary>
    public class KnownFilesTests
    {
        private static readonly string Sum = new string('a', 64);
        private static readonly DateTime Then = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc).AddTicks(1234567);

        [Fact]
        public void A_file_is_known_while_its_size_and_time_stay()
        {
            var files = new KnownFiles();
            files.Set("Modules/TAOM/a b  c.xml", 5000000000, Then, Sum);
            files = KnownFiles.Parse(files.Format());
            Assert.Equal(Sum, files.ChecksumOf("modules/taom/A B  c.xml", 5000000000, Then));
            Assert.Equal(Sum, files.ChecksumOf("Modules/TAOM/a b  c.xml", 5000000000, Then.ToLocalTime()));
            Assert.Null(files.ChecksumOf("Modules/TAOM/a b  c.xml", 5000000001, Then));
            Assert.Null(files.ChecksumOf("Modules/TAOM/a b  c.xml", 5000000000, Then.AddTicks(1)));
            Assert.Null(files.ChecksumOf("Modules/TAOM/a b c.xml", 5000000000, Then));
            files.Remove("MODULES/TAOM/a b  c.xml");
            Assert.Null(files.ChecksumOf("Modules/TAOM/a b  c.xml", 5000000000, Then));
        }

        [Fact]
        public void The_versions_of_a_complete_TAOM_are_kept_with_them()
        {
            Assert.Null(KnownFiles.Parse(Sum + " 5 " + Then.Ticks + " x").Complete);
            var files = new KnownFiles { Complete = "TAOM_Map v2.0.63, TAOM v2.0.64" };
            files.Set("x", 5, Then, Sum);
            files = KnownFiles.Parse(files.Format().Replace("\n", "\r\n"));
            Assert.Equal("TAOM_Map v2.0.63, TAOM v2.0.64", files.Complete);
            Assert.Equal(Sum, files.ChecksumOf("x", 5, Then));
        }

        [Fact]
        public void Lines_that_are_not_like_the_others_are_left_out()
        {
            string good = Sum + " 5 " + Then.Ticks + " Modules/TAOM/x.xml";
            foreach (var bad in new[] { "", "x", Sum + " 5 x", "zz" + Sum.Substring(2) + " 5 6 y", Sum + " -5 6 y", Sum + " 5 6 ", "{\"a\":1}" })
            {
                var files = KnownFiles.Parse(bad + "\r\n" + good + "\n" + bad);
                Assert.Equal(good + "\n", files.Format());
            }
            Assert.Equal("", KnownFiles.Parse(null).Format());
        }
    }
}
