using System;
using System.Globalization;

namespace ScarcityAndSteel.Core.Coop
{
    /// <summary>
    /// How fast the server's fast-forward runs, in the words it tells the players (DECISIONS CO42): "4", or "8 extra" while
    /// Extra Fast Forward is on.
    /// </summary>
    public readonly struct MapSpeed : IEquatable<MapSpeed>
    {
        private const string ExtraMark = " extra";

        /// <summary>No fast-forward is faster than this: TAOM's setting for it ends well below.</summary>
        private const double Most = 100;

        public MapSpeed(double times, bool isExtra)
        {
            Times = times;
            IsExtra = isExtra;
        }

        /// <summary>The speed as a multiple of the normal one; 0 when it isn't known.</summary>
        public double Times { get; }

        public bool IsExtra { get; }

        public static bool TryParse(string text, out MapSpeed speed)
        {
            speed = default;
            if (string.IsNullOrEmpty(text)) return false;
            var extra = text.EndsWith(ExtraMark, StringComparison.Ordinal);
            var number = extra ? text.Substring(0, text.Length - ExtraMark.Length) : text;
            if (!double.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var times) || !(times >= 1) || times > Most) return false;
            speed = new MapSpeed(times, extra);
            return true;
        }

        public bool Equals(MapSpeed other) => Times.Equals(other.Times) && IsExtra == other.IsExtra;

        public override bool Equals(object obj) => obj is MapSpeed other && Equals(other);

        public override int GetHashCode() => Times.GetHashCode() * 2 + (IsExtra ? 1 : 0);

        public override string ToString() => Times.ToString("0.##", CultureInfo.InvariantCulture) + (IsExtra ? ExtraMark : string.Empty);
    }
}
