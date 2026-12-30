using System;

namespace ScarcityAndSteel.Core.Ashen
{
    /// <summary>What the ground is, as far as the painted map cares.</summary>
    public enum WarGround : byte
    {
        Water = 0,
        Plain = 1,
        Steppe = 2,
        Desert = 3,
        Snow = 4,
        Forest = 5,
        Mountain = 6,
        Marsh = 7,
        Unknown = 8,
    }

    /// <summary>
    /// The map on the War Table, painted from the campaign map's own ground: heights for the light on the hills, the kind of
    /// ground for the colour, a line of ink along the coast and scorched edges. No picture travels with the mod, and it is
    /// right for whatever map the campaign has.
    /// </summary>
    public static class WarMap
    {
        private static readonly float[][] Colours =
        {
            new[] { 58f, 70f, 80f }, new[] { 178f, 160f, 116f }, new[] { 186f, 164f, 108f }, new[] { 204f, 176f, 122f }, new[] { 206f, 204f, 194f },
            new[] { 122f, 124f, 82f }, new[] { 140f, 122f, 96f }, new[] { 128f, 130f, 100f }, new[] { 150f, 134f, 100f },
        };

        /// <summary>
        /// Red, green, blue, alpha row by row, north at the top. The samples are rows from south to north, as the campaign map
        /// counts.
        /// </summary>
        public static byte[] Paint(float[] heights, WarGround[] ground, int columns, int rows, int width, int height)
        {
            var pixels = new byte[width * height * 4];
            var smooth = Blur(heights, columns, rows);
            var land = new float[columns * rows];
            var colour = new float[3][];
            for (var c = 0; c < 3; c++) colour[c] = new float[columns * rows];
            for (var i = 0; i < land.Length; i++)
            {
                land[i] = ground[i] == WarGround.Water ? 0f : 1f;
                for (var c = 0; c < 3; c++) colour[c][i] = Colours[(int)ground[i]][c];
            }

            land = Blur(land, columns, rows);
            for (var c = 0; c < 3; c++) colour[c] = Blur(colour[c], columns, rows);
            var dice = new Random(1);
            var grain = new float[4096];
            for (var i = 0; i < grain.Length; i++) grain[i] = (float)dice.NextDouble();

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var u = x / (float)(width - 1) * (columns - 1);
                    var v = (1f - y / (float)(height - 1)) * (rows - 1);
                    var shore = At(land, columns, rows, u, v);
                    var slopeX = At(smooth, columns, rows, u + 0.7f, v) - At(smooth, columns, rows, u - 0.7f, v);
                    var slopeY = At(smooth, columns, rows, u, v + 0.7f) - At(smooth, columns, rows, u, v - 0.7f);
                    var isLand = shore > 0.5f;
                    // Light from the north-west.
                    var light = isLand ? 1f + Clamp((slopeX - slopeY) * 0.16f, -0.42f, 0.30f) : 0.9f + 0.16f * shore;
                    var kind = ground[Math.Min(rows - 1, (int)(v + 0.5f)) * columns + Math.Min(columns - 1, (int)(u + 0.5f))];
                    if (kind == WarGround.Forest && isLand && Stipple(x, y, 7)) light *= 0.74f;
                    if (!isLand && Wave(x, y, shore)) light *= 1.16f;
                    // The coast in ink, and two fainter lines out at sea.
                    var ink = Math.Max(0f, 1f - Math.Abs(shore - 0.5f) / 0.09f);
                    if (!isLand) ink = Math.Max(ink, 0.35f * Math.Max(0f, 1f - Math.Abs(shore - 0.27f) / 0.035f));
                    light *= 1f - 0.62f * ink;
                    light *= 0.95f + 0.1f * grain[(x * 31 + y * 1777) & 4095];
                    var edge = Math.Min(Math.Min(x, width - 1 - x) / (float)width, Math.Min(y, height - 1 - y) / (float)height);
                    var burn = Clamp(1f - (edge + 0.018f * grain[(x / 9 * 17 + y / 9 * 131) & 4095]) / 0.07f, 0f, 1f);
                    light *= 1f - 0.8f * burn * burn;
                    var at = 4 * (y * width + x);
                    pixels[at] = Byte(At(isLand ? colour[0] : null, columns, rows, u, v, Colours[0][0]) * light + 40f * burn * (1f - burn));
                    pixels[at + 1] = Byte(At(isLand ? colour[1] : null, columns, rows, u, v, Colours[0][1]) * light + 12f * burn * (1f - burn));
                    pixels[at + 2] = Byte(At(isLand ? colour[2] : null, columns, rows, u, v, Colours[0][2]) * light);
                    pixels[at + 3] = 255;
                }
            }

            return pixels;
        }

        private static bool Stipple(int x, int y, int cell)
        {
            var row = y / cell;
            var shift = row % 2 == 0 ? 0 : cell / 2;
            int dx = (x + shift) % cell - cell / 2, dy = y % cell - cell / 2;
            return dx * dx + dy * dy <= 5;
        }

        private static bool Wave(int x, int y, float shore) => shore < 0.12f && (y + (int)(2.2 * Math.Sin(x * 0.16))) % 17 == 0 && (x / 23 + y / 17) % 3 == 0;

        private static float[] Blur(float[] from, int columns, int rows)
        {
            var to = new float[from.Length];
            for (var y = 0; y < rows; y++)
            {
                for (var x = 0; x < columns; x++)
                {
                    float sum = 0;
                    var count = 0;
                    for (var j = Math.Max(0, y - 1); j <= Math.Min(rows - 1, y + 1); j++)
                        for (var i = Math.Max(0, x - 1); i <= Math.Min(columns - 1, x + 1); i++)
                        {
                            sum += from[j * columns + i];
                            count++;
                        }

                    to[y * columns + x] = sum / count;
                }
            }

            return to;
        }

        private static float At(float[] from, int columns, int rows, float u, float v, float instead = 0f)
        {
            if (from == null) return instead;
            u = Clamp(u, 0, columns - 1.001f);
            v = Clamp(v, 0, rows - 1.001f);
            int x = (int)u, y = (int)v;
            float right = u - x, up = v - y;
            var at = y * columns + x;
            return (from[at] * (1 - right) + from[at + 1] * right) * (1 - up) + (from[at + columns] * (1 - right) + from[at + columns + 1] * right) * up;
        }

        private static float Clamp(float value, float least, float most) => value < least ? least : value > most ? most : value;

        private static byte Byte(float value) => (byte)Clamp(value, 0f, 255f);
    }
}
