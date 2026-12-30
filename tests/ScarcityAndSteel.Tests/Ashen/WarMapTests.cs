using ScarcityAndSteel.Core.Ashen;
using Xunit;

namespace ScarcityAndSteel.Tests.Ashen
{
    public class WarMapTests
    {
        private const int Columns = 40;
        private const int Rows = 30;

        private static byte[] Paint(int width = 200, int height = 150)
        {
            // Sea in the west, land in the east, a hill in the middle of the land.
            var heights = new float[Columns * Rows];
            var ground = new WarGround[Columns * Rows];
            for (var y = 0; y < Rows; y++)
                for (var x = 0; x < Columns; x++)
                {
                    ground[y * Columns + x] = x < 15 ? WarGround.Water : WarGround.Plain;
                    heights[y * Columns + x] = x >= 24 && x < 32 && y >= 10 && y < 20 ? 6f : 1f;
                }

            return WarMap.Paint(heights, ground, Columns, Rows, width, height);
        }

        private static int Light(byte[] pixels, int width, int x, int y) => pixels[4 * (y * width + x)] + pixels[4 * (y * width + x) + 1] + pixels[4 * (y * width + x) + 2];

        [Fact]
        public void The_picture_has_every_pixel_and_no_holes()
        {
            var pixels = Paint();
            Assert.Equal(200 * 150 * 4, pixels.Length);
            for (var i = 3; i < pixels.Length; i += 4) Assert.Equal(255, pixels[i]);
        }

        [Fact]
        public void Land_is_lighter_than_the_sea_and_the_edges_are_burnt()
        {
            var pixels = Paint();
            Assert.True(Light(pixels, 200, 110, 100) > 1.5 * Light(pixels, 200, 40, 75));
            Assert.True(Light(pixels, 200, 198, 75) < Light(pixels, 200, 170, 75) * 0.7);
        }

        [Fact]
        public void The_same_ground_gives_the_same_picture() => Assert.Equal(Paint(), Paint());
    }
}
