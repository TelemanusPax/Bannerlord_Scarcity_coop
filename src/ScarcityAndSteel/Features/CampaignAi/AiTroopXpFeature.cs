using System;
using System.Globalization;
using ScarcityAndSteel.Core.CampaignAi;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// AI lords drill their men (ai.troop_xp.*, DECISIONS CA20): once a day the regular soldiers of every AI lord's own party
    /// earn XP by <see cref="AiTroopXp"/>, on top of the game's. Not garrisons, caravans or anything of a player's clan.
    /// Authority only, through the roster call the game itself gives its daily XP with; nothing is saved.
    /// </summary>
    public sealed class AiTroopXpFeature : Feature
    {
        internal const string FeatureId = "ai.troop_xp";

        public override string Id => FeatureId;

        public override string ToggleKey => K.AiTroopXp;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter) => starter.AddBehavior(new AiTroopXpBehavior());

        public override string Describe() => AiTroopXpBehavior.Describe();
    }

    internal sealed class AiTroopXpBehavior : CampaignBehaviorBase
    {
        private static long _parties;
        private static long _given;
        private static bool _errorLogged;

        public override void RegisterEvents() => CampaignEvents.DailyTickPartyEvent.AddNonSerializedListener(this, OnDailyTickParty);

        public override void SyncData(IDataStore dataStore)
        {
        }

        internal static string Describe()
            => "difficulty " + new[] { "easy", "normal", "hard" }[Level()] + " (x" + Multiplier().ToString("0.##", CultureInfo.InvariantCulture) + "), " +
               _given.ToString("N0", CultureInfo.InvariantCulture) + " XP given on " + _parties + " party days";

        private static int Level() => AiTroopXp.Difficulty(Settings.Int(K.AiTroopXpDifficulty), Campaign.Current == null ? 1 : (int)CampaignOptions.CombatAIDifficulty);

        private static double Multiplier()
        {
            switch (Level())
            {
                case 0: return Settings.Double(K.AiTroopXpEasy);
                case 1: return Settings.Double(K.AiTroopXpNormal);
                default: return Settings.Double(K.AiTroopXpHard);
            }
        }

        private static void OnDailyTickParty(MobileParty party)
        {
            if (party == null || !party.IsLordParty || !NetworkRole.IsAuthority || !Settings.On(K.AiTroopXp)) return;
            try
            {
                var lord = party.LeaderHero;
                if (lord == null || !party.IsActive || party.IsDisbanding || party.MapEvent != null || PlayerHeroes.IsPlayerLike(lord) || PlayerHeroes.IsPlayerParty(party)) return;
                var basis = Settings.Double(K.AiTroopXpBase);
                var kept = Settings.Double(K.AiTroopXpKeptPerTier);
                var difficulty = Multiplier() * Legends.ChronicleBehavior.DrillFactor(lord); // a player's rival drills harder (LG5)
                var leadership = lord.GetSkillValue(DefaultSkills.Leadership);
                var tactics = lord.GetSkillValue(DefaultSkills.Tactics);
                var clanTier = lord.Clan?.Tier ?? 0;
                var roster = party.MemberRoster;
                long given = 0;
                for (var i = 0; i < roster.Count; i++)
                {
                    var stack = roster.GetElementCopyAtIndex(i);
                    var troop = stack.Character;
                    if (troop == null || troop.IsHero || troop.UpgradeTargets == null || troop.UpgradeTargets.Length == 0) continue;
                    var xp = AiTroopXp.ForStack(AiTroopXp.PerSoldier(basis, leadership, tactics, clanTier, troop.Tier, kept, difficulty), stack.Number);
                    if (xp <= 0) continue;
                    roster.AddXpToTroop(troop, xp);
                    given += xp;
                }

                if (given <= 0) return;
                _parties++;
                _given += given;
            }
            catch (Exception ex)
            {
                if (_errorLogged) return;
                _errorLogged = true;
                Log.Error(AiTroopXpFeature.FeatureId, ex, "daily XP of an AI lord's troops (further errors suppressed)");
            }
        }
    }
}
