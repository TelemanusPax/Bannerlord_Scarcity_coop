using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Middle-earth (DECISIONS ME21): a conquered fief changes culture at once. Tales from the Age of Men turns a conquered
    /// town or castle and its villages to the new owner clan's culture at its first daily check a day or more after the
    /// conquest (its own setting Days To Convert), replacing the notables of the old culture and emptying every recruit
    /// slot; its own rules keep the Free Peoples and the Shadow apart (they can't recruit each other's troops, and such
    /// troops desert). With recruit.conquest.at_once, on the authority, the hour after the fighting at a conquered town or
    /// castle is over (no battle or siege there), this mod runs TAOM's own daily check with its wait already passed, so
    /// TAOM converts it then (<see cref="TaomConversion"/>); other conversions still waiting land with it. The place keeps
    /// its number of recruits, of the new culture, through <see cref="ConvertedFiefRecruitsPatch"/> (DECISIONS ME6).
    /// TAOM's methods are found by name at run time (TAOM's terms: nothing of TAOM is copied or changed); without them TAOM
    /// converts at its own time, and the log says so.
    /// </summary>
    public sealed class ConquestCultureFeature : Feature
    {
        internal const string FeatureId = "recruit.conquest";

        public override string Id => FeatureId;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            if (GameWorld.MiddleEarth) starter.AddBehavior(new ConquestCultureBehavior());
        }

        public override string Describe()
        {
            if (!GameWorld.MiddleEarth) return null;
            return "conquered fiefs change culture " + (Settings.On(K.RecruitConquestAtOnce) ? TaomConversion.Found ? "within the hour" : "at TAOM's time (its conversion NOT found)" : "at TAOM's time")
                   + "; their recruits " + (ConvertedFiefRecruitsPatch.Installed ? "kept" : "NOT kept (TAOM's conversion not patched)");
        }
    }

    /// <summary>Notes conquered towns and castles and has TAOM convert them the hour the fighting there is over.</summary>
    internal sealed class ConquestCultureBehavior : CampaignBehaviorBase
    {
        // Not saved: a fief conquered just before a save converts at TAOM's own time after loading.
        private readonly List<string> _waiting = new List<string>();

        public override void RegisterEvents()
        {
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnOwnerChanged);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private void OnOwnerChanged(Settlement settlement, bool openToClaim, Hero newOwner, Hero oldOwner, Hero capturerHero,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            try
            {
                if (!NetworkRole.IsAuthority || !Settings.On(K.RecruitConquestAtOnce)) return;
                if (settlement == null || !(settlement.IsTown || settlement.IsCastle) || _waiting.Contains(settlement.StringId)) return;
                _waiting.Add(settlement.StringId);
            }
            catch (Exception ex)
            {
                Log.Error(ConquestCultureFeature.FeatureId, ex, "owner changed");
            }
        }

        private void OnHourlyTick()
        {
            if (_waiting.Count == 0) return;
            try
            {
                if (!NetworkRole.IsAuthority || !Settings.On(K.RecruitConquestAtOnce))
                {
                    _waiting.Clear();
                    return;
                }

                var names = new List<string>();
                for (var i = _waiting.Count - 1; i >= 0; i--)
                {
                    var settlement = Settlement.Find(_waiting[i]);
                    if (settlement != null && (settlement.Party?.MapEvent != null || settlement.SiegeEvent != null)) continue;
                    _waiting.RemoveAt(i);
                    if (settlement != null) names.Add(settlement.Name?.ToString() ?? settlement.StringId);
                }

                if (names.Count > 0) TaomConversion.RunNow(names);
            }
            catch (Exception ex)
            {
                Log.Error(ConquestCultureFeature.FeatureId, ex, "hourly");
            }
        }
    }

    /// <summary>
    /// TAOM's culture conversion service, found at run time: the campaign behaviour
    /// TAOM.Features.CultureConversion.Hooks.CultureConversionBehavior keeps it in its field <c>_service</c>
    /// (ICultureConversionService.RunDailyChecks(double nowDays)); the service (CultureConversionService) keeps its settings
    /// in <c>_settings</c> (ICultureConversionSettingsProvider.RequiredHoldDays, TAOM's Days To Convert). RunDailyChecks
    /// converts every waiting fief whose wait (nowDays minus the conquest day) has reached RequiredHoldDays and uses the day
    /// for nothing else (read in TAOM v2.0.42.3); given today plus the wait it converts the waiting fiefs now, through all
    /// of TAOM's own checks (switched on, the owner unchanged, and the stable loyalty TAOM can be set to wait for).
    /// </summary>
    internal static class TaomConversion
    {
        private const string BehaviorType = "TAOM.Features.CultureConversion.Hooks.CultureConversionBehavior";
        private const string ServiceType = "TAOM.Features.CultureConversion.ICultureConversionService";
        private const string ServiceClass = "TAOM.Features.CultureConversion.CultureConversionService";
        private const string SettingsType = "TAOM.Features.CultureConversion.ICultureConversionSettingsProvider";

        private static bool _resolved;
        private static FieldInfo _service;
        private static MethodInfo _run;
        private static FieldInfo _settings;
        private static MethodInfo _holdDays;
        private static bool _warned;

        internal static bool Found
        {
            get
            {
                Resolve();
                return _service != null;
            }
        }

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                var behavior = AccessTools.TypeByName(BehaviorType);
                var service = AccessTools.TypeByName(ServiceType);
                var serviceClass = AccessTools.TypeByName(ServiceClass);
                var settings = AccessTools.TypeByName(SettingsType);
                _service = behavior == null ? null : AccessTools.Field(behavior, "_service");
                _run = service == null ? null : AccessTools.Method(service, "RunDailyChecks", new[] { typeof(double) });
                _settings = serviceClass == null ? null : AccessTools.Field(serviceClass, "_settings");
                _holdDays = settings == null ? null : AccessTools.PropertyGetter(settings, "RequiredHoldDays");
            }
            catch (Exception ex)
            {
                Log.Error(ConquestCultureFeature.FeatureId, ex, "finding TAOM's culture conversion");
            }

            if (_service == null || _run == null || _settings == null || _holdDays == null || _holdDays.ReturnType != typeof(int))
            {
                _service = null;
                Log.Warn("[" + ConquestCultureFeature.FeatureId + "] TAOM's culture conversion not found (another TAOM version?): conquered fiefs change culture at TAOM's own time.");
            }
        }

        internal static void RunNow(List<string> conquered)
        {
            if (!Found) return;
            var behavior = Campaign.Current?.GetCampaignBehaviors<CampaignBehaviorBase>()?.FirstOrDefault(b => b != null && b.GetType().FullName == BehaviorType);
            var service = behavior == null ? null : _service.GetValue(behavior);
            var settings = service != null && _settings.DeclaringType != null && _settings.DeclaringType.IsInstanceOfType(service) ? _settings.GetValue(service) : null;
            if (settings == null)
            {
                if (!_warned) Log.Warn("[" + ConquestCultureFeature.FeatureId + "] TAOM's culture conversion isn't running in this campaign: conquered fiefs change culture at TAOM's own time.");
                _warned = true;
                return;
            }

            var hold = (int)_holdDays.Invoke(settings, null);
            Log.Info("[" + ConquestCultureFeature.FeatureId + "] the fighting is over at " + string.Join(", ", conquered)
                     + ": TAOM converts the fiefs waiting for their new culture now (its wait: " + hold + " day(s)).");
            _run.Invoke(service, new object[] { CampaignTime.Now.ToDays + Math.Max(0, hold) + 0.01 });
        }
    }
}
