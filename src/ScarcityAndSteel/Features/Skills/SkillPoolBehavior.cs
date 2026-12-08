using System;
using System.Collections.Generic;
using System.Globalization;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// Spends pools automatically (authority only, hourly) and reminds the single-player player of unspent XP (daily).
    /// Stores nothing: the pool is derived from the game's own synchronised skill XP and levels.
    /// </summary>
    internal sealed class SkillPoolBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        /// <summary>Who gets automatic spending. In co-op everyone does: clients cannot send manual spending to the host.</summary>
        public static bool IsAutoInvested(Hero hero)
        {
            if (NetworkRole.CoopActive) return true;
            switch (Settings.Int(K.SkillsPoolAutoInvest))
            {
                case 1:
                    return true;
                case 2:
                    return false;
                default:
                    return hero != Hero.MainHero;
            }
        }

        public static List<Hero> PooledHeroes()
        {
            var list = new List<Hero>();
            foreach (var hero in Hero.AllAliveHeroes)
            {
                if (hero?.HeroDeveloper != null && PlayerHeroes.IsPlayerLike(hero)) list.Add(hero);
            }

            return list;
        }

        private static void OnHourlyTick()
        {
            if (!NetworkRole.IsAuthority || !Settings.On(K.SkillsPool)) return;
            try
            {
                foreach (var hero in PooledHeroes())
                {
                    if (IsAutoInvested(hero)) SkillPoolService.AutoInvest(hero, true);
                }
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "hourly auto-invest");
            }
        }

        private static void OnDailyTick()
        {
            if (NetworkRole.CoopActive || !NetworkRole.HasLocalPlayer) return;
            if (!Settings.On(K.SkillsPool) || !Settings.On(K.SkillsPoolReminder)) return;
            try
            {
                var hero = Hero.MainHero;
                if (hero?.HeroDeveloper == null || IsAutoInvested(hero)) return;
                var skills = SkillPoolService.AllSkills();
                var slots = SkillPoolService.ReadSlots(hero, skills);
                var curve = SkillPoolService.Curve();
                var max = SnsCharacterDevelopmentModel.CurrentMaxLevel();
                var affordable = false;
                for (var i = 0; i < slots.Length && !affordable; i++) affordable = SkillPool.CanRaise(slots, i, curve, max);
                if (!affordable) return;
                var pool = SkillPool.Total(slots, curve);
                InformationManager.DisplayMessage(new InformationMessage(
                    "Scarcity & Steel: you have " + pool.ToString("N0", CultureInfo.InvariantCulture) +
                    " unspent skill XP. " + Hotkeys.Describe(K.UiHotkeySkillPool, "Skill pool"), Colors.Yellow));
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "daily reminder");
            }
        }
    }
}
