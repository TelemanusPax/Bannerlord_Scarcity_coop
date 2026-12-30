using System;
using System.Globalization;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// Companions and family of the players' clans take every perk their skills reach, both of each pair, without a click
    /// and without paying (skills.auto_perks.enabled, DECISIONS SK44); in return they earn a share of the usual skill XP
    /// (skills.auto_perks.xp_percent, SK45). The players' own characters keep choosing. Perks go in through the game's
    /// HeroDeveloper.AddPerk on the authority, which Coop sends to every player like any other perk. Nothing is stored:
    /// what is missing is worked out from the skills and perks the hero has.
    /// </summary>
    internal static class AutoPerks
    {
        /// <summary>The hero is a companion or family member of a player's clan and the rule is on.</summary>
        internal static bool AppliesTo(Hero hero)
            => hero != null && Settings.On(K.SkillsAutoPerks) && PlayerHeroes.IsPlayerLike(hero) && !Recruitment.PlayerHeroes.IsHumanPlayer(hero);

        /// <summary>The hero's part of an XP award: the clan's share (SK48), and of that a share for companions and family.</summary>
        internal static long Award(Hero hero, long xp)
            => SkillXpRules.AutoPerkAward(SkillXpRules.ClanAward(xp, Settings.Int(K.SkillsClanXpPercent)), AppliesTo(hero), Settings.Int(K.SkillsAutoPerksXpPercent));

        /// <summary>Perks the hero's skills reach and the hero lacks (0 when all are taken).</summary>
        internal static int Missing(Hero hero)
        {
            var missing = 0;
            foreach (var skill in SkillPoolService.AllSkills()) missing += SkillTree.Reached(SkillPerks.TiersOf(skill), hero.GetSkillValue(skill), SkillPerks.PickedBy(hero)).Count;
            return missing;
        }

        /// <summary>Takes what the hero's skills reach. Authority only; the number of perks taken.</summary>
        internal static int TakeAll(Hero hero)
        {
            if (!SkillPerks.CanPick(hero, out _) || !AppliesTo(hero)) return 0;
            var taken = 0;
            foreach (var skill in SkillPoolService.AllSkills()) taken += Take(hero, skill);
            return taken;
        }

        /// <summary>The same for one skill, whose level has just risen.</summary>
        internal static int Take(Hero hero, SkillObject skill)
        {
            var taken = 0;
            foreach (var id in SkillTree.Reached(SkillPerks.TiersOf(skill), hero.GetSkillValue(skill), SkillPerks.PickedBy(hero)))
            {
                var perk = SkillPerks.Find(id);
                if (perk == null) continue;
                hero.HeroDeveloper.AddPerk(perk);
                if (hero.GetPerkValue(perk)) taken++;
            }

            return taken;
        }
    }

    /// <summary>
    /// When companions and family take their perks: as soon as a skill rises or they join the clan, once right after a
    /// campaign has loaded, and every hour for whatever happened another way (a perk reset by an arena master).
    /// </summary>
    internal sealed class AutoPerkBehavior : CampaignBehaviorBase
    {
        private bool _atStart;

        public override void RegisterEvents()
        {
            CampaignEvents.TickEvent.AddNonSerializedListener(this, OnTick);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.HeroGainedSkill.AddNonSerializedListener(this, OnHeroGainedSkill);
            CampaignEvents.NewCompanionAdded.AddNonSerializedListener(this, OnJoined);
            CampaignEvents.OnHeroChangedClanEvent.AddNonSerializedListener(this, (hero, from) => OnJoined(hero));
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private void OnTick(float dt)
        {
            if (_atStart || !NetworkRole.IsAuthority) return;
            _atStart = true;
            TakeForEveryone();
        }

        private void OnHourlyTick()
        {
            if (NetworkRole.IsAuthority) TakeForEveryone();
        }

        private static void TakeForEveryone()
        {
            if (!Settings.On(K.SkillsAutoPerks)) return;
            try
            {
                foreach (var hero in SkillPoolBehavior.PooledHeroes()) TakeFor(hero);
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "perks of companions and family");
            }
        }

        /// <summary>Hired, promoted or married into the clan: at once, also while the game is paused.</summary>
        private static void OnJoined(Hero hero)
        {
            if (hero == null || !NetworkRole.IsAuthority) return;
            try
            {
                TakeFor(hero);
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "perks of somebody new in the clan");
            }
        }

        private static void TakeFor(Hero hero)
        {
            var taken = AutoPerks.TakeAll(hero);
            if (taken > 0) Log.Info("Skills: " + hero.StringId + " took " + taken.ToString(CultureInfo.InvariantCulture) + " perk(s) its skills reach.");
        }

        private static void OnHeroGainedSkill(Hero hero, SkillObject skill, int change, bool shouldNotify)
        {
            if (change <= 0 || skill == null || !NetworkRole.IsAuthority) return;
            try
            {
                if (!SkillPerks.CanPick(hero, out _) || !AutoPerks.AppliesTo(hero)) return;
                var taken = AutoPerks.Take(hero, skill);
                if (taken > 0)
                    Log.Info("Skills: " + hero.StringId + " took " + taken.ToString(CultureInfo.InvariantCulture) + " perk(s) at " + skill.StringId + " " +
                             hero.GetSkillValue(skill).ToString(CultureInfo.InvariantCulture) + ".");
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "perks at a level-up");
            }
        }
    }
}
