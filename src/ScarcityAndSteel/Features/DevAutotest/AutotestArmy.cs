using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    internal enum TestTroopKind
    {
        Infantry,
        Archer,
        Crossbowman,
        Lancer,
        HorseArcher
    }

    /// <summary>
    /// The mixed army of the battle smoke test: troops from the regular troop trees of every main culture, sorted by
    /// their battle equipment into infantry, archers, crossbowmen, lancers (mounted, with a couchable lance) and horse
    /// archers. Every equipment set of a troop must agree on its kind, so every spawned agent really is that kind.
    /// </summary>
    internal sealed class AutotestArmy
    {
        /// <summary>Men of each kind (indexed by <see cref="TestTroopKind"/>) in the player's army.</summary>
        private static readonly int[] PlayerMen = { 120, 60, 50, 60, 50 };

        /// <summary>Lowest tier picked for each kind (lower tiers only when a kind has nothing better).</summary>
        private static readonly int[] PreferredMinTier = { 3, 3, 3, 4, 3 };

        private static readonly string[] KindNames = { "infantry", "archers", "crossbowmen", "lancers", "horse archers" };

        /// <summary>The opponents get this share of every kind, so the player's side should normally win.</summary>
        public const float EnemyShare = 0.75f;

        private const ItemObject.ItemUsageSetFlags CouchFlags =
            ItemObject.ItemUsageSetFlags.RequiresMount | ItemObject.ItemUsageSetFlags.PassiveUsage;

        private static bool _couchFallbackLogged;

        private readonly List<CharacterObject>[] _troops;

        private AutotestArmy(List<CharacterObject>[] troops)
        {
            _troops = troops;
        }

        private static int KindCount => PlayerMen.Length;

        public bool IsEmpty => _troops.All(t => t.Count == 0);

        public IEnumerable<CharacterObject> Troops(TestTroopKind kind) => _troops[(int)kind];

        /// <summary>Kinds without any troop, or null when every kind is present.</summary>
        public string MissingKinds
        {
            get
            {
                var missing = Enumerable.Range(0, KindCount).Where(k => _troops[k].Count == 0).Select(k => KindNames[k]).ToList();
                return missing.Count == 0 ? null : string.Join(", ", missing);
            }
        }

        public static AutotestArmy Pick()
        {
            var found = new List<CharacterObject>[KindCount];
            for (var k = 0; k < KindCount; k++) found[k] = new List<CharacterObject>();

            var seen = new HashSet<CharacterObject>();
            var cultures = Kingdom.All.Select(k => k.Culture).Where(c => c != null).Distinct()
                .OrderBy(c => c.StringId, StringComparer.Ordinal).ToList();
            foreach (var culture in cultures)
            {
                var queue = new Queue<CharacterObject>();
                if (culture.BasicTroop != null) queue.Enqueue(culture.BasicTroop);
                if (culture.EliteBasicTroop != null) queue.Enqueue(culture.EliteBasicTroop);
                while (queue.Count > 0)
                {
                    var troop = queue.Dequeue();
                    if (troop == null || troop.IsHero || !seen.Add(troop)) continue;
                    var kind = Classify(troop);
                    if (kind.HasValue) found[(int)kind.Value].Add(troop);
                    if (troop.UpgradeTargets == null) continue;
                    foreach (var next in troop.UpgradeTargets) queue.Enqueue(next);
                }
            }

            var picked = new List<CharacterObject>[KindCount];
            for (var k = 0; k < KindCount; k++)
            {
                var min = PreferredMinTier[k];
                var seasoned = found[k].Where(t => t.Tier >= min).ToList();
                picked[k] = seasoned.Count > 0 ? seasoned : found[k];
            }

            return new AutotestArmy(picked);
        }

        /// <summary>Adds <paramref name="share"/> of the army to the roster, spread evenly over the picked troops.</summary>
        public int AddTo(TroopRoster roster, float share)
        {
            var total = 0;
            for (var k = 0; k < KindCount; k++)
            {
                var troops = _troops[k];
                if (troops.Count == 0) continue;
                var men = (int)Math.Round(PlayerMen[k] * share);
                for (var i = 0; i < troops.Count; i++)
                {
                    var n = men / troops.Count + (i < men % troops.Count ? 1 : 0);
                    if (n <= 0) continue;
                    roster.AddToCounts(troops[i], n);
                    total += n;
                }
            }

            return total;
        }

        public string Describe()
        {
            var parts = new List<string>();
            for (var k = 0; k < KindCount; k++)
            {
                var troops = _troops[k];
                var cultures = troops.Select(t => t.Culture?.StringId ?? "?").Distinct().Count();
                parts.Add(KindNames[k] + " " + PlayerMen[k] + " from " + troops.Count + " troop types (" + cultures + " cultures, tier " +
                          (troops.Count == 0 ? "-" : troops.Min(t => t.Tier) + "-" + troops.Max(t => t.Tier)) + ")");
            }

            return string.Join(", ", parts);
        }

        /// <summary>
        /// A hostile party with <paramref name="roster"/> next to the player's party: a custom party of a bandit clan
        /// (bandits are at war with everyone), homed at the nearest town and kept from making its own decisions.
        /// </summary>
        public static MobileParty SpawnOpponents(MobileParty main, TroopRoster roster, out string clanId)
        {
            if (AutotestAshen.Requested) return AutotestAshen.SpawnOpponents(main, roster.TotalManCount, out clanId);
            var clan = Clan.BanditFactions.FirstOrDefault(c => c.StringId == "looters") ??
                       Clan.BanditFactions.FirstOrDefault(c => !c.IsEliminated);
            clanId = clan?.StringId ?? "none";
            if (clan == null) return null;
            var home = Settlement.All.Where(s => s.IsTown).OrderBy(s => s.GatePosition.DistanceSquared(main.Position)).FirstOrDefault();
            var party = CustomPartyComponent.CreateCustomPartyWithTroopRoster(main.Position, 1f, home,
                new TextObject("{=!}Autotest opponents"), clan, roster, TroopRoster.CreateDummyTroopRoster(), null);
            if (party == null) return null;
            party.Ai.SetDoNotMakeNewDecisions(true);
            party.IgnoreByOtherPartiesTill(CampaignTime.DaysFromNow(1));
            return party;
        }

        private static TestTroopKind? Classify(CharacterObject troop)
        {
            TestTroopKind? kind = null;
            var any = false;
            foreach (var equipment in troop.BattleEquipments)
            {
                if (equipment == null) continue;
                any = true;
                var k = Classify(equipment);
                if (!k.HasValue || (kind.HasValue && kind.Value != k.Value)) return null;
                kind = k;
            }

            return any ? kind : null;
        }

        private static TestTroopKind? Classify(Equipment equipment)
        {
            bool bow = false, crossbow = false, couch = false, melee = false;
            for (var i = EquipmentIndex.Weapon0; i <= EquipmentIndex.Weapon3; i++)
            {
                var item = equipment[i].Item;
                if (item == null) continue;
                if (item.ItemType == ItemObject.ItemTypeEnum.Bow) bow = true;
                else if (item.ItemType == ItemObject.ItemTypeEnum.Crossbow) crossbow = true;
                if (item.PrimaryWeapon != null && item.PrimaryWeapon.IsMeleeWeapon) melee = true;
                if (!couch && IsCouchable(item)) couch = true;
            }

            if (!equipment.Horse.IsEmpty)
            {
                if (bow) return TestTroopKind.HorseArcher;
                if (couch && !crossbow) return TestTroopKind.Lancer;
                return null;
            }

            if (crossbow) return TestTroopKind.Crossbowman;
            if (bow) return TestTroopKind.Archer;
            return melee ? TestTroopKind.Infantry : (TestTroopKind?)null;
        }

        /// <summary>A weapon with a usage that requires a mount and is passive: the game's couched lance.</summary>
        private static bool IsCouchable(ItemObject item)
        {
            var weapons = item.Weapons;
            if (weapons == null) return false;
            foreach (var weapon in weapons)
            {
                var usage = weapon?.ItemUsage;
                if (string.IsNullOrEmpty(usage)) continue;
                try
                {
                    if ((MBItem.GetItemUsageSetFlags(usage) & CouchFlags) == CouchFlags) return true;
                }
                catch (Exception ex)
                {
                    if (!_couchFallbackLogged)
                    {
                        _couchFallbackLogged = true;
                        Log.Warn("[autotest] item usage flags are not available (" + ex.Message + "); recognising lances by their usage name.");
                    }

                    if (usage.IndexOf("couch", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
            }

            return false;
        }

        /// <summary>True when the agent carries a weapon it can couch (same test as the game's couch-lance input).</summary>
        public static bool HasCouchableLance(Agent agent)
        {
            var equipment = agent?.Equipment;
            if (equipment == null) return false;
            for (var i = EquipmentIndex.Weapon0; i <= EquipmentIndex.Weapon3; i++)
            {
                var weapon = equipment[i];
                if (!weapon.IsEmpty && weapon.HasAnyUsageWithItemUsageSetFlags(CouchFlags)) return true;
            }

            return false;
        }
    }

    /// <summary>
    /// The regular troops and prisoners of a party, to put it back as it was after the test battles (heroes are left
    /// alone). Troops come back without their experience, which a fresh campaign's party does not have yet anyway.
    /// </summary>
    internal sealed class RosterSnapshot
    {
        private readonly List<Entry> _members = new List<Entry>();
        private readonly List<Entry> _prisoners = new List<Entry>();

        public static RosterSnapshot Take(MobileParty party)
        {
            var snapshot = new RosterSnapshot();
            Copy(party.MemberRoster, snapshot._members);
            Copy(party.PrisonRoster, snapshot._prisoners);
            return snapshot;
        }

        /// <summary>Puts the party's regular troops and prisoners back; returns the number of men taken away.</summary>
        public int Restore(MobileParty party) => Reset(party.MemberRoster, _members) + Reset(party.PrisonRoster, _prisoners);

        private static void Copy(TroopRoster roster, List<Entry> into)
        {
            for (var i = 0; i < roster.Count; i++)
            {
                var e = roster.GetElementCopyAtIndex(i);
                if (e.Character == null || e.Character.IsHero) continue;
                into.Add(new Entry(e.Character, e.Number, e.WoundedNumber));
            }
        }

        private static int Reset(TroopRoster roster, List<Entry> original)
        {
            var removed = 0;
            for (var i = roster.Count - 1; i >= 0; i--)
            {
                var e = roster.GetElementCopyAtIndex(i);
                if (e.Character == null || e.Character.IsHero) continue;
                removed += e.Number;
                roster.AddToCounts(e.Character, -e.Number, false, -e.WoundedNumber);
            }

            foreach (var o in original)
            {
                roster.AddToCounts(o.Troop, o.Number, false, o.Wounded);
                removed -= o.Number;
            }

            return removed;
        }

        private readonly struct Entry
        {
            public readonly CharacterObject Troop;
            public readonly int Number;
            public readonly int Wounded;

            public Entry(CharacterObject troop, int number, int wounded)
            {
                Troop = troop;
                Number = number;
                Wounded = wounded;
            }
        }
    }
}
