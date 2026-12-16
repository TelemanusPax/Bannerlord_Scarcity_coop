using ScarcityAndSteel.Setup.Core;
using Xunit;

namespace ScarcityAndSteel.Tests.Setup
{
    /// <summary>The free space setup asks for before it downloads TAOM.</summary>
    public class DownloadRoomTests
    {
        [Fact]
        public void New_files_need_their_size_and_what_has_arrived_counts()
        {
            Assert.Equal(0, DownloadRoom.Needed(new FileToGet[0], 6));
            Assert.Equal(150, DownloadRoom.Needed(new[] { new FileToGet(100, 0, 0), new FileToGet(50, 0, 0) }, 6));
            Assert.Equal(80, DownloadRoom.Needed(new[] { new FileToGet(100, 70, 0), new FileToGet(50, 0, 0) }, 6));
            Assert.Equal(0, DownloadRoom.Needed(new[] { new FileToGet(100, 100, 0) }, 6));
        }

        [Fact]
        public void Replaced_files_stay_until_the_new_ones_are_whole_but_only_so_many_at_once()
        {
            var ten = new FileToGet[10];
            for (int i = 0; i < ten.Length; i++) ten[i] = new FileToGet(100, 0, 100);
            Assert.Equal(300, DownloadRoom.Needed(ten, 3));
            Assert.Equal(1000, DownloadRoom.Needed(ten, 20));
            // Bigger ones take the difference for good, smaller ones give some back, which isn't counted on.
            Assert.Equal(50 + 100, DownloadRoom.Needed(new[] { new FileToGet(150, 0, 100) }, 6));
            Assert.Equal(40, DownloadRoom.Needed(new[] { new FileToGet(40, 0, 100) }, 6));
            // Half of a file that replaces another one is in the way twice for a while.
            Assert.Equal(100, DownloadRoom.Needed(new[] { new FileToGet(100, 60, 100) }, 6));
        }
    }
}
