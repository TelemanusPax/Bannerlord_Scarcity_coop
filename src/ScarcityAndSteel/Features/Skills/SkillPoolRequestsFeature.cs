using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// Spec 7 in co-op: players develop their own clan's heroes in the skill tree by hand. On a co-op client the
    /// window sends each level purchase, "Spend automatically" and perk pick as a request over Coop's chat
    /// (<see cref="SkillRequestClient"/>); the server checks it against the game and applies it with the single-player
    /// window's own calls (<see cref="SkillRequestServer"/>), and Coop replicates the result like any level-up or perk.
    /// Setting skills.pool.coop_requests (on by default); off, or without Coop's chat hooks, the host spends every pool
    /// automatically as before (<see cref="CoopSkillSpending"/>) and perks are taken in the game's character screen
    /// (the skill tree's "Classic view"), whose changes Coop itself sends to the host.
    /// </summary>
    public sealed class SkillPoolRequestsFeature : Feature
    {
        public override string Id => SkillRequestServer.FeatureId;

        public override string ToggleKey => K.SkillsPoolCoopRequests;

        public override void OnLoad(Harmony harmony)
        {
            // Decided once, after the attribute patches (the chat router's prefix among them) were applied.
            SkillRequestServer.RouterPatched();
        }

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            CoopSkillSpending.Reset();
            SkillRequestClient.Reset();
        }

        public override void OnGameEnd(Game game)
        {
            CoopSkillSpending.Reset();
            SkillRequestClient.Reset();
        }

        public override void OnApplicationTick(float dt)
        {
            if (NetworkRole.IsCoopClient) SkillRequestClient.Tick();
        }

        public override string Describe()
            => NetworkRole.CoopActive ? CoopSkillSpending.Describe() : "single-player: the skill tree spends and picks perks directly";
    }

    /// <summary>
    /// Who spends skill pools in co-op. Players may spend by hand while the campaign allows it
    /// (skills.pool.coop_requests) and requests can reach the authority: on the server, Coop's chat router carries the
    /// mod's prefix and the pool can be spent; on a client, the same check in its own process (Coop requires the host
    /// and every player to run the same Coop and mod versions) unless the host turned requests down this session.
    /// Then automatic spending follows skills.pool.auto_invest exactly like single-player ("Companions and family"
    /// leaves each player's own character to that player); otherwise every pooled hero is spent automatically, so no
    /// pool piles up unspendable.
    /// </summary>
    internal static class CoopSkillSpending
    {
        private static string _logged;

        internal static bool ManualAllowed
            => NetworkRole.CoopActive && Settings.On(K.SkillsPoolCoopRequests) && SkillRequestServer.HookReady
               && !(NetworkRole.IsCoopClient && SkillRequestClient.HostRefused);

        internal static void Reset() => _logged = null;

        /// <summary>
        /// Logs the mode in force the first time a campaign asks (hourly tick, skill tree window), and again only if it
        /// changes. Co-op only.
        /// </summary>
        internal static void LogMode()
        {
            if (!NetworkRole.CoopActive) return;
            try
            {
                var text = Describe();
                if (text == _logged) return;
                _logged = text;
                Log.Info("Skills (co-op " + NetworkRole.Name + "): " + text + ".");
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("skill pool mode", ex, SkillRequestServer.FeatureId);
            }
        }

        /// <summary>Who spends pools (and on a client whether this game can send requests).</summary>
        internal static string Describe()
        {
            var text = ManualAllowed
                ? "players spend their own pools and pick perks in the skill tree (requests over Coop's chat, checked by the host); automatic spending follows "
                  + K.SkillsPoolAutoInvest + " = " + SettingsCatalog.Get(K.SkillsPoolAutoInvest).Format(Settings.Int(K.SkillsPoolAutoInvest))
                : "the host spends every pool automatically and perks are picked in the game's character screen (" + WhyNotManual() + ")";
            if (NetworkRole.IsCoopClient)
                text += "; this game " + (SkillRequestClient.Active ? "sends skill tree requests" : "shows the skill tree read-only");
            return text;
        }

        private static string WhyNotManual()
        {
            if (!Settings.On(K.SkillsPoolCoopRequests)) return K.SkillsPoolCoopRequests + " is off";
            if (NetworkRole.IsCoopClient && SkillRequestClient.HostRefused) return "the host turned spending requests down this session";
            if (!CoopChat.ServerHooked || !SkillRequestServer.RouterPatched()) return "Coop's chat router isn't hooked";
            if (!SkillPoolService.Available) return "this game version doesn't expose the skill XP methods";
            return "unknown reason";
        }
    }
}
