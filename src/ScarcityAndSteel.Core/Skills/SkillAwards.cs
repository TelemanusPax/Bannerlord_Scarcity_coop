using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Skills
{
    /// <summary>
    /// Skill XP awarded to the pool for winning: battles (scaled by the strength of the enemies defeated), tournaments
    /// and quests (flat amounts). The XP lands in the hero's own per-skill XP store (the pool is whatever the skills
    /// hold above their levels), spread over the skills in proportion to their levels, so automatic spending "by the
    /// skill that earned it" keeps following what each companion actually uses. The player spends from the total
    /// anyway. Pure maths; the game side writes the result through the same synchronised primitive the pool uses.
    /// </summary>
    public static class SkillAwards
    {
        /// <summary>
        /// Most XP one skill may hold. The game keeps skill XP as float and some screens turn it into Int32; this stays
        /// below the largest float under 2^31 (so the conversion never overflows) while leaving room above what the
        /// highest level, 2334, needs (2,146,395,025).
        /// </summary>
        public const double MaxSlotXp = 2_147_483_000d;

        /// <summary>Largest single award (keeps the arithmetic far from overflow whatever the settings say).</summary>
        public const int MaxAward = 100_000_000;

        /// <summary>The share of his strength a man who fled counts for (the game's own rule in MapEventSide.OnTroopRouted).</summary>
        public const double RoutedShare = 0.1;

        /// <summary>
        /// The strength of the enemies defeated. <paramref name="counted"/> is the game's own running total
        /// (MapEventSide.CasualtyStrength). Coop records the losses of a battle that players fight themselves party by
        /// party and never adds to that total, so there it stays 0, or holds only a part that was simulated before. The
        /// losses recorded for the beaten parties give the missing figure: the full strength of the killed and wounded and
        /// <see cref="RoutedShare"/> of the routed. Both describe the same men, so the larger one counts, never the sum.
        /// </summary>
        public static double DefeatedStrength(double counted, double killedAndWounded, double routed)
        {
            var recorded = Positive(killedAndWounded) + Positive(routed) * RoutedShare;
            return Math.Max(Positive(counted), recorded);
        }

        private static double Positive(double value) => double.IsNaN(value) || value <= 0 ? 0 : value;

        /// <summary>
        /// XP for a won battle: the strength of the enemies defeated (vanilla's troop power of every enemy killed,
        /// wounded or routed) times <paramref name="xpPerStrength"/>, rounded. 0 for anything not positive or not a
        /// number; at most <see cref="MaxAward"/>.
        /// </summary>
        public static int BattleXp(double enemyStrength, double xpPerStrength)
        {
            if (double.IsNaN(enemyStrength) || double.IsNaN(xpPerStrength) || enemyStrength <= 0 || xpPerStrength <= 0) return 0;
            var xp = enemyStrength * xpPerStrength;
            if (double.IsInfinity(xp) || xp >= MaxAward) return MaxAward;
            return (int)Math.Round(xp, MidpointRounding.AwayFromZero);
        }

        /// <summary>A flat award from a setting: negatives become 0, at most <see cref="MaxAward"/>.</summary>
        public static int Flat(int configured) => configured <= 0 ? 0 : configured > MaxAward ? MaxAward : configured;

        /// <summary>
        /// Splits <paramref name="xp"/> over the slots in proportion to their levels (largest remainder, ties to the lower
        /// index, so the parts always add up exactly). If every level is 0 the XP is split evenly.
        /// </summary>
        public static long[] SpreadByLevel(IReadOnlyList<SkillSlot> slots, long xp)
        {
            if (slots == null) throw new ArgumentNullException(nameof(slots));
            var parts = new long[slots.Count];
            if (xp <= 0 || slots.Count == 0) return parts;

            var weights = new long[slots.Count];
            long total = 0;
            for (var i = 0; i < slots.Count; i++)
            {
                weights[i] = slots[i] != null && slots[i].Level > 0 ? slots[i].Level : 0;
                total += weights[i];
            }

            if (total == 0)
            {
                for (var i = 0; i < weights.Length; i++) weights[i] = 1;
                total = weights.Length;
            }

            var remainders = new double[slots.Count];
            long given = 0;
            for (var i = 0; i < slots.Count; i++)
            {
                var exact = xp * (double)weights[i] / total;
                parts[i] = (long)Math.Floor(exact);
                remainders[i] = exact - parts[i];
                given += parts[i];
            }

            // Hand out what rounding down left, largest remainder first (ties: lower index); only weighted slots.
            var left = xp - given;
            while (left > 0)
            {
                var best = -1;
                for (var i = 0; i < slots.Count; i++)
                {
                    if (weights[i] <= 0) continue;
                    if (best < 0 || remainders[i] > remainders[best] + 1e-12) best = i;
                }

                if (best < 0) break;
                parts[best]++;
                remainders[best] = -1;
                left--;
            }

            return parts;
        }

        /// <summary>
        /// Adds <paramref name="xp"/> to the hero's skills (mutates the slots) and returns how much was added. Spread with
        /// <see cref="SpreadByLevel"/>; each share lands on top of what the skill's level needs (a deficit below the
        /// current level is forgiven, as spending does, so an award never vanishes into one). A skill never holds more
        /// than <see cref="MaxSlotXp"/>; what does not fit goes to the skills with the most room, and only what fits
        /// nowhere is dropped.
        /// </summary>
        public static long Deposit(IList<SkillSlot> slots, long xp, Func<int, double> xpRequired)
        {
            if (slots == null) throw new ArgumentNullException(nameof(slots));
            if (xpRequired == null) throw new ArgumentNullException(nameof(xpRequired));
            if (xp <= 0 || slots.Count == 0) return 0;

            var view = new List<SkillSlot>(slots);
            var parts = SpreadByLevel(view, xp);
            long overflow = 0;
            long added = 0;
            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot == null)
                {
                    overflow += parts[i];
                    continue;
                }

                var floor = xpRequired(slot.Level);
                var start = slot.Xp > floor ? slot.Xp : floor;
                var room = MaxSlotXp - start;
                if (room <= 0)
                {
                    overflow += parts[i];
                    continue;
                }

                var share = parts[i] <= room ? parts[i] : (long)Math.Floor(room);
                if (share > 0)
                {
                    slot.Xp = start + share;
                    added += share;
                }
                else if (slot.Xp < floor && parts[i] > 0)
                {
                    slot.Xp = floor;
                }

                overflow += parts[i] - share;
            }

            // Whatever did not fit goes to the skills with the most room left (ties: lower index).
            while (overflow > 0)
            {
                var best = -1;
                double bestRoom = 0;
                for (var i = 0; i < slots.Count; i++)
                {
                    if (slots[i] == null) continue;
                    var floor = xpRequired(slots[i].Level);
                    var start = slots[i].Xp > floor ? slots[i].Xp : floor;
                    var room = Math.Floor(MaxSlotXp - start);
                    if (room > bestRoom)
                    {
                        bestRoom = room;
                        best = i;
                    }
                }

                if (best < 0) break;
                var target = slots[best];
                var targetFloor = xpRequired(target.Level);
                var targetStart = target.Xp > targetFloor ? target.Xp : targetFloor;
                var put = overflow <= bestRoom ? overflow : (long)bestRoom;
                target.Xp = targetStart + put;
                added += put;
                overflow -= put;
            }

            return added;
        }
    }
}
