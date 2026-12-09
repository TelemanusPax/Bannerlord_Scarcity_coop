using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HarmonyLib;
using ScarcityAndSteel.Core.Culture;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.TownManagement;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.Culture
{
    /// <summary>
    /// "The Culture transition info should be in the manage Town/Castle Menu, not on the Name in the main world Map":
    /// the culture mixture moved from the map's names (culture.nameplate.enabled, now off by default) to the
    /// Governance window's "Culture" section and a "Culture" row in the game's Manage town screen. Display only: the
    /// mixture is replayed on every machine (docs/features/culture.md), so players' games read their own copy.
    /// </summary>
    internal static class CultureDisplay
    {
        internal const string FeatureId = "culture.info";

        public static string NameOf(string cultureId)
        {
            if (string.IsNullOrEmpty(cultureId)) return "none";
            var culture = MBObjectManager.Instance?.GetObject<CultureObject>(cultureId);
            return culture?.Name?.ToString() ?? cultureId;
        }

        public static string Percent(int parts) => (parts / 10000d).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%";

        /// <summary>The settlement's mixture, or null (no campaign data, feature off, not a town, castle or village).</summary>
        public static MixtureEntry EntryOf(Settlement settlement)
        {
            if (!Settings.On(K.CultureMixture)) return null;
            var behavior = CultureMixtureBehavior.Instance;
            return behavior != null && behavior.IsReady ? behavior.EntryOf(settlement) : null;
        }

        public static List<KeyValuePair<string, int>> Shares(MixtureEntry entry)
        {
            var parts = entry.Parts.Where(p => p.Value > 0).ToList();
            parts.Sort((a, b) => a.Value != b.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
            return parts;
        }

        /// <summary>Several lines: the shares, the builders, the realm and the last day's movement.</summary>
        public static string Summary(Settlement settlement, MixtureEntry entry)
        {
            var sb = new StringBuilder();
            foreach (var share in Shares(entry).Take(6)) sb.AppendLine(NameOf(share.Key) + ": " + Percent(share.Value));
            sb.AppendLine("Built by: " + NameOf(entry.BuilderCulture) + " (menus, scenes and meeting places keep it)");
            if (!string.IsNullOrEmpty(entry.RealmCulture))
                sb.AppendLine("Realm's culture: " + NameOf(entry.RealmCulture) + ", held " + entry.TenureDays + " days");
            sb.Append("Moved on the last day: " + Percent(entry.MovedToday));
            return sb.ToString();
        }
    }

    internal sealed class CultureSection : GovernanceSection
    {
        public override string Id => "culture";

        public override string Title => "Culture";

        public override int Order => 40;

        public override bool AppliesTo(Settlement settlement) => settlement != null && (settlement.IsTown || settlement.IsCastle || settlement.IsVillage);

        public override void Build(Settlement settlement, PanelContent content)
        {
            var entry = CultureDisplay.EntryOf(settlement);
            if (entry == null)
            {
                content.Text(Settings.On(K.CultureMixture)
                    ? "No culture data for this settlement yet."
                    : "Settlement culture is switched off in this campaign: it keeps its culture.");
                return;
            }

            content.Text("Every settlement holds a share of each culture that drifts a little every day, pulled by its " +
                         "neighbours, its villages, its governor and the realm that holds it. The realm's pull grows the " +
                         "longer it holds the land: a conquered town turns in about one to three years.");
            foreach (var share in CultureDisplay.Shares(entry).Take(6))
            {
                content.Meter(CultureDisplay.NameOf(share.Key), share.Value / 1000000f, CultureDisplay.Percent(share.Value));
            }

            content.Line("Shows as", CultureDisplay.NameOf(settlement.Culture?.StringId),
                "Militia, villagers, townsfolk, tournament fighters and new notables follow the leading culture.");
            content.Line("Built by", CultureDisplay.NameOf(entry.BuilderCulture),
                "The stones stay: menu backgrounds, meeting scenes and town scenes keep the builders' culture.");
            if (!string.IsNullOrEmpty(entry.RealmCulture))
                content.Line("Realm's culture", CultureDisplay.NameOf(entry.RealmCulture) + ", held " + entry.TenureDays + " days",
                    "The longer the realm holds the settlement, the stronger its pull.");
            content.Line("Moved on the last day", CultureDisplay.Percent(entry.MovedToday));

            var notables = CultureCommon.LivingNotables(settlement)
                .GroupBy(h => h.Culture?.StringId ?? "", StringComparer.Ordinal)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => g.Count() + " " + CultureDisplay.NameOf(g.Key)).ToList();
            if (notables.Count > 0)
                content.Line("Notables", string.Join(", ", notables),
                    "After a conquest notables adopt the new culture one at a time, least powerful first; their recruits follow.");
        }
    }

    public sealed class CultureInfoFeature : Feature
    {
        public override string Id => CultureDisplay.FeatureId;

        public override void OnLoad(Harmony harmony) => GovernancePanels.Register(new CultureSection());
    }

    /// <summary>The Manage town (and castle) screen gets a "Culture" row with the mixture in its tooltip.</summary>
    [HarmonyPatch(typeof(TownManagementVM), "RefreshTownManagementStats")]
    internal static class TownManagementCulturePatch
    {
        private static readonly AccessTools.FieldRef<TownManagementVM, Settlement> SettlementOf =
            AccessTools.FieldRefAccess<TownManagementVM, Settlement>("_settlement");

        private static void Postfix(TownManagementVM __instance)
        {
            try
            {
                var settlement = SettlementOf(__instance);
                var entry = CultureDisplay.EntryOf(settlement);
                var list = __instance.MiddleSecondTextList;
                if (entry == null || list == null) return;
                var leader = CultureDisplay.Shares(entry).FirstOrDefault();
                var title = new TextObject("{=sns_culture_row}Culture: {CULTURE}");
                title.SetTextVariable("CULTURE", CultureDisplay.NameOf(leader.Key));
                var tooltip = CultureDisplay.Summary(settlement, entry);
                list.Add(new TownManagementDescriptionItemVM(title, (int)Math.Round(leader.Value / 10000d), 0,
                    TownManagementDescriptionItemVM.DescriptionType.Loyalty,
                    new BasicTooltipViewModel((Func<string>)(() => tooltip))));
            }
            catch (Exception ex)
            {
                Log.Error(CultureDisplay.FeatureId, ex, "Manage town culture row");
            }
        }
    }
}
