using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Towns
{
    /// <summary>
    /// "City Upgrades aka Projects, when completed, should have some sort of visible counter or icon that can be seen
    /// on the world map": a town's or castle's development is the number of building levels completed beyond each
    /// building type's start level (daily projects don't count). Built only from synchronised state (Coop syncs
    /// Town.Buildings and Building.CurrentLevel), so every machine shows the same number. The nameplate reads a
    /// snapshot the game thread publishes daily, when a building's level changes and when a session starts, because
    /// nameplates refresh on worker threads.
    /// </summary>
    internal static class Development
    {
        private static IReadOnlyDictionary<string, int> _levels = new Dictionary<string, int>();

        /// <summary>Building levels completed beyond the start levels (non-daily buildings only).</summary>
        public static int LevelOf(Town town)
        {
            if (town?.Buildings == null) return 0;
            var total = 0;
            foreach (var building in town.Buildings)
            {
                var type = building?.BuildingType;
                if (type == null || type.IsDailyProject) continue;
                total += Math.Max(0, building.CurrentLevel - type.StartLevel);
            }

            return total;
        }

        /// <summary>The published level of a settlement, or -1 when there is none (villages, no campaign yet).</summary>
        public static int Published(string settlementId)
        {
            if (settlementId == null) return -1;
            var levels = Volatile.Read(ref _levels);
            return levels.TryGetValue(settlementId, out var level) ? level : -1;
        }

        /// <summary>Game thread: recomputes every town and castle and lets nameplates recompose.</summary>
        public static void Publish()
        {
            var levels = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var settlement in Settlement.All)
            {
                if (settlement?.Town == null) continue;
                levels[settlement.StringId] = LevelOf(settlement.Town);
            }

            Volatile.Write(ref _levels, levels);
            SettlementNameplates.Touch();
        }

        public static void Clear()
        {
            Volatile.Write(ref _levels, new Dictionary<string, int>());
            SettlementNameplates.Touch();
        }
    }

    /// <summary>Publishes development levels on every machine with a player (display only, no state of its own).</summary>
    internal sealed class DevelopmentBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, _ => Safe(Development.Publish));
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, () => Safe(Development.Publish));
            CampaignEvents.OnBuildingLevelChangedEvent.AddNonSerializedListener(this, (town, building, change) => Safe(Development.Publish));
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static void Safe(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Log.Error(DevelopmentFeature.FeatureId, ex, "publishing development levels");
            }
        }
    }

    public sealed class DevelopmentFeature : Feature
    {
        internal const string FeatureId = "towns.development";

        public override string Id => FeatureId;

        public override void OnLoad(HarmonyLib.Harmony harmony)
        {
            GovernancePanels.Register(new DevelopmentSection());

            // A switched setting (development or culture on the names) shows at once.
            Settings.Changed += SettlementNameplates.Touch;
        }

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            if (NetworkRole.HasLocalPlayer) starter.AddBehavior(new DevelopmentBehavior());
        }

        public override void OnGameEnd(Game game) => Development.Clear();

        public override string Describe() => Settings.On(K.TownsDevelopmentNameplate) ? "development shown on the map" : "development not on the map";
    }

    /// <summary>The Governance window's "Development" section: the counter and the buildings behind it.</summary>
    internal sealed class DevelopmentSection : GovernanceSection
    {
        public override string Id => "development";

        public override string Title => "Development";

        public override int Order => 30;

        public override bool AppliesTo(Settlement settlement) => settlement?.Town != null;

        public override void Build(Settlement settlement, PanelContent content)
        {
            var town = settlement.Town;
            var level = Development.LevelOf(town);
            content.Line("Development", level.ToString(CultureInfo.InvariantCulture),
                "Building levels completed beyond the ones every " + (town.IsCastle ? "castle" : "town") +
                " starts with. The campaign map shows it after the name, for example \"" + settlement.Name + " [" + level + "]\".");
            foreach (var building in town.Buildings.Where(b => b?.BuildingType != null && !b.BuildingType.IsDailyProject)
                         .OrderByDescending(b => b.CurrentLevel - b.BuildingType.StartLevel)
                         .ThenBy(b => b.BuildingType.StringId, StringComparer.Ordinal))
            {
                var gained = building.CurrentLevel - building.BuildingType.StartLevel;
                content.Line(building.Name?.ToString() ?? building.BuildingType.StringId,
                    "level " + building.CurrentLevel + " of " + BuildingType.MaxLevel +
                    (gained > 0 ? " (+" + gained + ")" : ""),
                    building.Explanation?.ToString(), gained > 0 ? PanelTone.Good : PanelTone.Neutral);
            }
        }
    }
}
