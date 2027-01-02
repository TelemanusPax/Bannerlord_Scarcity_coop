using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Settings;

namespace ScarcityAndSteel.Core.Army
{
    /// <summary>Troop roles used by the army templates. Order matters: it indexes composition arrays.</summary>
    public enum TroopRole
    {
        Infantry = 0,
        Archer = 1,
        Crossbow = 2,
        Cavalry = 3,
        HorseArcher = 4
    }

    /// <summary>
    /// One culture army template (spec section 5): preferred shares of a 100-troop army and the battle tactics that
    /// go with it. Shared by the campaign side (recruit preferences, recruit rarity) and the mission side (tactics).
    /// </summary>
    public sealed class ArmyTemplate
    {
        private readonly double[] _shares;

        internal ArmyTemplate(string id, string cultureId, string name, int infantry, int archers, int crossbows,
            int cavalry, int horseArchers, string tactics)
        {
            Id = id;
            CultureId = cultureId;
            Name = name;
            Tactics = tactics;
            var total = infantry + archers + crossbows + cavalry + horseArchers;
            if (total != 100) throw new ArgumentException("Template " + id + " shares add up to " + total + ", not 100.");
            _shares = new[] { infantry / 100d, archers / 100d, crossbows / 100d, cavalry / 100d, horseArchers / 100d };
        }

        public string Id { get; }
        public string CultureId { get; }
        public string Name { get; }

        /// <summary>The spec's description of how the commander fights with this template.</summary>
        public string Tactics { get; }

        /// <summary>Shares indexed by <see cref="TroopRole"/>; they sum to 1.</summary>
        public IReadOnlyList<double> Shares => _shares;

        public double Share(TroopRole role) => _shares[(int)role];

        public override string ToString() => Name;
    }

    /// <summary>
    /// The army templates of the world this game plays in: Calradia's below, Middle-earth's in
    /// ArmyTemplates.MiddleEarth.cs. A culture without templates keeps the game's behaviour.
    /// </summary>
    public static partial class ArmyTemplates
    {
        public const int RoleCount = 5;

        private static readonly ArmyTemplate[] Calradia =
        {
            new ArmyTemplate("empire_legion", "empire", "Imperial Legion", 65, 15, 10, 10, 0,
                "Infantry shield wall absorbs charges; archers and crossbows behind; cavalry flanks or intercepts enemy cavalry."),
            new ArmyTemplate("empire_cataphract", "empire", "Imperial Cataphract Support", 45, 15, 10, 30, 0,
                "Defensive infantry line with ranged support behind; cataphracts make repeated concentrated charges on exposed flanks and rear."),
            new ArmyTemplate("khuzait_horde", "khuzait", "Horse Archer Horde", 0, 0, 0, 20, 80,
                "Horse archers stay mobile, firing and avoiding contact; melee cavalry punishes isolated or weakened units."),
            new ArmyTemplate("khuzait_mounted", "khuzait", "Khuzait Mounted Army", 30, 0, 0, 10, 60,
                "Horse archers draw enemies out of formation and tire them; then a massed cavalry charge hits disorganised infantry or exposed ranged units."),
            new ArmyTemplate("vlandia_knights", "vlandia", "Vlandian Knight Army", 15, 5, 10, 70, 0,
                "Knights kept together as a shock force; infantry pins while cavalry repeatedly charges flanks and rear."),
            new ArmyTemplate("vlandia_combined", "vlandia", "Vlandian Combined Arms", 30, 10, 30, 30, 0,
                "Crossbow firing line behind infantry; cavalry commits against formations weakened by sustained fire."),
            new ArmyTemplate("sturgia_shieldwall", "sturgia", "Sturgian Shield Wall", 75, 20, 0, 5, 0,
                "Infantry advances in a shield wall to absorb missiles and charges; archers fire from behind; cavalry guards the flanks."),
            new ArmyTemplate("sturgia_shock", "sturgia", "Sturgian Shock Army", 60, 5, 0, 35, 0,
                "Infantry engages and disrupts the line; cavalry and shock infantry break weakened sections with concentrated assaults."),
            new ArmyTemplate("battania_fian", "battania", "Fian Champion Army", 20, 70, 0, 10, 0,
                "Fian Champions on high ground with infantry screening them, maximising longbow range and damage; cavalry intercepts threats."),
            new ArmyTemplate("battania_infantry", "battania", "Battanian Infantry Support", 50, 40, 0, 10, 0,
                "Infantry holds a defensive line while Fians fire; infantry advances once the enemy is weakened."),
            new ArmyTemplate("aserai_cavalry", "aserai", "Aserai Cavalry Army", 15, 10, 0, 50, 25,
                "Horse archers harass and disrupt; melee cavalry manoeuvres for coordinated flank and rear charges."),
            new ArmyTemplate("aserai_combined", "aserai", "Aserai Combined Arms", 35, 25, 0, 25, 15,
                "Infantry in the centre with archers behind; cavalry on the flanks exploits openings; horse archers harass and disrupt positioning."),
            // War Sails' people; without it no clan or town has this culture. They have no cavalry and no crossbows at all.
            new ArmyTemplate("nord_shieldwall", "nord", "Nord Shield Wall", 70, 30, 0, 0, 0,
                "Infantry advances in a shield wall to absorb missiles and charges; archers fire from behind."),
            new ArmyTemplate("nord_raiders", "nord", "Nord Raiding Host", 85, 15, 0, 0, 0,
                "Infantry closes early and breaks the line with axes; a few archers cover the approach.")
        };

        private static IReadOnlyList<ArmyTemplate> _current = Calradia;

        /// <summary>This world's templates.</summary>
        public static IReadOnlyList<ArmyTemplate> All => _current;

        /// <summary>Once, at module load, when the world is known.</summary>
        public static void Use(Edition edition) => _current = Of(edition);

        public static IReadOnlyList<ArmyTemplate> Of(Edition edition) => ReferenceEquals(edition, Edition.MiddleEarth) ? MiddleEarth : Calradia;

        public static ArmyTemplate Find(string templateId)
        {
            foreach (var t in _current)
            {
                if (string.Equals(t.Id, templateId, StringComparison.Ordinal)) return t;
            }

            return null;
        }

        /// <summary>Templates for a culture StringId (e.g. "empire"); empty for cultures without templates.</summary>
        public static IReadOnlyList<ArmyTemplate> ForCulture(string cultureId)
        {
            var list = new List<ArmyTemplate>(2);
            if (cultureId == null) return list;
            foreach (var t in _current)
            {
                if (string.Equals(t.CultureId, cultureId, StringComparison.OrdinalIgnoreCase)) list.Add(t);
            }

            return list;
        }

        /// <summary>
        /// Deterministic choice between a culture's templates from a stable key (for example a clan's StringId), so
        /// every machine and every session picks the same doctrine for the same commander. Null if the culture has
        /// no templates.
        /// </summary>
        public static ArmyTemplate ChooseFor(string cultureId, string stableKey)
        {
            var options = ForCulture(cultureId);
            if (options.Count == 0) return null;
            return options[(int)(StableHash(stableKey ?? string.Empty) % (uint)options.Count)];
        }

        /// <summary>The culture template nearest (L1 distance) to an actual composition.</summary>
        public static ArmyTemplate Closest(string cultureId, IReadOnlyList<double> composition)
        {
            ArmyTemplate best = null;
            var bestDistance = double.MaxValue;
            foreach (var t in ForCulture(cultureId))
            {
                var d = Distance(t, composition);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = t;
                }
            }

            return best;
        }

        /// <summary>
        /// L1 distance between a template and a composition (counts or shares; it is normalised first). 0 = identical,
        /// 2 = nothing in common.
        /// </summary>
        public static double Distance(ArmyTemplate template, IReadOnlyList<double> composition)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            var shares = Normalise(composition);
            var d = 0d;
            for (var i = 0; i < RoleCount; i++) d += Math.Abs(template.Shares[i] - shares[i]);
            return d;
        }

        public static double[] Normalise(IReadOnlyList<double> composition)
        {
            var result = new double[RoleCount];
            if (composition == null) return result;
            var total = 0d;
            for (var i = 0; i < RoleCount && i < composition.Count; i++) total += Math.Max(0, composition[i]);
            if (total <= 0) return result;
            for (var i = 0; i < RoleCount && i < composition.Count; i++) result[i] = Math.Max(0, composition[i]) / total;
            return result;
        }

        /// <summary>FNV-1a 32-bit; stable across runs, machines and .NET versions (unlike string.GetHashCode).</summary>
        public static uint StableHash(string text)
        {
            var hash = 2166136261u;
            foreach (var ch in text)
            {
                hash ^= ch;
                hash *= 16777619u;
            }

            return hash;
        }
    }
}
