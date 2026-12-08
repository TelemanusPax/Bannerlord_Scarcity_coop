using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Skills
{
    /// <summary>One skill of one hero as the pool sees it: current level, cumulative XP held in that skill, focus.</summary>
    public sealed class SkillSlot
    {
        public SkillSlot(string id, int level, double xp, int focus = 0)
        {
            Id = id;
            Level = level;
            Xp = xp;
            Focus = focus;
        }

        public string Id { get; }
        public int Level { get; set; }
        public double Xp { get; set; }
        public int Focus { get; }

        public SkillSlot Clone() => new SkillSlot(Id, Level, Xp, Focus);

        public override string ToString() => Id + " L" + Level + " xp " + Xp.ToString("0.##") + " f" + Focus;
    }

    public enum AutoInvestMode
    {
        /// <summary>Spend the pool on skills with focus points (more focus = more levels); heroes without any focus
        /// fall back to <see cref="EarningSkill"/>.</summary>
        ByFocus = 0,

        /// <summary>Every skill levels from the XP it earned itself (vanilla-like, nothing moves between skills).</summary>
        EarningSkill = 1
    }

    /// <summary>
    /// The skill XP pool. Pooled heroes keep the game's own per-skill XP store, but their skills no longer level up
    /// by themselves. Whatever a skill holds above the XP its current level needs is "excess"; the pool is the sum of
    /// all excess, so XP earned riding can pay for Trade and the other way round. Raising a skill first uses its own
    /// excess and then moves XP over from the skills with the most excess. Totals are conserved: a level costs exactly
    /// the curve's step for that level.
    /// </summary>
    public static class SkillPool
    {
        private const double Epsilon = 1e-6;

        /// <summary>XP held by the skill above what its current level needs (never negative).</summary>
        public static double Excess(SkillSlot slot, Func<int, double> xpRequired)
        {
            var excess = slot.Xp - xpRequired(slot.Level);
            return excess > 0 ? excess : 0;
        }

        /// <summary>The pool: total excess over all skills.</summary>
        public static double Total(IReadOnlyList<SkillSlot> slots, Func<int, double> xpRequired)
        {
            double total = 0;
            for (var i = 0; i < slots.Count; i++) total += Excess(slots[i], xpRequired);
            return total;
        }

        /// <summary>XP the pool must provide to raise the slot by one level (its own excess counts towards it).</summary>
        public static double CostOfNextLevel(SkillSlot slot, Func<int, double> xpRequired)
        {
            var floor = xpRequired(slot.Level);
            var have = slot.Xp > floor ? slot.Xp : floor;
            var need = xpRequired(slot.Level + 1) - have;
            return need > 0 ? need : 0;
        }

        /// <summary>Plain step of the curve from the slot's level to the next (what a level costs in total).</summary>
        public static double StepOfNextLevel(SkillSlot slot, Func<int, double> xpRequired)
        {
            var step = xpRequired(slot.Level + 1) - xpRequired(slot.Level);
            return step > 0 ? step : 0;
        }

        /// <summary>True if the pool can pay for the next level of slot <paramref name="target"/>.</summary>
        public static bool CanRaise(IReadOnlyList<SkillSlot> slots, int target, Func<int, double> xpRequired, int maxLevel)
        {
            var slot = slots[target];
            if (slot.Level >= maxLevel) return false;
            var need = CostOfNextLevel(slot, xpRequired);
            if (need <= Epsilon) return true;
            double available = 0;
            for (var i = 0; i < slots.Count; i++)
            {
                if (i != target) available += Excess(slots[i], xpRequired);
            }

            return available + Epsilon >= need;
        }

        /// <summary>
        /// Raises slot <paramref name="target"/> by up to <paramref name="levels"/> levels, paying from the pool, and
        /// returns how many levels were raised (stops when the pool runs dry or at <paramref name="maxLevel"/>).
        /// Mutates the slots: the target's XP becomes exactly what its new level needs (plus whatever own excess it
        /// still has), donors lose what they gave. A deficit (XP below what the current level needs, e.g. after a
        /// level was granted without XP) is forgiven rather than charged.
        /// </summary>
        public static int Raise(IList<SkillSlot> slots, int target, int levels, Func<int, double> xpRequired, int maxLevel)
        {
            if (slots == null) throw new ArgumentNullException(nameof(slots));
            if (target < 0 || target >= slots.Count) throw new ArgumentOutOfRangeException(nameof(target));
            var raised = 0;
            while (raised < levels && RaiseOne(slots, target, xpRequired, maxLevel)) raised++;
            return raised;
        }

        private static bool RaiseOne(IList<SkillSlot> slots, int target, Func<int, double> xpRequired, int maxLevel)
        {
            var slot = slots[target];
            if (slot.Level >= maxLevel) return false;

            var floor = xpRequired(slot.Level);
            var next = xpRequired(slot.Level + 1);
            var have = slot.Xp > floor ? slot.Xp : floor;
            var need = next - have;
            if (need <= Epsilon)
            {
                // Own XP already covers the level; nothing moves.
                if (slot.Xp < floor) slot.Xp = floor;
                slot.Level++;
                return true;
            }

            double available = 0;
            for (var i = 0; i < slots.Count; i++)
            {
                if (i != target) available += Excess(slots[i], xpRequired);
            }

            if (available + Epsilon < need) return false;

            // Take from the largest excess first (ties: lowest index), so the pool drains evenly and deterministically.
            var remaining = need;
            while (remaining > Epsilon)
            {
                var donor = -1;
                double best = 0;
                for (var i = 0; i < slots.Count; i++)
                {
                    if (i == target) continue;
                    var excess = Excess(slots[i], xpRequired);
                    if (excess > best + Epsilon)
                    {
                        best = excess;
                        donor = i;
                    }
                }

                if (donor < 0) break;
                var give = best < remaining ? best : remaining;
                slots[donor].Xp -= give;
                remaining -= give;
            }

            slot.Xp = next;
            slot.Level++;
            return true;
        }

        /// <summary>
        /// Spends the pool automatically and returns the number of levels raised.
        /// <see cref="AutoInvestMode.ByFocus"/>: repeatedly raises the focused skill that is furthest behind relative
        /// to its focus ((level + 1) / focus, ties to the lower index) while the pool can pay for it; when it cannot,
        /// the XP is saved for that skill. Heroes without focus anywhere fall back to the earning skill.
        /// <see cref="AutoInvestMode.EarningSkill"/>: each skill levels from its own XP only.
        /// </summary>
        public static int AutoInvest(IList<SkillSlot> slots, Func<int, double> xpRequired, int maxLevel, AutoInvestMode mode,
            int maxRaises = 5000)
        {
            if (slots == null) throw new ArgumentNullException(nameof(slots));
            var raised = 0;
            if (mode == AutoInvestMode.ByFocus && HasFocus(slots))
            {
                while (raised < maxRaises)
                {
                    var target = PickFocusTarget(slots, maxLevel);
                    if (target < 0 || !RaiseOne(slots, target, xpRequired, maxLevel)) break;
                    raised++;
                }

                return raised;
            }

            for (var i = 0; i < slots.Count && raised < maxRaises; i++)
            {
                var slot = slots[i];
                while (raised < maxRaises && slot.Level < maxLevel && slot.Xp >= xpRequired(slot.Level + 1))
                {
                    slot.Level++;
                    raised++;
                }
            }

            return raised;
        }

        /// <summary>The focused skill furthest behind relative to its focus, or -1 if none can still rise.</summary>
        public static int PickFocusTarget(IList<SkillSlot> slots, int maxLevel)
        {
            var target = -1;
            double best = double.MaxValue;
            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot.Focus <= 0 || slot.Level >= maxLevel) continue;
                var score = (slot.Level + 1) / (double)slot.Focus;
                if (score < best - 1e-12)
                {
                    best = score;
                    target = i;
                }
            }

            return target;
        }

        private static bool HasFocus(IList<SkillSlot> slots)
        {
            for (var i = 0; i < slots.Count; i++)
            {
                if (slots[i].Focus > 0) return true;
            }

            return false;
        }
    }
}
