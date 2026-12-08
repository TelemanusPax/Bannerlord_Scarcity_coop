using System;
using System.Globalization;

namespace ScarcityAndSteel.Core.Cavalry
{
    /// <summary>
    /// Small immutable 2D vector on the battle map's ground plane (metres). Core has no game references, so the
    /// cavalry maths uses this instead of the game's Vec2; the game side converts at the boundary.
    /// </summary>
    public readonly struct V2 : IEquatable<V2>
    {
        public readonly float X;
        public readonly float Y;

        public V2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public static V2 Zero => default;

        public float Length => (float)Math.Sqrt(X * X + Y * Y);

        public float LengthSquared => X * X + Y * Y;

        /// <summary>Unit vector in the same direction, or zero for a (near) zero vector.</summary>
        public V2 Normalized()
        {
            var len = Length;
            return len > 1e-5f ? new V2(X / len, Y / len) : Zero;
        }

        /// <summary>The direction 90 degrees clockwise: "to the right" when this vector points forward.</summary>
        public V2 Right => new V2(Y, -X);

        public static V2 operator +(V2 a, V2 b) => new V2(a.X + b.X, a.Y + b.Y);

        public static V2 operator -(V2 a, V2 b) => new V2(a.X - b.X, a.Y - b.Y);

        public static V2 operator -(V2 a) => new V2(-a.X, -a.Y);

        public static V2 operator *(V2 a, float s) => new V2(a.X * s, a.Y * s);

        public static V2 operator *(float s, V2 a) => new V2(a.X * s, a.Y * s);

        public static float Dot(V2 a, V2 b) => a.X * b.X + a.Y * b.Y;

        public static float Distance(V2 a, V2 b) => (a - b).Length;

        public static float DistanceSquared(V2 a, V2 b) => (a - b).LengthSquared;

        public bool Equals(V2 other) => X.Equals(other.X) && Y.Equals(other.Y);

        public override bool Equals(object obj) => obj is V2 v && Equals(v);

        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Y.GetHashCode();

        public override string ToString() =>
            "(" + X.ToString("0.##", CultureInfo.InvariantCulture) + ", " + Y.ToString("0.##", CultureInfo.InvariantCulture) + ")";
    }
}
