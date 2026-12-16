using System;
using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// Reads a hero's skills into pool slots and writes spending back through the game's own primitives:
    /// HeroDeveloper.SetSkillXp (writes the synchronised _skillXps) and HeroDeveloper.ChangeSkillLevelFromXpChange
    /// (vanilla's level-up path: sets the skill and raises HeroGainedSkill). Both are what vanilla calls when a skill
    /// levels from XP, so Coop replicates the result from the server exactly like a normal level-up. Writes happen
    /// only where <see cref="NetworkRole.IsAuthority"/> (single-player or the Coop server). The skill tree calls
    /// <see cref="TryRaise"/> / <see cref="AutoInvest"/> in single-player; in co-op the server calls the same two for a
    /// player's request (<see cref="SkillRequestServer"/>). Victory awards go in through <see cref="Deposit"/>.
    /// </summary>
    internal static class SkillPoolService
    {
        private static Action<HeroDeveloper, PropertyObject, float> _setSkillXp;
        private static Action<HeroDeveloper, SkillObject, int, bool> _changeLevel;
        private static bool _bound;

        public static bool Available
        {
            get
            {
                Bind();
                return _setSkillXp != null && _changeLevel != null;
            }
        }

        private static void Bind()
        {
            if (_bound) return;
            _bound = true;
            try
            {
                var set = AccessTools.Method(typeof(HeroDeveloper), "SetSkillXp", new[] { typeof(PropertyObject), typeof(float) });
                var change = AccessTools.Method(typeof(HeroDeveloper), "ChangeSkillLevelFromXpChange", new[] { typeof(SkillObject), typeof(int), typeof(bool) });
                if (set != null) _setSkillXp = AccessTools.MethodDelegate<Action<HeroDeveloper, PropertyObject, float>>(set);
                if (change != null) _changeLevel = AccessTools.MethodDelegate<Action<HeroDeveloper, SkillObject, int, bool>>(change);
                if (_setSkillXp == null || _changeLevel == null) Log.Warn("Skills: HeroDeveloper.SetSkillXp/ChangeSkillLevelFromXpChange not found; the skill pool cannot be spent.");
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "binding HeroDeveloper methods");
            }
        }

        /// <summary>The campaign's XP curve as the game sees it (float, like HeroDeveloper's comparisons).</summary>
        public static Func<int, double> Curve()
        {
            var model = Campaign.Current?.Models?.CharacterDevelopmentModel;
            if (model == null) return level => SkillXpCurve.XpRequired(level, false);
            return level => (float)model.GetXpRequiredForSkillLevel(level);
        }

        public static IReadOnlyList<SkillObject> AllSkills() => TaleWorlds.CampaignSystem.Extensions.Skills.All;

        public static SkillSlot[] ReadSlots(Hero hero, IReadOnlyList<SkillObject> skills)
        {
            var developer = hero.HeroDeveloper;
            var slots = new SkillSlot[skills.Count];
            for (var i = 0; i < skills.Count; i++)
            {
                var skill = skills[i];
                slots[i] = new SkillSlot(skill.StringId, hero.GetSkillValue(skill), developer?.GetSkillXp(skill) ?? 0f);
            }

            return slots;
        }

        public static double PoolOf(Hero hero)
        {
            if (hero?.HeroDeveloper == null) return 0;
            return SkillPool.Total(ReadSlots(hero, AllSkills()), Curve());
        }

        /// <summary>Raises one skill by up to <paramref name="levels"/> levels from the hero's pool. Authority only.</summary>
        public static int TryRaise(Hero hero, SkillObject skill, int levels, out string reason)
        {
            reason = null;
            if (!CanSpend(hero, out reason)) return 0;
            var skills = AllSkills();
            var index = IndexOf(skills, skill);
            if (index < 0)
            {
                reason = "Unknown skill.";
                return 0;
            }

            var slots = ReadSlots(hero, skills);
            var before = Clone(slots);
            var raised = SkillPool.Raise(slots, index, levels, Curve(), SnsCharacterDevelopmentModel.CurrentMaxLevel());
            if (raised == 0)
            {
                reason = slots[index].Level >= SnsCharacterDevelopmentModel.CurrentMaxLevel()
                    ? "Already at the maximum level."
                    : "Not enough XP in the pool.";
                return 0;
            }

            Apply(hero, skills, before, slots, true);
            Log.Debug("Skill pool: " + hero.StringId + " raised " + skill.StringId + " by " + raised + ".");
            return raised;
        }

        /// <summary>
        /// Takes <paramref name="amount"/> XP out of the hero's pool without changing any level (<see cref="SkillPool.Spend"/>:
        /// <paramref name="preferred"/>'s own excess first, then the skills with the most): the price of a second perk of
        /// a tier. Authority only. On success <paramref name="undo"/> puts the XP back, for when the perk then fails to land.
        /// </summary>
        public static bool TrySpend(Hero hero, SkillObject preferred, long amount, out Action undo, out string reason)
        {
            undo = null;
            if (!CanSpend(hero, out reason)) return false;
            var skills = AllSkills();
            var slots = ReadSlots(hero, skills);
            var before = Clone(slots);
            if (!SkillPool.Spend(slots, preferred == null ? -1 : IndexOf(skills, preferred), amount, Curve()))
            {
                reason = "Not enough XP in the pool.";
                return false;
            }

            Apply(hero, skills, before, slots, false);
            var spent = slots;
            undo = () => Apply(hero, skills, spent, before, false);
            Log.Debug("Skill pool: " + hero.StringId + " spent " + amount + " XP" + (preferred != null ? " (" + preferred.StringId + " first)" : string.Empty) + ".");
            return true;
        }

        /// <summary>How automatic spending picks skills (skills.pool.auto_pick).</summary>
        public static AutoInvestMode CurrentAutoMode()
            => Settings.Int(K.SkillsPoolAutoMode) == 1 ? AutoInvestMode.BestSkills : AutoInvestMode.EarningSkill;

        /// <summary>Spends the hero's pool automatically. Authority only; returns the number of levels raised.</summary>
        public static int AutoInvest(Hero hero, bool notify)
        {
            if (!CanSpend(hero, out _)) return 0;
            var skills = AllSkills();
            var slots = ReadSlots(hero, skills);
            var before = Clone(slots);
            var raised = SkillPool.AutoInvest(slots, Curve(), SnsCharacterDevelopmentModel.CurrentMaxLevel(), CurrentAutoMode());
            if (raised > 0)
            {
                Apply(hero, skills, before, slots, notify);
                Log.Debug("Skill pool: auto-invested " + raised + " level(s) for " + hero.StringId + ".");
            }

            return raised;
        }

        /// <summary>
        /// Puts awarded XP into the hero's skills (spread over them by level, <see cref="SkillAwards.Deposit"/>) without
        /// changing any level: it lands in the pool. Authority only; returns the XP added (0 when the hero has no pool).
        /// </summary>
        public static long Deposit(Hero hero, long xp)
        {
            if (xp <= 0 || !CanSpend(hero, out _)) return 0;
            var skills = AllSkills();
            var slots = ReadSlots(hero, skills);
            var before = Clone(slots);
            var added = SkillAwards.Deposit(slots, xp, Curve());
            if (added > 0) Apply(hero, skills, before, slots, false);
            return added;
        }

        /// <summary>
        /// Awarded XP: into the pool, or without one (skills.pool off, as in Middle-earth, where TAOM's careers take its
        /// place) into the skills the way the game adds XP, so it raises levels at once, counts for the character's level
        /// and follows attributes and focus points. <paramref name="xp"/> is the final amount: the XP multipliers, which
        /// are for XP a hero earns by using a skill, are taken out again. Authority only; returns the XP given.
        /// </summary>
        public static long Give(Hero hero, long xp)
        {
            if (Settings.On(K.SkillsPool)) return Deposit(hero, xp);
            var developer = hero?.HeroDeveloper;
            if (xp <= 0 || developer == null || !hero.IsAlive || !NetworkRole.IsAuthority) return 0;
            var multiplier = Campaign.Current.Models.GenericXpModel.GetXpMultiplier(hero);
            if (multiplier <= 0f) return 0;
            var skills = AllSkills();
            var parts = SkillAwards.SpreadByLevel(ReadSlots(hero, skills), xp);
            for (var i = 0; i < parts.Length; i++)
            {
                if (parts[i] > 0) developer.AddSkillXp(skills[i], parts[i] / multiplier);
            }

            return xp;
        }

        public static bool CanSpend(Hero hero, out string reason)
        {
            reason = null;
            if (hero?.HeroDeveloper == null || !hero.IsAlive)
            {
                reason = "No hero selected.";
                return false;
            }

            if (!Settings.On(K.SkillsPool))
            {
                reason = "The skill XP pool is switched off in the settings.";
                return false;
            }

            if (!NetworkRole.IsAuthority)
            {
                reason = "In co-op the host spends the pool (your requests go to it from the skill tree).";
                return false;
            }

            if (!Available)
            {
                reason = "This game version does not expose the skill XP methods the pool needs (see the log).";
                return false;
            }

            return true;
        }

        private static void Apply(Hero hero, IReadOnlyList<SkillObject> skills, SkillSlot[] before, SkillSlot[] after, bool notify)
        {
            var developer = hero.HeroDeveloper;
            for (var i = 0; i < skills.Count; i++)
            {
                if (Math.Abs(after[i].Xp - before[i].Xp) > 0.001) _setSkillXp(developer, skills[i], (float)after[i].Xp);
            }

            for (var i = 0; i < skills.Count; i++)
            {
                var change = after[i].Level - before[i].Level;
                if (change > 0) _changeLevel(developer, skills[i], change, notify);
            }
        }

        /// <summary>
        /// "+N levels" for a pooled hero (character creation, education, cheats): grants the levels at the curve's
        /// cost on top of the XP the skill already holds, so the pool keeps what it had. Returns false when the
        /// caller should fall back to the vanilla method.
        /// </summary>
        public static bool GrantLevels(HeroDeveloper developer, SkillObject skill, int changeAmount, bool shouldNotify)
        {
            if (!Available) return false;
            var hero = developer.Hero;
            var current = hero.GetSkillValue(skill);
            var target = Math.Min(current + changeAmount, SnsCharacterDevelopmentModel.CurrentMaxLevel());
            if (target <= current) return true; // at the cap: nothing to grant (vanilla would not raise it either)
            var curve = Curve();
            var floor = curve(current);
            var xp = developer.GetSkillXp(skill);
            var newXp = Math.Max(xp, floor) + (curve(target) - floor);
            _setSkillXp(developer, skill, (float)newXp);
            _changeLevel(developer, skill, target - current, shouldNotify);
            return true;
        }

        private static SkillSlot[] Clone(SkillSlot[] slots)
        {
            var copy = new SkillSlot[slots.Length];
            for (var i = 0; i < slots.Length; i++) copy[i] = slots[i].Clone();
            return copy;
        }

        private static int IndexOf(IReadOnlyList<SkillObject> skills, SkillObject skill)
        {
            for (var i = 0; i < skills.Count; i++)
            {
                if (skills[i] == skill) return i;
            }

            return -1;
        }
    }
}
