using System;

namespace ScarcityAndSteel.Core.CampaignAi
{
    /// <summary>
    /// A reusable struct-of-arrays list of map points (parties or settlements) for the campaign AI snapshot.
    /// Each point has a position, an optional destination (where the party is heading; equal to the position when
    /// it has none), a weight (healthy troops), a group (faction index, or -1 for none) and flag bits.
    ///
    /// Arrays grow while the snapshot is built and are reused afterwards, so queries never allocate.
    /// Not thread-safe while being filled; read it only after it has been published.
    /// </summary>
    public sealed class PointSet
    {
        /// <summary>The point leads an army (its weight is the whole army's).</summary>
        public const int FlagArmy = 1;

        /// <summary>The point can be followed (escorted) by another AI party.</summary>
        public const int FlagFollowable = 2;

        public PointSet(int capacity = 16)
        {
            if (capacity < 1) capacity = 1;
            X = new float[capacity];
            Y = new float[capacity];
            DestX = new float[capacity];
            DestY = new float[capacity];
            Weight = new int[capacity];
            Group = new int[capacity];
            Flags = new int[capacity];
        }

        public float[] X { get; private set; }
        public float[] Y { get; private set; }
        public float[] DestX { get; private set; }
        public float[] DestY { get; private set; }
        public int[] Weight { get; private set; }
        public int[] Group { get; private set; }
        public int[] Flags { get; private set; }

        public int Count { get; private set; }

        public void Clear() => Count = 0;

        public int Add(float x, float y, int weight, int group, int flags) => Add(x, y, x, y, weight, group, flags);

        public int Add(float x, float y, float destX, float destY, int weight, int group, int flags)
        {
            if (Count == X.Length) Grow(X.Length * 2);
            var i = Count;
            X[i] = x;
            Y[i] = y;
            DestX[i] = destX;
            DestY[i] = destY;
            Weight[i] = weight;
            Group[i] = group;
            Flags[i] = flags;
            Count = i + 1;
            return i;
        }

        public bool HasFlag(int index, int flag) => (Flags[index] & flag) == flag;

        private void Grow(int capacity)
        {
            X = Resize(X, capacity);
            Y = Resize(Y, capacity);
            DestX = Resize(DestX, capacity);
            DestY = Resize(DestY, capacity);
            Weight = Resize(Weight, capacity);
            Group = Resize(Group, capacity);
            Flags = Resize(Flags, capacity);
        }

        private static T[] Resize<T>(T[] array, int capacity)
        {
            var copy = new T[capacity];
            Array.Copy(array, copy, array.Length);
            return copy;
        }
    }
}
