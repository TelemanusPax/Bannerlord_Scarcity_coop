using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Economy
{
    /// <summary>
    /// Who takes the next captured noble of a beaten army (DECISIONS RE47). The winning parties take them in the measure of
    /// what each did in the battle; the parties of human players count as one, and share what it gets in turn, the one who
    /// did most first, so that no player leaves with every lord and another with none. Pure; nothing is left to chance.
    /// </summary>
    public sealed class NobleShares
    {
        private sealed class Taker
        {
            public double Weight;
            public int Taken;
            public readonly List<int> Parties = new List<int>();
        }

        private readonly List<Taker> _takers = new List<Taker>();

        /// <param name="contributions">What each winning party did (0 or less: nothing).</param>
        /// <param name="players">Which of them are human players'.</param>
        /// <param name="playersShare">Whether players share evenly; otherwise each counts for themselves.</param>
        public NobleShares(IReadOnlyList<double> contributions, IReadOnlyList<bool> players, bool playersShare)
        {
            if (contributions == null) throw new ArgumentNullException(nameof(contributions));
            if (players == null || players.Count != contributions.Count) throw new ArgumentException("one entry per party", nameof(players));
            Taker shared = null;
            for (var i = 0; i < contributions.Count; i++)
            {
                var weight = double.IsNaN(contributions[i]) ? 0 : Math.Max(0, contributions[i]);
                if (players[i] && playersShare)
                {
                    if (shared == null) _takers.Add(shared = new Taker());
                    shared.Weight += weight;
                    shared.Parties.Add(i);
                    continue;
                }

                // An ally who did nothing gets nothing, as in the game.
                if (weight <= 0) continue;
                var taker = new Taker { Weight = weight };
                taker.Parties.Add(i);
                _takers.Add(taker);
            }

            if (shared == null) return;
            shared.Parties.Sort((a, b) =>
            {
                var more = contributions[b].CompareTo(contributions[a]);
                return more != 0 ? more : a.CompareTo(b);
            });
        }

        /// <summary>The index of the party that takes the next noble, or -1 when there is none to take them.</summary>
        public int Next()
        {
            Taker best = null;
            foreach (var taker in _takers)
                if (best == null || taker.Weight / (taker.Taken + 1) > best.Weight / (best.Taken + 1)) best = taker;
            if (best == null) return -1;
            return best.Parties[best.Taken++ % best.Parties.Count];
        }

        /// <summary>The chance that an unwounded soldier is captured, from the game's for a wounded one.</summary>
        public static float SoldierChance(float woundedChance, double percent, float gamesChance)
        {
            if (double.IsNaN(percent)) return gamesChance;
            return Math.Max(0f, (float)(woundedChance * Math.Min(100, Math.Max(0, percent)) / 100));
        }
    }
}
