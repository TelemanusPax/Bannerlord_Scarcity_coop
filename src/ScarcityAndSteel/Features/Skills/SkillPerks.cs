using System;
using System.Collections.Generic;
using System.Globalization;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// The game's perks as skill trees (<see cref="SkillTree"/>): every perk of a skill (PerkObject.All, trash entries
    /// left out) grouped by its required skill value, alternatives side by side. Picking uses vanilla's own call,
    /// HeroDeveloper.AddPerk (what the character screen's "apply" does), which sets the perk through Hero.SetPerkValueInternal
    /// and raises OnPerkOpened; in co-op Coop publishes that change from the server to every client. Picks happen only
    /// where <see cref="NetworkRole.IsAuthority"/>; a co-op client asks the host (<see cref="SkillRequestServer"/>).
    /// </summary>
    internal static class SkillPerks
    {
        private static readonly Dictionary<string, IReadOnlyList<PerkTier>> TiersBySkill = new Dictionary<string, IReadOnlyList<PerkTier>>(StringComparer.Ordinal);
        private static readonly Dictionary<string, PerkObject> ById = new Dictionary<string, PerkObject>(StringComparer.Ordinal);
        private static Game _builtFor;

        /// <summary>At the campaign's end, so nothing of it stays in memory (DECISIONS PF5).</summary>
        internal static void Forget()
        {
            TiersBySkill.Clear();
            ById.Clear();
            _builtFor = null;
        }

        /// <summary>The skill's tiers (empty for a skill without perks). Rebuilt once per game.</summary>
        public static IReadOnlyList<PerkTier> TiersOf(SkillObject skill)
        {
            if (skill == null) return Array.Empty<PerkTier>();
            Build();
            return TiersBySkill.TryGetValue(skill.StringId ?? string.Empty, out var tiers) ? tiers : Array.Empty<PerkTier>();
        }

        /// <summary>The perk with this id (ordinal), or null.</summary>
        public static PerkObject Find(string perkId)
        {
            if (string.IsNullOrEmpty(perkId)) return null;
            Build();
            return ById.TryGetValue(perkId, out var perk) ? perk : null;
        }

        /// <summary>The hero has the perk (unknown ids: no).</summary>
        public static bool IsPicked(Hero hero, string perkId)
        {
            var perk = Find(perkId);
            return perk != null && hero != null && hero.GetPerkValue(perk);
        }

        /// <summary>A pick test bound to one hero, for <see cref="SkillTree"/>.</summary>
        public static Func<string, bool> PickedBy(Hero hero) => id => IsPicked(hero, id);

        /// <summary>Whether this game may hand out perks to the hero itself (single-player or the co-op server).</summary>
        public static bool CanPick(Hero hero, out string reason)
        {
            reason = null;
            if (hero?.HeroDeveloper == null || !hero.IsAlive)
            {
                reason = "No hero selected.";
                return false;
            }

            if (!NetworkRole.IsAuthority)
            {
                reason = "In co-op the host hands out perks.";
                return false;
            }

            return true;
        }

        /// <summary>Picks a perk for the hero if the tree allows it now. Authority only. False with the reason otherwise.</summary>
        public static bool TryPick(Hero hero, PerkObject perk, out string reason)
        {
            if (!CanPick(hero, out reason)) return false;
            if (perk?.Skill == null)
            {
                reason = "Unknown perk.";
                return false;
            }

            var tiers = TiersOf(perk.Skill);
            var problem = SkillTree.CheckPick(tiers, perk.StringId, hero.GetSkillValue(perk.Skill), PickedBy(hero));
            if (problem != PerkPickProblem.None)
            {
                reason = Problem(problem, perk);
                return false;
            }

            hero.HeroDeveloper.AddPerk(perk);
            if (!hero.GetPerkValue(perk))
            {
                reason = "The game did not take the perk (see the log).";
                Log.Warn("Skills: AddPerk(" + perk.StringId + ") for " + hero.StringId + " left the perk unpicked.");
                return false;
            }

            Log.Debug("Skill tree: " + hero.StringId + " took " + perk.StringId + ".");
            return true;
        }

        /// <summary>
        /// Second perks of a tier are allowed in the settings in force (skills.tree.both_perks, which needs the skill XP
        /// pool that pays for them).
        /// </summary>
        public static bool SecondPerksOn => Settings.On(K.SkillsTreeBothPerks) && Settings.On(K.SkillsPool);

        /// <summary>
        /// Pool XP the perk costs as the second perk of its tier, with this game's settings and XP curve
        /// (<see cref="SkillTree.SecondPerkCost"/>).
        /// </summary>
        public static long SecondCost(PerkObject perk)
        {
            if (perk == null) return 0;
            return SkillTree.SecondPerkCost((int)Math.Round(perk.RequiredSkillValue), Settings.Int(K.SkillsTreeSecondPerkPercent), SkillPoolService.Curve());
        }

        /// <summary>
        /// Takes the perk as the second perk of its tier (its pair partner is taken), paying <see cref="SecondCost"/>
        /// from the hero's pool, the perk's own skill first; refused when that price is above <paramref name="maxCost"/>
        /// (0: any price). Vanilla keeps both perks of a pair active: HeroDeveloper.AddPerk only sets the perk and runs
        /// its own effects, nothing clears the partner. Authority only. If the game does not take the perk the XP is
        /// put back.
        /// </summary>
        public static bool TryPickSecond(Hero hero, PerkObject perk, long maxCost, out long cost, out string reason)
        {
            cost = 0;
            if (!CanPick(hero, out reason)) return false;
            if (perk?.Skill == null)
            {
                reason = "Unknown perk.";
                return false;
            }

            if (!SecondPerksOn)
            {
                reason = "Taking both perks of a tier is switched off in the settings (or the skill XP pool is).";
                return false;
            }

            var problem = SkillTree.CheckSecondPick(TiersOf(perk.Skill), perk.StringId, hero.GetSkillValue(perk.Skill), PickedBy(hero));
            if (problem != PerkPickProblem.None)
            {
                reason = Problem(problem, perk);
                return false;
            }

            cost = SecondCost(perk);
            if (maxCost > 0 && cost > maxCost)
            {
                reason = perk.Name + " now costs " + SkillRequests.Xp(cost) + ".";
                return false;
            }

            if (!SkillPoolService.TrySpend(hero, perk.Skill, cost, out var undo, out reason)) return false;
            hero.HeroDeveloper.AddPerk(perk);
            if (!hero.GetPerkValue(perk))
            {
                try
                {
                    undo?.Invoke();
                }
                catch (Exception ex)
                {
                    Log.Error("skills", ex, "putting back the XP of a second perk");
                }

                reason = "The game did not take the perk (see the log); the XP was put back.";
                Log.Warn("Skills: AddPerk(" + perk.StringId + ") as a second perk for " + hero.StringId + " left the perk unpicked.");
                return false;
            }

            Log.Debug("Skill tree: " + hero.StringId + " also took " + perk.StringId + " for " + cost + " XP.");
            return true;
        }

        /// <summary>
        /// The perk's effects as the card on the tree shows them: the game's own texts, "(Role) effect (Land only)" for
        /// the primary and the secondary effect, each on its own line (<see cref="PerkCardText.Compose"/>).
        /// </summary>
        public static string CardText(PerkObject perk)
        {
            if (perk == null) return string.Empty;
            try
            {
                return PerkCardText.Compose(
                    CampaignUIHelper.GetPerkRoleText(perk, false)?.ToString(), perk.PrimaryDescription?.ToString(),
                    CampaignUIHelper.GetPerkEnvironmentText(perk, false)?.ToString(),
                    CampaignUIHelper.GetPerkRoleText(perk, true)?.ToString(), perk.SecondaryDescription?.ToString(),
                    CampaignUIHelper.GetPerkEnvironmentText(perk, true)?.ToString());
            }
            catch (Exception ex)
            {
                if (!_cardTextFailed)
                {
                    _cardTextFailed = true;
                    Log.Error("skills", ex, "reading a perk's effect texts");
                }

                return perk.Description?.ToString() ?? string.Empty;
            }
        }

        private static bool _cardTextFailed;

        /// <summary>Why a pick is refused, as a sentence for the window's status line.</summary>
        public static string Problem(PerkPickProblem problem, PerkObject perk)
        {
            var name = perk?.Name?.ToString() ?? "that perk";
            switch (problem)
            {
                case PerkPickProblem.AlreadyPicked:
                    return "Already taken: " + name + ".";
                case PerkPickProblem.OtherChosen:
                    return "The other perk of this pair is already taken.";
                case PerkPickProblem.SkillTooLow:
                    return name + " needs " + (perk == null ? "a higher skill" : ((int)Math.Round(perk.RequiredSkillValue)).ToString(CultureInfo.InvariantCulture) + " in " + perk.Skill?.Name) + ".";
                case PerkPickProblem.EarlierTierFirst:
                    return "Take a perk of the tier below first.";
                case PerkPickProblem.FirstPerkMissing:
                    return "Take the other perk of this pair first.";
                case PerkPickProblem.UnknownPerk:
                    return "Unknown perk.";
                default:
                    return string.Empty;
            }
        }

        private static void Build()
        {
            var game = Game.Current;
            if (_builtFor == game && game != null) return;
            TiersBySkill.Clear();
            ById.Clear();
            _builtFor = game;
            try
            {
                var all = PerkObject.All;
                if (all == null) return;
                var perksBySkill = new Dictionary<string, List<PerkObject>>(StringComparer.Ordinal);
                foreach (var perk in all)
                {
                    if (perk == null || perk.IsTrash || perk.Skill == null || string.IsNullOrEmpty(perk.StringId)) continue;
                    if (ById.ContainsKey(perk.StringId)) continue;
                    ById.Add(perk.StringId, perk);
                    var skillId = perk.Skill.StringId ?? string.Empty;
                    if (!perksBySkill.TryGetValue(skillId, out var list))
                    {
                        list = new List<PerkObject>();
                        perksBySkill.Add(skillId, list);
                    }

                    list.Add(perk);
                }

                foreach (var pair in perksBySkill)
                {
                    var infos = new List<PerkInfo>(pair.Value.Count);
                    foreach (var perk in pair.Value)
                        infos.Add(new PerkInfo(perk.StringId, (int)Math.Round(perk.RequiredSkillValue), AlternativeOf(perk, pair.Value)));
                    TiersBySkill.Add(pair.Key, SkillTree.BuildTiers(infos));
                }
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "reading the perk trees");
            }
        }

        /// <summary>The perk's alternative, also when only the other perk names the pair (same skill and tier only).</summary>
        private static string AlternativeOf(PerkObject perk, List<PerkObject> sameSkill)
        {
            var alternative = perk.AlternativePerk;
            if (alternative != null && !alternative.IsTrash && alternative.Skill == perk.Skill) return alternative.StringId;
            foreach (var other in sameSkill)
            {
                if (other != perk && other.AlternativePerk == perk && Math.Abs(other.RequiredSkillValue - perk.RequiredSkillValue) < 0.5f)
                    return other.StringId;
            }

            return null;
        }
    }
}
