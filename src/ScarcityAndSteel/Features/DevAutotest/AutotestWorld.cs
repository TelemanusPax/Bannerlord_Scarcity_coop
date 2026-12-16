using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using ScarcityAndSteel.Core.Army;
using ScarcityAndSteel.Features.CultureArmies;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_world: describes the world a campaign started in, in sns_world.txt beside the log: its peoples and their
    /// troop trees, kingdoms and clans, how many men live where, which class of which mod answers each of the game's rules,
    /// and which game methods this mod patches together with another one. This is how the mod is fitted to a world somebody
    /// else made, like Middle-earth's, and checked again when that mod has a new version.
    /// </summary>
    internal static class AutotestWorld
    {
        internal static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_world");

        private static readonly string[] RoleNames = { "inf", "arch", "xbow", "cav", "ha" };

        internal static void Report()
        {
            if (!Requested) return;
            var path = Path.Combine(Path.GetDirectoryName(Log.FilePath) ?? ".", "sns_world.txt");
            var text = new StringBuilder();
            Section(text, "edition", Edition);
            Section(text, "peoples", Cultures);
            Section(text, "troop trees", Trees);
            Section(text, "kingdoms", Kingdoms);
            Section(text, "clans without a kingdom", LooseClans);
            Section(text, "settlements and notables", Notables);
            Section(text, "lord parties by clan tier", PartySizes);
            Section(text, "skills", Skills);
            Section(text, "rules (last one answers)", Models);
            Section(text, "methods patched by this mod and another", SharedPatches);
            Section(text, "patches of the other mods that can skip the game's method", SkippingPatches);
            File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
            Log.Info("[autotest] world report: " + path + " (" + text.Length + " characters).");
        }

        private static void Section(StringBuilder text, string title, Action<StringBuilder> write)
        {
            text.Append("== ").Append(title).AppendLine();
            try
            {
                write(text);
            }
            catch (Exception ex)
            {
                text.Append("FAILED: ").AppendLine(ex.ToString());
                Log.Error("dev.autotest", ex, "world report: " + title);
            }

            text.AppendLine();
        }

        private static void Edition(StringBuilder text)
        {
            text.Append("edition ").Append(GameWorld.Edition.Id).Append(", day ").AppendLine(Number(CampaignTime.Now.ToDays));
            foreach (var module in TaleWorlds.ModuleManager.ModuleHelper.GetActiveModules())
                text.Append("  ").Append(module.Id).Append(' ').AppendLine(module.Version.ToString());
        }

        // ------------------------------------------------------------------ people

        private static List<CultureObject> AllCultures() => MBObjectManager.Instance.GetObjectTypeList<CultureObject>()
            .Where(c => c != null).OrderBy(c => c.StringId, StringComparer.Ordinal).ToList();

        private static void Cultures(StringBuilder text)
        {
            foreach (var culture in AllCultures())
            {
                var homes = Settlement.All.Where(s => s.Culture == culture).ToList();
                text.Append(culture.StringId).Append(" \"").Append(culture.Name).Append('"')
                    .Append(culture.IsMainCulture ? ", main" : string.Empty).Append(culture.IsBandit ? ", bandit" : string.Empty)
                    .Append(culture.CanHaveSettlement ? ", settles" : string.Empty)
                    .Append("; kingdoms ").Append(List(Kingdom.All.Where(k => k.Culture == culture).Select(k => k.StringId)))
                    .Append("; towns ").Append(homes.Count(s => s.IsTown)).Append(", castles ").Append(homes.Count(s => s.IsCastle))
                    .Append(", villages ").Append(homes.Count(s => s.IsVillage))
                    .Append("; basic ").Append(culture.BasicTroop?.StringId ?? "-").Append(' ').Append(Roles(TroopCatalog.RoleVector(culture.BasicTroop)))
                    .Append("; elite ").Append(culture.EliteBasicTroop?.StringId ?? "-").Append(' ').Append(Roles(TroopCatalog.RoleVector(culture.EliteBasicTroop)))
                    .Append("; templates ").Append(List(ArmyTemplates.ForCulture(culture.StringId).Select(t => t.Id)))
                    .AppendLine();
                var party = culture.DefaultPartyTemplate;
                if (party?.Stacks == null || party.Stacks.Count == 0) continue;
                text.Append("    lord's party ").Append(party.StringId).Append(": ");
                text.AppendLine(string.Join(", ", party.Stacks.Select(s => (s.Character?.StringId ?? "?") + " " + s.MinValue + "-" + s.MaxValue)));
            }
        }

        private static void Trees(StringBuilder text)
        {
            var written = new HashSet<CharacterObject>();
            foreach (var culture in AllCultures())
            {
                var roots = new List<CharacterObject>();
                foreach (var root in new[] { culture.BasicTroop, culture.EliteBasicTroop, culture.MeleeMilitiaTroop, culture.RangedMilitiaTroop })
                {
                    if (root != null && !roots.Contains(root)) roots.Add(root);
                }

                // Troops no recruit line of the culture leads to: a mod's elites, mercenaries and the like.
                var reached = new HashSet<CharacterObject>();
                foreach (var root in roots) Reach(root, reached);
                var others = CharacterObject.All.Where(c => c.Culture == culture && !c.IsHero && !c.IsTemplate && c.Occupation != Occupation.NotAssigned &&
                                                            (c.IsSoldier || c.Occupation == Occupation.Mercenary || c.Occupation == Occupation.Bandit) && !reached.Contains(c)).ToList();
                var targets = new HashSet<CharacterObject>(others.Where(c => c.UpgradeTargets != null).SelectMany(c => c.UpgradeTargets));
                roots.AddRange(others.Where(c => !targets.Contains(c)).OrderBy(c => c.StringId, StringComparer.Ordinal));
                if (roots.Count == 0) continue;
                text.Append("-- ").AppendLine(culture.StringId);
                foreach (var root in roots) Tree(text, root, 1, written);
            }
        }

        private static void Reach(CharacterObject troop, HashSet<CharacterObject> reached)
        {
            if (troop == null || !reached.Add(troop) || troop.UpgradeTargets == null) return;
            foreach (var next in troop.UpgradeTargets) Reach(next, reached);
        }

        private static void Tree(StringBuilder text, CharacterObject troop, int depth, HashSet<CharacterObject> written)
        {
            if (troop == null || depth > 12) return;
            text.Append(' ', depth * 2).Append(troop.StringId).Append(" \"").Append(troop.Name).Append("\" T").Append(troop.Tier)
                .Append(' ').Append(troop.DefaultFormationClass);
            if (!written.Add(troop))
            {
                text.AppendLine(" (above)");
                return;
            }

            text.Append(", ").Append(troop.Occupation).Append(", wage ").Append(troop.TroopWage).Append(", ").Append(Arms(troop)).AppendLine();
            if (troop.UpgradeTargets == null) return;
            foreach (var next in troop.UpgradeTargets) Tree(text, next, depth + 1, written);
        }

        /// <summary>The weapons, the mount and the body armour of a troop's first battle equipment.</summary>
        private static string Arms(CharacterObject troop)
        {
            var equipment = troop.FirstBattleEquipment;
            if (equipment == null) return "no equipment";
            var arms = new List<string>();
            for (var i = EquipmentIndex.Weapon0; i <= EquipmentIndex.Weapon3; i++)
            {
                var item = equipment[i].Item;
                if (item != null) arms.Add(item.PrimaryWeapon != null ? item.PrimaryWeapon.WeaponClass.ToString() : item.ItemType.ToString());
            }

            var horse = equipment.Horse.Item;
            if (horse != null) arms.Add("mount " + horse.StringId + " (monster " + (horse.HorseComponent?.Monster?.StringId ?? "?") + ")");
            return string.Join("+", arms) + ", armour " + Number(equipment.GetHumanBodyArmorSum()) + ", race " + troop.Race;
        }

        // ------------------------------------------------------------------ realms

        private static void Kingdoms(StringBuilder text)
        {
            foreach (var kingdom in Kingdom.All.OrderBy(k => k.StringId, StringComparer.Ordinal))
            {
                text.Append(kingdom.StringId).Append(" \"").Append(kingdom.Name).Append("\" culture ").Append(kingdom.Culture?.StringId ?? "-")
                    .Append(kingdom.IsEliminated ? ", GONE" : string.Empty)
                    .Append("; ").Append(Realm(kingdom))
                    .Append("; at war with ").Append(List(Kingdom.All.Where(k => k != kingdom && k.IsAtWarWith(kingdom)).Select(k => k.StringId)))
                    .Append("; clans ").AppendLine(List(kingdom.Clans.Select(c => c.StringId + " T" + c.Tier + (c.IsUnderMercenaryService ? " hired" : string.Empty))));
            }
        }

        /// <summary>Fiefs, parties and men of a kingdom, for the report and for the table every ten days.</summary>
        internal static string Realm(Kingdom kingdom)
        {
            var fiefs = kingdom.Fiefs;
            var lords = kingdom.AllParties.Where(p => p.IsLordParty).ToList();
            var volunteers = kingdom.Settlements.Sum(s => s.Notables.Sum(n => n.VolunteerTypes?.Count(v => v != null) ?? 0));
            return fiefs.Count(f => f.IsTown) + " towns, " + fiefs.Count(f => f.IsCastle) + " castles, " + lords.Count + " lord parties with " +
                   lords.Sum(p => p.MemberRoster.TotalManCount) + " men (" + Number(lords.Count == 0 ? 0 : 100 * lords.Average(p => p.PartySizeRatio)) +
                   "% full), garrisons " + fiefs.Sum(f => f.GarrisonParty?.MemberRoster.TotalManCount ?? 0) + ", " + volunteers + " volunteers, " +
                   kingdom.Armies.Count + " armies, strength " + Number(kingdom.CurrentTotalStrength);
        }

        /// <summary>One line per living kingdom: whether the shortage lets one side run away with the war.</summary>
        internal static void LogRealms()
        {
            try
            {
                Log.Info("[autotest] realms:" + Environment.NewLine + string.Join(Environment.NewLine,
                    Kingdom.All.Where(k => !k.IsEliminated).OrderBy(k => k.StringId, StringComparer.Ordinal)
                        .Select(k => "  " + k.StringId + ": " + Realm(k) + ", " + Kingdom.All.Count(o => o != k && !o.IsEliminated && o.IsAtWarWith(k)) + " wars")));
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "realm table");
            }
        }

        private static void LooseClans(StringBuilder text)
        {
            foreach (var clan in Clan.All.Where(c => c.Kingdom == null && !c.IsEliminated).OrderBy(c => c.StringId, StringComparer.Ordinal))
            {
                text.Append(clan.StringId).Append(" \"").Append(clan.Name).Append("\" culture ").Append(clan.Culture?.StringId ?? "-").Append(" T").Append(clan.Tier)
                    .Append(clan.IsBanditFaction ? ", bandits" : string.Empty).Append(clan.IsMinorFaction ? ", minor" : string.Empty)
                    .Append(clan.IsClanTypeMercenary ? ", mercenary" : string.Empty).Append(clan.IsRebelClan ? ", rebels" : string.Empty)
                    .Append("; basic ").Append(clan.BasicTroop?.StringId ?? "-").Append("; parties ").Append(clan.WarPartyComponents.Count)
                    .Append("; fiefs ").Append(clan.Fiefs.Count).AppendLine();
            }
        }

        private static void Notables(StringBuilder text)
        {
            foreach (var group in Settlement.All.Where(s => s.IsTown || s.IsCastle || s.IsVillage)
                         .GroupBy(s => s.IsTown ? "towns" : s.IsCastle ? "castles" : "villages"))
            {
                var notables = group.SelectMany(s => s.Notables).ToList();
                var slots = notables.Where(n => n.VolunteerTypes != null).ToList();
                text.Append(group.Key).Append(": ").Append(group.Count()).Append(" with ").Append(notables.Count).Append(" notables, ")
                    .Append(Number(slots.Count == 0 ? 0 : slots.Average(n => n.VolunteerTypes.Length))).Append(" slots each, ")
                    .Append(slots.Sum(n => n.VolunteerTypes.Count(v => v != null))).Append(" volunteers; ")
                    .AppendLine(string.Join(", ", notables.GroupBy(n => n.Occupation).Select(g => g.Key + " " + g.Count())));
            }

            text.Append("other places: ").AppendLine(string.Join(", ", Settlement.All.Where(s => !s.IsTown && !s.IsCastle && !s.IsVillage)
                .GroupBy(s => s.SettlementComponent?.GetType().Name ?? "none").Select(g => g.Key + " " + g.Count())));
            var troops = Settlement.All.SelectMany(s => s.Notables).Where(n => n.VolunteerTypes != null).SelectMany(n => n.VolunteerTypes).Where(v => v != null);
            text.Append("volunteers by troop: ").AppendLine(string.Join(", ", troops.GroupBy(t => t.StringId).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count())));
        }

        private static void PartySizes(StringBuilder text)
        {
            foreach (var group in MobileParty.AllLordParties.Where(p => p.ActualClan != null).GroupBy(p => p.ActualClan.Tier).OrderBy(g => g.Key))
            {
                text.Append("tier ").Append(group.Key).Append(": ").Append(group.Count()).Append(" parties, limit ")
                    .Append(Number(group.Average(p => p.Party.PartySizeLimit))).Append(", men ").Append(Number(group.Average(p => p.MemberRoster.TotalManCount)))
                    .Append(", wages ").Append(Number(group.Average(p => p.TotalWage))).Append(", food ").Append(Number(group.Average(p => p.FoodChange))).AppendLine(" a day");
            }
        }

        private static void Skills(StringBuilder text)
        {
            text.AppendLine(List(TaleWorlds.CampaignSystem.Extensions.Skills.All.Select(s => s.StringId)));
            text.AppendLine(List(TaleWorlds.CampaignSystem.Extensions.Attributes.All.Select(a => a.StringId)));
            text.Append("lords' average level ").AppendLine(Number(Hero.AllAliveHeroes.Where(h => h.IsLord && !h.IsChild).Select(h => (double)h.Level).DefaultIfEmpty().Average()));
        }

        // ------------------------------------------------------------------ whose code runs

        private static void Models(StringBuilder text)
        {
            foreach (var group in Campaign.Current.Models.GetGameModels().GroupBy(Slot).OrderBy(g => g.Key.Name, StringComparer.Ordinal))
            {
                var models = group.ToList();
                if (models.Count == 1 && Owner(models[0].GetType().Assembly) == "game") continue;
                text.Append(group.Key.Name).Append(": ").AppendLine(string.Join(" < ", models.Select(m =>
                {
                    var inner = AccessTools.Property(m.GetType(), "BaseModel")?.GetValue(m);
                    return Owner(m.GetType().Assembly) + " " + m.GetType().Name + (inner == null ? string.Empty : " (on " + inner.GetType().Name + ")");
                })));
            }
        }

        /// <summary>The rule a model answers: the class right below MBGameModel.</summary>
        private static Type Slot(GameModel model)
        {
            var type = model.GetType();
            while (type.BaseType != null && type.BaseType != typeof(GameModel) && !(type.BaseType.IsGenericType && type.BaseType.Name.StartsWith("MBGameModel", StringComparison.Ordinal)))
                type = type.BaseType;
            return type;
        }

        private static void SharedPatches(StringBuilder text)
        {
            foreach (var (method, patches) in Patched())
            {
                if (patches.Any(p => IsOurs(p.Patch)) && patches.Any(p => !IsOurs(p.Patch))) Write(text, method, patches);
            }
        }

        private static void SkippingPatches(StringBuilder text)
        {
            foreach (var (method, patches) in Patched())
            {
                var skipping = patches.Where(p => p.Kind == "prefix" && !IsOurs(p.Patch) && (p.Patch.PatchMethod as MethodInfo)?.ReturnType == typeof(bool)).ToList();
                if (skipping.Any(p => Owner(p.Patch.PatchMethod.DeclaringType?.Assembly) != "Coop")) Write(text, method, skipping);
            }
        }

        private static void Write(StringBuilder text, MethodBase method, IEnumerable<(string Kind, Patch Patch)> patches)
        {
            text.Append(method.DeclaringType?.FullName).Append('.').Append(method.Name).Append('(')
                .Append(string.Join(", ", method.GetParameters().Select(p => p.ParameterType.Name))).AppendLine(")");
            foreach (var (kind, patch) in patches)
            {
                var skips = kind == "prefix" && (patch.PatchMethod as MethodInfo)?.ReturnType == typeof(bool);
                text.Append("    ").Append(kind).Append(skips ? " (can skip)" : string.Empty).Append(' ').Append(patch.priority).Append(' ')
                    .Append(Owner(patch.PatchMethod.DeclaringType?.Assembly)).Append(": ").Append(patch.PatchMethod.DeclaringType?.FullName).Append('.')
                    .AppendLine(patch.PatchMethod.Name);
            }
        }

        private static IEnumerable<(MethodBase Method, List<(string Kind, Patch Patch)> Patches)> Patched()
        {
            foreach (var method in Harmony.GetAllPatchedMethods().OrderBy(m => m.DeclaringType?.FullName + "." + m.Name, StringComparer.Ordinal).ToList())
            {
                var info = Harmony.GetPatchInfo(method);
                if (info == null) continue;
                var patches = new List<(string, Patch)>();
                patches.AddRange(info.Prefixes.Select(p => ("prefix", p)));
                patches.AddRange(info.Postfixes.Select(p => ("postfix", p)));
                patches.AddRange(info.Transpilers.Select(p => ("transpiler", p)));
                patches.AddRange(info.Finalizers.Select(p => ("finalizer", p)));
                yield return (method, patches);
            }
        }

        private static bool IsOurs(Patch patch) => Owner(patch.PatchMethod.DeclaringType?.Assembly) == "S&S";

        private static string Owner(Assembly assembly)
        {
            var name = assembly?.GetName().Name ?? "?";
            if (name.StartsWith("ScarcityAndSteel", StringComparison.Ordinal)) return "S&S";
            if (name.StartsWith("TaleWorlds.", StringComparison.Ordinal) || name == "SandBox" || name.StartsWith("SandBox.", StringComparison.Ordinal) ||
                name == "StoryMode" || name.StartsWith("StoryMode.", StringComparison.Ordinal)) return "game";
            if (name == "Coop" || name.StartsWith("Coop.", StringComparison.Ordinal) || name == "GameInterface" || name == "Missions" || name == "Common") return "Coop";
            return name;
        }

        // ------------------------------------------------------------------ text

        private static string Roles(double[] roles)
            => roles == null ? "(-)" : "(" + string.Join(" ", roles.Select((r, i) => (r, i)).Where(x => x.r > 0.004).Select(x => RoleNames[x.i] + " " + Number(100 * x.r) + "%")) + ")";

        private static string List(IEnumerable<string> parts)
        {
            var text = string.Join(", ", parts);
            return text.Length == 0 ? "-" : text;
        }

        private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
