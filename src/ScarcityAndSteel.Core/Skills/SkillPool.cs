using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Skills
{
    /// <summary>One skill of one hero as the pool sees it: current level and the cumulative XP held in that skill.</summary>
    public sealed class SkillSlot
    {
        public SkillSlot(string id, int level, double xp)
        {
            Id = id;
            Level = level;
            Xp = xp;
        }

        public string Id { get; }
        public int Level { get; set; }
        public double Xp { get; set; }

        public SkillSlot Clone() => new SkillSlot(Id, Level, Xp);

        public override string ToString() => Id + " L" + Level + " xp " + Xp.ToString("0.##");
    }

    /// <summary>
    /// How a hero's pool is spent automatically (companions and family, or everyone in co-op without manual spending).
    /// Attribute and focus points play no part: with the skill tree they no longer affect anything.
    /// </summary>
    public enum AutoInvestMode
    {
        /// <summary>Every skill levels from the XP it earned itself (vanilla-like, nothing moves between skills).</summary>
        EarningSkill = 0,

        /// <summary>
        /// The whole pool goes to the hero's <see cref="SkillPool.BestSkillsCount"/> best skills (highest levels, ties to
        /// the catalogue order), the lowest of them first, so a companion keeps sharpening what they are already good at.
        /// </summary>
        BestSkills = 1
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
        /// <summary>How many of a hero's best skills <see cref="AutoInvestMode.BestSkills"/> feeds.</summary>
        public const int BestSkillsCount = 3;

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
            => CostToReach(slot, slot.Level + 1, xpRequired);

        /// <summary>
        /// XP the pool must provide to raise the slot to <paramref name="targetLevel"/>: the curve's value there minus
        /// what the skill already holds (a deficit below its current level is forgiven, as <see cref="Raise"/> does).
        /// 0 when the slot is already there.
        /// </summary>
        public static double CostToReach(SkillSlot slot, int targetLevel, Func<int, double> xpRequired)
        {
            if (targetLevel <= slot.Level) return 0;
            var floor = xpRequired(slot.Level);
            var have = slot.Xp > floor ? slot.Xp : floor;
            var need = xpRequired(targetLevel) - have;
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
            => CanReach(slots, target, slots[target].Level + 1, xpRequired, maxLevel);

        /// <summary>
        /// True if the pool pays for raising slot <paramref name="target"/> all the way to <paramref name="targetLevel"/>
        /// (above its current level, at most <paramref name="maxLevel"/>). Same total as <see cref="Raise"/> would move.
        /// </summary>
        public static bool CanReach(IReadOnlyList<SkillSlot> slots, int target, int targetLevel, Func<int, double> xpRequired, int maxLevel)
        {
            var slot = slots[target];
            if (targetLevel <= slot.Level || targetLevel > maxLevel) return false;
            var need = CostToReach(slot, targetLevel, xpRequired);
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
        /// Takes <paramref name="amount"/> XP out of the pool without raising anything (what a second perk of a tier
        /// costs): first from slot <paramref name="preferred"/>'s own excess (-1: none preferred), then from the skills
        /// with the most excess (ties: lowest index). Levels never change and no skill gives more than its excess.
        /// Returns false and changes nothing when the pool holds less than the amount; true (nothing taken) for an
        /// amount of 0 or less.
        /// </summary>
        public static bool Spend(IList<SkillSlot> slots, int preferred, double amount, Func<int, double> xpRequired)
        {
            if (slots == null) throw new ArgumentNullException(nameof(slots));
            if (xpRequired == null) throw new ArgumentNullException(nameof(xpRequired));
            if (double.IsNaN(amount)) return false;
            if (amount <= 0) return true;

            double total = 0;
            for (var i = 0; i < slots.Count; i++) total += Excess(slots[i], xpRequired);
            if (total + Epsilon < amount) return false;

            var remaining = amount;
            if (preferred >= 0 && preferred < slots.Count)
            {
                var own = Excess(slots[preferred], xpRequired);
                var take = own < remaining ? own : remaining;
                slots[preferred].Xp -= take;
                remaining -= take;
            }

            while (remaining > Epsilon)
            {
                var donor = -1;
                double best = 0;
                for (var i = 0; i < slots.Count; i++)
                {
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

            return true;
        }

        /// <summary>
        /// Spends the pool automatically and returns the number of levels raised.
        /// <see cref="AutoInvestMode.EarningSkill"/>: each skill levels from its own XP only.
        /// <see cref="AutoInvestMode.BestSkills"/>: repeatedly raises the lowest of the hero's
        /// <see cref="BestSkillsCount"/> best skills below the cap while the pool can pay for it; when it cannot, the
        /// XP is saved for that skill.
        /// </summary>
        public static int AutoInvest(IList<SkillSlot> slots, Func<int, double> xpRequired, int maxLevel, AutoInvestMode mode,
            int maxRaises = 5000)
        {
            if (slots == null) throw new ArgumentNullException(nameof(slots));
            var raised = 0;
            if (mode == AutoInvestMode.BestSkills)
            {
                while (raised < maxRaises)
                {
                    var target = PickBestSkillsTarget(slots, maxLevel, BestSkillsCount);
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

        /// <summary>
        /// Among the <paramref name="count"/> best skills below the cap (highest level first, ties to the lower index),
        /// the one with the lowest level (ties to the lower index); -1 if every skill is at the cap.
        /// </summary>
        public static int PickBestSkillsTarget(IList<SkillSlot> slots, int maxLevel, int count)
        {
            if (slots == null || count <= 0) return -1;
            var chosen = new List<int>(count);
            while (chosen.Count < count)
            {
                var best = -1;
                for (var i = 0; i < slots.Count; i++)
                {
                    if (slots[i].Level >= maxLevel || chosen.Contains(i)) continue;
                    if (best < 0 || slots[i].Level > slots[best].Level) best = i;
                }

                if (best < 0) break;
                chosen.Add(best);
            }

            var target = -1;
            foreach (var i in chosen)
            {
                if (target < 0 || slots[i].Level < slots[target].Level || (slots[i].Level == slots[target].Level && i < target)) target = i;
            }

            return target;
        }
    }
}
