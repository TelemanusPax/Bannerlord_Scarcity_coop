using System;

namespace ScarcityAndSteel.Core.Legends
{
    /// <summary>A sheet of old paper, worked out rather than painted: no picture file has to travel with the mod.</summary>
    public static class Parchment
    {
        /// <summary>Red, green, blue, alpha for every point, row by row.</summary>
        public static byte[] Make(int width, int height, int seed)
        {
            var pixels = new byte[width * height * 4];
            var grid = new Random(seed);
            var noise = new float[64, 64];
            for (var x = 0; x < 64; x++) for (var y = 0; y < 64; y++) noise[x, y] = (float)grid.NextDouble();

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    float u = x / (float)width, v = y / (float)height;
                    var cloud = 0.55f * Smooth(noise, u * 5, v * 5) + 0.3f * Smooth(noise, u * 13 + 7, v * 13 + 3) + 0.15f * Smooth(noise, u * 41 + 1, v * 41 + 9);
                    var fibre = Smooth(noise, u * 9 + 20, v * 170) - 0.5f;
                    var edge = Math.Min(Math.Min(u, 1 - u), Math.Min(v, 1 - v));
                    var burn = Math.Max(0f, 1f - edge / 0.09f);
                    burn = burn * burn * (0.55f + 0.6f * Smooth(noise, u * 19 + 11, v * 19 + 5));
                    var light = 0.94f + 0.12f * (cloud - 0.5f) + 0.035f * fibre - 0.34f * burn;
                    var at = 4 * (y * width + x);
                    pixels[at] = Byte(233 * light);
                    pixels[at + 1] = Byte(218 * light - 12 * burn);
                    pixels[at + 2] = Byte(186 * light - 22 * burn - 10 * cloud);
                    pixels[at + 3] = 255;
                }
            }

            return pixels;
        }

        private static float Smooth(float[,] noise, float x, float y)
        {
            int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
            float right = x - left, down = y - top;
            right = right * right * (3 - 2 * right);
            down = down * down * (3 - 2 * down);
            var above = noise[left & 63, top & 63] * (1 - right) + noise[(left + 1) & 63, top & 63] * right;
            var below = noise[left & 63, (top + 1) & 63] * (1 - right) + noise[(left + 1) & 63, (top + 1) & 63] * right;
            return above * (1 - down) + below * down;
        }

        private static byte Byte(float value) => (byte)Math.Max(0, Math.Min(255, (int)value));
    }
}
