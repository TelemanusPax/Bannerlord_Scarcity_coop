using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Army;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.CultureArmies
{
    /// <summary>
    /// The game's troop trees as a <see cref="TroopGraph"/>, built lazily from the running campaign's characters and
    /// rebuilt for each campaign. A troop's role comes from its tree: its upgrade targets, down to the troops at the
    /// end of the line, and each of those troops' default formation (crossbowmen told apart by their weapon).
    /// Thread-safe.
    /// </summary>
    internal static class TroopCatalog
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, CharacterObject> Characters = new Dictionary<string, CharacterObject>(StringComparer.Ordinal);
        private static Campaign _campaign;
        private static TroopGraph _graph = new TroopGraph();
        private static List<CultureObject> _mainCultures;

        /// <summary>Share of each role among the troops this one can become (sums to 1), or null.</summary>
        public static double[] RoleVector(CharacterObject troop)
        {
            if (troop == null || string.IsNullOrEmpty(troop.StringId)) return null;
            lock (Gate)
            {
                EnsureCampaign();
                Add(troop);
                return _graph.RoleVector(troop.StringId);
            }
        }

        /// <summary>
        /// Noble (elite line) share of a culture's recruits that brings its recruit pool closest to the average of its
        /// two templates, within the settings' limits; NaN for a culture without templates or recruit lines.
        /// </summary>
        public static double EliteShare(CultureObject culture, double min, double max)
        {
            var target = culture == null ? null : RecruitMix.TemplateMean(culture.StringId);
            if (target == null) return double.NaN;
            var basic = RoleVector(culture.BasicTroop);
            var elite = RoleVector(culture.EliteBasicTroop);
            if (basic == null || elite == null) return double.NaN;
            return RecruitMix.OptimalEliteShare(basic, elite, target, min, max);
        }

        /// <summary>
        /// The recruit of <paramref name="culture"/> that stands in for <paramref name="troop"/> when the troop belongs
        /// to another main culture's basic or noble line: the same line of the new culture, up to the same tier,
        /// toward the closest role. Null when no conversion applies (already this culture's, or not a recruit line).
        /// </summary>
        public static CharacterObject ConvertToCulture(CharacterObject troop, CultureObject culture)
        {
            if (troop == null || culture == null || troop.IsHero || culture.BasicTroop == null) return null;
            lock (Gate)
            {
                EnsureCampaign();
                if (InLine(troop, culture.BasicTroop) || InLine(troop, culture.EliteBasicTroop)) return null;
                foreach (var other in MainCultures())
                {
                    if (other == culture) continue;
                    CharacterObject newRoot = null;
                    if (InLine(troop, other.BasicTroop)) newRoot = culture.BasicTroop;
                    else if (InLine(troop, other.EliteBasicTroop)) newRoot = culture.EliteBasicTroop ?? culture.BasicTroop;
                    if (newRoot == null) continue;
                    Add(newRoot);
                    var id = _graph.Equivalent(troop.StringId, newRoot.StringId);
                    return id != null && Characters.TryGetValue(id, out var result) ? result : null;
                }

                return null;
            }
        }

        private static bool InLine(CharacterObject troop, CharacterObject root)
        {
            if (root == null || string.IsNullOrEmpty(root.StringId)) return false;
            Add(root);
            return _graph.IsInLine(troop.StringId, root.StringId);
        }

        private static void EnsureCampaign()
        {
            var campaign = Campaign.Current;
            if (!ReferenceEquals(campaign, _campaign)) Start(campaign);
        }

        private static void Start(Campaign campaign)
        {
            _campaign = campaign;
            _graph = new TroopGraph();
            Characters.Clear();
            _mainCultures = null;
        }

        /// <summary>At the campaign's end, so nothing of it stays in memory (DECISIONS PF5).</summary>
        internal static void Forget()
        {
            lock (Gate) Start(null);
        }

        private static List<CultureObject> MainCultures()
        {
            if (_mainCultures != null) return _mainCultures;
            var list = new List<CultureObject>();
            var all = MBObjectManager.Instance?.GetObjectTypeList<CultureObject>();
            if (all != null)
            {
                foreach (var c in all)
                {
                    if (c != null && c.IsMainCulture && c.BasicTroop != null) list.Add(c);
                }
            }

            list.Sort((a, b) => string.CompareOrdinal(a.StringId, b.StringId));
            _mainCultures = list;
            return list;
        }

        /// <summary>Adds a troop and everything it can upgrade into.</summary>
        private static void Add(CharacterObject root)
        {
            if (root == null || string.IsNullOrEmpty(root.StringId) || _graph.Contains(root.StringId)) return;
            var added = new List<CharacterObject>();
            var stack = new Stack<CharacterObject>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                if (c == null || string.IsNullOrEmpty(c.StringId) || _graph.Contains(c.StringId)) continue;
                _graph.AddTroop(c.StringId, c.Tier, OwnRole(c));
                Characters[c.StringId] = c;
                added.Add(c);
                var targets = c.UpgradeTargets;
                if (targets == null) continue;
                foreach (var t in targets)
                {
                    if (t != null) stack.Push(t);
                }
            }

            foreach (var c in added)
            {
                var targets = c.UpgradeTargets;
                if (targets == null) continue;
                foreach (var t in targets)
                {
                    if (t != null) _graph.AddUpgrade(c.StringId, t.StringId);
                }
            }
        }

        /// <summary>The role of a troop by itself (used for the troops at the end of a line).</summary>
        private static TroopRole OwnRole(CharacterObject c)
        {
            switch (c.DefaultFormationClass)
            {
                case FormationClass.Infantry:
                case FormationClass.HeavyInfantry:
                case FormationClass.Skirmisher:
                    return TroopRole.Infantry;
                case FormationClass.Ranged:
                    return HasCrossbow(c) ? TroopRole.Crossbow : TroopRole.Archer;
                case FormationClass.Cavalry:
                case FormationClass.LightCavalry:
                case FormationClass.HeavyCavalry:
                    return TroopRole.Cavalry;
                case FormationClass.HorseArcher:
                    return TroopRole.HorseArcher;
            }

            if (c.IsMounted) return c.IsRanged ? TroopRole.HorseArcher : TroopRole.Cavalry;
            if (c.IsRanged) return HasCrossbow(c) ? TroopRole.Crossbow : TroopRole.Archer;
            return TroopRole.Infantry;
        }

        private static bool HasCrossbow(CharacterObject c)
        {
            var equipment = c.FirstBattleEquipment;
            return equipment != null && equipment.HasWeaponOfClass(WeaponClass.Crossbow);
        }
    }
}
