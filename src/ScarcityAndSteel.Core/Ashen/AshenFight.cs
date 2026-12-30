using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Ashen
{
    /// <summary>
    /// The numbers of a battle against the Host. The same on every machine: a function of the settings, the fighter's health
    /// and the battle's clock, so co-op players see one fight.
    /// </summary>
    public static class AshenFight
    {
        /// <summary>The warlord's health at which he turns: two thirds and one third.</summary>
        public static readonly float[] Turns = { 0.667f, 0.334f };

        /// <summary>How far the fire of a turn reaches (metres) and what it does.</summary>
        public const float NovaRadius = 7.5f;

        public const int NovaDamage = 28;

        /// <summary>Which third he is in: 0 fresh, 1, 2.</summary>
        public static int Third(float health)
        {
            var third = 0;
            foreach (var turn in Turns)
                if (health < turn) third++;
            return third;
        }

        /// <summary>
        /// Damage the warlord or a captain takes. Heroes keep their own health (it is written back to the campaign), so more
        /// health means less damage: 8 times the health is an eighth.
        /// </summary>
        public static float Taken(float damage, double times) => damage <= 0 ? damage : (float)(damage / Math.Max(1, times));

        /// <summary>Damage he deals: more from third to third.</summary>
        public static float Dealt(float damage, double times, int third) => damage <= 0 ? damage : (float)(damage * Math.Max(0.1, times) * (1 + 0.15 * third));

        /// <summary>A captain is a lesser version of the warlord.</summary>
        public static double CaptainsHealth(double warlords) => 1 + (Math.Max(1, warlords) - 1) * 0.35;

        public static double CaptainsDamage(double warlords) => 1 + (Math.Max(0.1, warlords) - 1) * 0.5;

        /// <summary>Whether this soldier of the Host carries a burning weapon: the same ones on every machine.</summary>
        public static bool IsTorch(int agentIndex, int percent) => percent > 0 && Spread(agentIndex) % 100 < percent;

        /// <summary>Whether this arrow burns.</summary>
        public static bool Burns(int count, int percent) => percent > 0 && Spread(count * 7 + 3) % 100 < percent;

        /// <summary>Damage of the fire around the warlord by distance: full at his feet, half at the edge, none beyond.</summary>
        public static int Nova(float distance) => distance > NovaRadius ? 0 : (int)Math.Round(NovaDamage * (1 - 0.5 * distance / NovaRadius));

        private static uint Spread(int value)
        {
            var hash = (uint)value * 2654435761u;
            hash ^= hash >> 16;
            hash *= 2246822519u;
            return hash ^ (hash >> 13);
        }
    }

    /// <summary>Who burns, and for how long: one entry per fighter, a tick a second.</summary>
    public sealed class Burning
    {
        private sealed class Flame
        {
            public int Left;
            public float Wait;
            public int By;
        }

        private readonly Dictionary<int, Flame> _flames = new Dictionary<int, Flame>();
        private readonly List<int> _out = new List<int>();

        public int Count => _flames.Count;

        public bool Has(int who) => _flames.ContainsKey(who);

        /// <summary>Sets somebody alight, or keeps them burning. Returns whether it is new.</summary>
        public bool Light(int who, int by, int seconds)
        {
            if (seconds <= 0) return false;
            if (_flames.TryGetValue(who, out var flame))
            {
                flame.Left = Math.Max(flame.Left, seconds);
                flame.By = by;
                return false;
            }

            _flames[who] = new Flame { Left = seconds, Wait = 1f, By = by };
            return true;
        }

        public void PutOut(int who) => _flames.Remove(who);

        /// <summary>Moves the clock; tells for each second of burning who, by whom, and calls for each flame that goes out.</summary>
        public void Tick(float dt, Action<int, int> hurts, Action<int> ends)
        {
            if (_flames.Count == 0) return;
            _out.Clear();
            foreach (var pair in new List<KeyValuePair<int, Flame>>(_flames))
            {
                var flame = pair.Value;
                flame.Wait -= dt;
                if (flame.Wait > 0) continue;
                flame.Wait += 1f;
                flame.Left--;
                hurts(pair.Key, flame.By);
                if (flame.Left <= 0) _out.Add(pair.Key);
            }

            foreach (var who in _out)
            {
                _flames.Remove(who);
                ends(who);
            }
        }
    }
}
