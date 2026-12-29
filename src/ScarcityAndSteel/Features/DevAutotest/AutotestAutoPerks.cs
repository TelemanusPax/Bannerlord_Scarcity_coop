using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Features.Food;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The additions test's part about companions and family (1.12.0): everybody of the players' clans has both perks of
    /// every tier in both games, they earn their share of the skill XP, and levels bought for one of them on the skill tree,
    /// as a player clicks them, bring their perks at once and cost only the levels.
    /// </summary>
    internal static partial class AutotestAdditions
    {
        private const int XpGiven = 400000;

        private static SkillObject _skill;
        private static double _poolBefore;
        private static int _levelBefore;
        private static int _clicks;

        // ------------------------------------------------------------------ the authority's side

        private static string AnswerPerks(string[] parts, Hero player)
        {
            var hero = parts.Length > 1 ? Campaign.Current.CampaignObjectManager.Find<Hero>(parts[1]) : null;
            switch (parts[0])
            {
                case "perks":
                    return Standing();
                case "earn":
                    if (hero == null) return "problem=no hero";
                    var theirs = Earned(hero);
                    var own = Earned(player);
                    SkillPoolService.Deposit(hero, XpGiven);
                    return "theirs=" + theirs.ToString("R", CultureInfo.InvariantCulture) + ";own=" + own.ToString("R", CultureInfo.InvariantCulture);
                default:
                    if (hero == null) return "problem=no hero";
                    var skill = SkillPoolService.AllSkills().First(s => s.StringId == parts[2]);
                    return "level=" + hero.GetSkillValue(skill) + ";perks=" + Count(hero, skill) + ";missing=" + AutoPerks.Missing(hero);
            }
        }

        /// <summary>What 10 raw XP in Scouting are worth to the hero.</summary>
        private static float Earned(Hero hero)
        {
            var before = hero.HeroDeveloper.GetSkillXp(DefaultSkills.Scouting);
            hero.HeroDeveloper.AddSkillXp(DefaultSkills.Scouting, 10f);
            return hero.HeroDeveloper.GetSkillXp(DefaultSkills.Scouting) - before;
        }

        private static int Count(Hero hero, SkillObject skill) => SkillPerks.TiersOf(skill).Sum(tier => tier.Perks.Count(perk => SkillPerks.IsPicked(hero, perk.Id)));

        private static int Count(Hero hero) => SkillPoolService.AllSkills().Sum(skill => Count(hero, skill));

        /// <summary>Companions and family of all players' clans: how many, their perks, and the perks they lack.</summary>
        private static string Standing()
        {
            var heroes = SkillPoolBehavior.PooledHeroes().Where(h => !FoodPlayers.IsHuman(h)).ToList();
            var clans = heroes.GroupBy(h => h.Clan).Select(g => g.Key?.StringId + " " + g.Count()).OrderBy(s => s, StringComparer.Ordinal);
            return "heroes=" + heroes.Count + ";perks=" + heroes.Sum(h => Count(h)) + ";missing=" + heroes.Sum(h => AutoPerks.Missing(h)) + ";clans=" + string.Join(", ", clans);
        }

        // ------------------------------------------------------------------ the player's side

        private static void BuildPerks()
        {
            Step("the perks of companions and family", s =>
            {
                if (!Ask("perks", s, 4, out var there)) return false;
                var here = Standing();
                Check("companions and family have both perks of every tier they reach: here " + here, here.Contains(";missing=0;") && Get(there, "missing") == "0" && Get(there, "heroes") != "0" &&
                    here == string.Join(";", there.Select(each => each.Key + "=" + each.Value)), "the authority has " + string.Join(";", there.Select(each => each.Key + "=" + each.Value)));
                return true;
            });
            Step("what they earn", s =>
            {
                if (_member == null) return true;
                if (!Ask("earn:" + _member.StringId, s, 1, out var there)) return false;
                var expected = (Settings.On(K.SkillsCompanionXp) ? Settings.Double(K.SkillsCompanionXpMult) : 1) * Settings.Int(K.SkillsAutoPerksXpPercent) / 100.0;
                var ratio = Number(there, "theirs") / Number(there, "own");
                Check("a companion earns " + Get(there, "theirs") + " XP where the player earns " + Get(there, "own"), Math.Abs(ratio - expected) < 0.05, "that is " + ratio + " times, not " + expected);
                return true;
            });
            Step("levels bought by hand", s =>
            {
                if (_member == null) return true;
                if (s < 4) return false;
                if (Once(1))
                {
                    _skill = SkillPoolService.AllSkills().Where(k => SkillPerks.TiersOf(k).Count > 0).OrderBy(k => _member.GetSkillValue(k)).First();
                    _levelBefore = _member.GetSkillValue(_skill);
                    _poolBefore = SkillPoolService.PoolOf(_member);
                    SkillTreeScreen.Open(_member, false);
                    if (OverlayHost.Current is SkillTreeVM opened) opened.Families.SelectMany(f => f.Skills).FirstOrDefault(e => e.Skill == _skill)?.ExecuteSelect();
                }

                if (!(OverlayHost.Current is SkillTreeVM window)) return Check("the skill tree opens for a companion", false, "it didn't");
                if (s < 6 || SkillRequestClient.Waiting) return false;
                if (_clicks < 4 && s >= 6 + 2 * _clicks)
                {
                    _clicks++;
                    if (window.CanBuyTo) window.ExecuteBuyTo();
                    else if (window.CanBuyFive) window.ExecuteBuyFive();
                    return false;
                }

                if (_clicks < 4 || !Ask("raised:" + _member.StringId + ":" + _skill.StringId, s, 16, out var there)) return false;
                Shoot("companion_perks");
                var level = _member.GetSkillValue(_skill);
                var curve = SkillPoolService.Curve();
                var cost = curve(level) - curve(_levelBefore);
                var paid = _poolBefore - SkillPoolService.PoolOf(_member);
                var due = SkillPerks.TiersOf(_skill).Where(tier => tier.Required <= level).Sum(tier => tier.Perks.Count);
                Check("levels bought by hand: " + _skill.StringId + " " + _levelBefore + " -> " + level + " for " + Text(paid) + " XP (the levels cost " + Text(cost) + "), " + Count(_member, _skill) + " of " +
                      due + " perks came with them (the authority has level " + Get(there, "level") + ", " + Get(there, "perks") + " perks)",
                    level >= 25 && level > _levelBefore && due > 0 && Count(_member, _skill) == due && AutoPerks.Missing(_member) == 0 && Get(there, "missing") == "0" &&
                    Get(there, "level") == level.ToString(CultureInfo.InvariantCulture) && Get(there, "perks") == due.ToString(CultureInfo.InvariantCulture) && paid < cost + 50, "that doesn't fit");
                OverlayHost.Close();
                return true;
            });
        }
    }
}
