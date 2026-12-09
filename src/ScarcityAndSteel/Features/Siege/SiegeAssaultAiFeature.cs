using System;
using System.Globalization;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Siege
{
    /// <summary>
    /// Besieging AI respects the defence: it assaults only with siege.ai.assault_ratio x the defenders' strength and,
    /// with siege.ai.require_engine, a battering ram or siege tower built (or a wall section down). Otherwise it keeps
    /// the siege up. Only the assault decision changes (<see cref="SiegeAssaultDecisionPatch"/>); which settlement to
    /// besiege is the war package's.
    /// </summary>
    public sealed class SiegeAssaultAiFeature : Feature
    {
        internal const string FeatureId = "siege.ai";

        public override string Id => FeatureId;

        public override string ToggleKey => K.SiegeAi;

        public override string Describe()
        {
            return "AI assaults " + (Enabled ? "need " : "unchanged (would need ") +
                   Settings.Double(K.SiegeAiAssaultRatio).ToString("0.##", CultureInfo.InvariantCulture) + "x the defenders' strength" +
                   (Settings.On(K.SiegeAiRequireEngine) ? " and a ram, tower or breach" : "") + (Enabled ? "" : ")") +
                   "; held back " + SiegeAssaultReadiness.HeldBack + " time(s) this session";
        }
    }

    /// <summary>
    /// Postfix on the AI's private "is starting the assault logical now" check (BesiegerCamp; reached only through
    /// IsReadyToBesiege from MobilePartyAi.GetBesiegeBehavior). It can only turn a yes into a no. Coop replaces the
    /// method with a Prefix of its own (same rules, written for its dedicated server); Harmony still runs this Postfix
    /// on the result, so the rule holds in co-op too. Runs where the campaign AI runs (the authority) and never reads
    /// the main party (absent on a dedicated server).
    /// </summary>
    [HarmonyPatch(typeof(BesiegerCamp), "StartingAssaultOnBesiegedSettlementIsLogical")]
    internal static class SiegeAssaultDecisionPatch
    {
        [HarmonyPostfix]
        private static void Postfix(BesiegerCamp __instance, ref bool __result)
        {
            if (!__result) return;
            try
            {
                if (!Settings.On(K.SiegeAi) || !NetworkRole.IsAuthority) return;
                if (!SiegeAssaultReadiness.Allows(__instance)) __result = false;
            }
            catch (Exception ex)
            {
                Log.Error(SiegeAssaultAiFeature.FeatureId, ex, "assault decision");
            }
        }
    }

    /// <summary>The strength comparison behind <see cref="SiegeAssaultDecisionPatch"/>, with the game's own party filters.</summary>
    internal static class SiegeAssaultReadiness
    {
        /// <summary>Assaults held back since the game started (for sns.status).</summary>
        internal static int HeldBack { get; private set; }

        internal static bool Allows(BesiegerCamp camp)
        {
            var settlement = camp?.SiegeEvent?.BesiegedSettlement;
            if (settlement == null) return true;

            var defenders = DefenderStrength(settlement);
            var attackers = AttackerStrength(camp);
            var engine = HasAssaultEngine(camp) || WallBreached(settlement);
            var ratio = Settings.Double(K.SiegeAiAssaultRatio);
            if (SiegeBalance.AssaultAllowed(attackers, defenders, ratio, Settings.On(K.SiegeAiRequireEngine), engine)) return true;

            HeldBack++;
            Log.Debug("[" + SiegeAssaultAiFeature.FeatureId + "] assault on " + settlement.Name + " held back: attackers " +
                      attackers.ToString("0", CultureInfo.InvariantCulture) + " vs defenders " +
                      defenders.ToString("0", CultureInfo.InvariantCulture) + " (needs " + ratio.ToString("0.##", CultureInfo.InvariantCulture) +
                      "x), engine or breach " + (engine ? "yes" : "no"));
            return false;
        }

        /// <summary>Same parties as the game counts: mobile parties inside the settlement that fight (or militia/garrison).</summary>
        private static float DefenderStrength(Settlement settlement)
        {
            var total = 0f;
            foreach (var party in settlement.GetInvolvedPartiesForEventType(MapEvent.BattleTypes.Siege))
            {
                var mobile = party?.MobileParty;
                if (mobile == null || !party.IsMobile || mobile.CurrentSettlement != settlement) continue;
                if (mobile.Aggressiveness > 0.01f || mobile.IsMilitia || mobile.IsGarrison) total += party.CalculateCurrentStrength();
            }

            return total;
        }

        private static float AttackerStrength(BesiegerCamp camp)
        {
            var total = 0f;
            foreach (var party in camp.GetInvolvedPartiesForEventType(MapEvent.BattleTypes.Siege))
            {
                if (party != null) total += party.CalculateCurrentStrength();
            }

            return total;
        }

        private static bool HasAssaultEngine(BesiegerCamp camp)
        {
            var engines = camp.SiegeEngines;
            if (engines == null) return false;
            foreach (var progress in engines.AllSiegeEngines())
            {
                if (progress == null || !progress.IsConstructed) continue;
                var type = progress.SiegeEngine;
                if (type == DefaultSiegeEngineTypes.Ram || type == DefaultSiegeEngineTypes.ImprovedRam ||
                    type == DefaultSiegeEngineTypes.SiegeTower || type == DefaultSiegeEngineTypes.HeavySiegeTower) return true;
            }

            return false;
        }

        private static bool WallBreached(Settlement settlement)
        {
            var walls = settlement.SettlementWallSectionHitPointsRatioList;
            if (walls == null) return false;
            foreach (var ratio in walls)
            {
                if (ratio <= 0f) return true;
            }

            return false;
        }
    }
}
