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
    /// Spends pools automatically (authority only, hourly) and reminds the player of unspent XP (daily; single-player,
    /// and co-op clients that spend by hand in the skill tree). Stores nothing: the pool is derived from the game's own synchronised
    /// skill XP and levels.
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

        /// <summary>
        /// Who gets automatic spending: skills.pool.auto_invest ("Companions and family" leaves each player's own
        /// character to that player). In co-op only while players can spend by hand
        /// (<see cref="CoopSkillSpending.ManualAllowed"/>); otherwise everyone, so no pool piles up unspendable.
        /// </summary>
        public static bool IsAutoInvested(Hero hero)
        {
            if (NetworkRole.CoopActive && !CoopSkillSpending.ManualAllowed) return true;
            switch (Settings.Int(K.SkillsPoolAutoInvest))
            {
                case 1:
                    return true;
                case 2:
                    return false;
                default:
                    return !PlayerHeroes.IsPlayerCharacter(hero);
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
            if (!Settings.On(K.SkillsPool)) return;
            try
            {
                CoopSkillSpending.LogMode();
                if (!NetworkRole.IsAuthority) return;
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

        /// <summary>How to open the skill tree: the character button when it opens the tree, else the hotkey or the Esc menu.</summary>
        internal static string HowToOpen()
        {
            if (Settings.On(K.SkillsTreeReplaceCharacterScreen))
            {
                var key = Hotkeys.KeyName(K.UiHotkeySkillPool);
                return "Open the skill tree with the character button on the campaign map" + (key != null ? " or " + key : string.Empty) + ".";
            }

            return Hotkeys.Describe(K.UiHotkeySkillPool, "skill tree");
        }

        private static void OnDailyTick()
        {
            if (!NetworkRole.HasLocalPlayer) return;
            if (!Settings.On(K.SkillsPool) || !Settings.On(K.SkillsPoolReminder)) return;
            // Co-op: only a client that spends by hand (otherwise the host spends every pool automatically).
            if (NetworkRole.CoopActive && !SkillRequestClient.Active) return;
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
                    " unspent skill XP. " + HowToOpen(), Colors.Yellow));
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "daily reminder");
            }
        }
    }
}
