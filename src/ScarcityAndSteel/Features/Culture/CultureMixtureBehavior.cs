using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ScarcityAndSteel.Core.Culture;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Culture
{
    /// <summary>
    /// Owns the culture mixture of every town, castle and village (spec section 9) and advances it once a day.
    ///
    /// Co-op: the step is replayed on every machine (server and clients) from synchronised inputs (settlement
    /// owners' realms, governors, notables) starting from the same saved state, and it is deterministic, so every
    /// machine computes the same mixtures. Its results (Settlement.Culture, notables' Hero.Culture) are written
    /// locally on each machine; Coop does not replicate our direct field writes, and does not need to.
    /// </summary>
    internal sealed class CultureMixtureBehavior : CampaignBehaviorBase
    {
        internal const string FeatureId = "culture.mixture";
        private const string SaveKey = "sns_culture_v1";
        private const int MaxCatchUpDays = 84;
        private const int ShownPartsFloor = 5000;

        private static CultureMixtureBehavior _instance;

        private readonly Dictionary<string, Settlement> _settlements = new Dictionary<string, Settlement>(StringComparer.Ordinal);
        private readonly Dictionary<string, CultureObject> _cultures = new Dictionary<string, CultureObject>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _shortNames = new Dictionary<string, string>(StringComparer.Ordinal);
        private MixtureState _state;
        private MixtureMap _map;
        private double _mapRadius = double.NaN;

        static CultureMixtureBehavior()
        {
            Settings.Changed += OnSettingsChanged;
        }

        public CultureMixtureBehavior()
        {
            _instance = this;
        }

        /// <summary>The behaviour of the running campaign, or null outside a campaign.</summary>
        internal static CultureMixtureBehavior Instance => _instance;

        internal bool IsReady => _state != null && _map != null;

        internal static void Forget()
        {
            _instance = null;
            NameplateText.Publish(null);
        }

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                string text = null;
                if (dataStore.IsSaving && _state != null) text = MixtureSerializer.Write(_state);
                SavedTextStore.Sync(dataStore, SaveKey, ref text);
                if (!dataStore.IsLoading) return;
                if (text == null)
                {
                    _state = null;
                    Log.Info("[" + FeatureId + "] No culture data in this save; every settlement starts 100% its current culture.");
                    return;
                }

                _state = MixtureSerializer.Read(text, out var problem);
                if (problem != null)
                {
                    Log.Warn("[" + FeatureId + "] " + problem + (_state == null ? "; starting fresh." : "; those settlements start fresh."));
                }
            }
            catch (Exception ex)
            {
                _state = null;
                Log.Error(FeatureId, ex, "SyncData");
            }
        }

        // ------------------------------------------------------------------ lifecycle

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                BuildMap();
                if (_state == null) _state = new MixtureState();
                var current = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var kv in _settlements) current[kv.Key] = CultureCommon.MainCultureId(kv.Value.Culture);
                var added = CultureDrift.EnsureEntries(_map, _state, current, ReadInputs(), Settings.Int(K.CultureInitialTenureDays));
                var today = CultureCommon.Today();
                if (_state.LastStepDay < 0 || _state.LastStepDay > today) _state.LastStepDay = today;
                ApplyCultures(false);
                PublishDisplay();
                Log.Info("[" + FeatureId + "] " + _map.Count + " settlements, " + added + " new; day " + _state.LastStepDay +
                         ", fingerprint " + _state.Fingerprint() + ".");
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "session launch");
            }
        }

        private void OnDailyTick()
        {
            try
            {
                Advance();
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "daily step");
            }
        }

        /// <summary>Safety net: if daily ticks were missed (more than a day behind), catch up on the next hour.</summary>
        private void OnHourlyTick()
        {
            try
            {
                if (IsReady && Settings.On(K.CultureMixture) && CultureCommon.Today() - _state.LastStepDay > 1) Advance();
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "hourly catch-up");
            }
        }

        private void Advance()
        {
            if (!IsReady) return;
            var today = CultureCommon.Today();
            if (!Settings.On(K.CultureMixture))
            {
                // Switched off: no drift and no tenure while off; the builders' cultures show again.
                _state.LastStepDay = today;
                ApplyCultures(false);
                PublishDisplay();
                return;
            }

            var steps = 0;
            while (_state.LastStepDay < today && steps < MaxCatchUpDays)
            {
                StepOnce();
                _state.LastStepDay++;
                steps++;
            }

            if (_state.LastStepDay < today)
            {
                Log.Warn("[" + FeatureId + "] " + (today - _state.LastStepDay) + " missed day(s) skipped after catching up " + steps + ".");
                _state.LastStepDay = today;
            }

            if (steps == 0) return;
            ApplyCultures(true);
            PublishDisplay();
            Log.Debug("[" + FeatureId + "] day " + _state.LastStepDay + " fingerprint " + _state.Fingerprint());
        }

        private void StepOnce()
        {
            if (Settings.Double(K.CultureRadius) != _mapRadius) BuildMap();
            CultureDrift.Step(_map, _state, ReadInputs(), ReadParameters());
            if (Settings.On(K.CultureNotables)) ConvertNotables();
        }

        private static void OnSettingsChanged()
        {
            var behavior = _instance;
            if (behavior == null || !behavior.IsReady) return;
            try
            {
                behavior.ApplyCultures(false);
                behavior.PublishDisplay();
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "settings changed");
            }
        }

        // ------------------------------------------------------------------ inputs

        private void BuildMap()
        {
            _settlements.Clear();
            var sites = new List<MixtureSite>();
            foreach (var s in Settlement.All)
            {
                if (!CultureCommon.TakesPart(s) || string.IsNullOrEmpty(s.StringId) || _settlements.ContainsKey(s.StringId)) continue;
                _settlements[s.StringId] = s;
                var kind = s.IsTown ? SettlementKind.Town : s.IsCastle ? SettlementKind.Castle : SettlementKind.Village;
                var position = s.GetPosition2D;
                var bound = s.IsVillage ? s.Village?.Bound?.StringId : null;
                sites.Add(new MixtureSite(s.StringId, kind, position.x, position.y, bound));
            }

            _mapRadius = Settings.Double(K.CultureRadius);
            _map = new MixtureMap(sites, _mapRadius);
        }

        private Dictionary<string, SiteInputs> ReadInputs()
        {
            var inputs = new Dictionary<string, SiteInputs>(StringComparer.Ordinal);
            for (var i = 0; i < _map.Count; i++)
            {
                var id = _map[i].Id;
                if (!_settlements.TryGetValue(id, out var s)) continue;
                var realm = CultureCommon.MainCultureId(s.MapFaction?.Culture);
                string governor = null;
                if (!s.IsVillage)
                {
                    var hero = s.Town?.Governor;
                    if (hero != null && hero.IsAlive) governor = CultureCommon.MainCultureId(hero.Culture);
                }

                inputs[id] = new SiteInputs(realm, governor);
            }

            return inputs;
        }

        private static DriftParameters ReadParameters() => new DriftParameters
        {
            Radius = Settings.Double(K.CultureRadius),
            NeighbourPull = Settings.Double(K.CultureNeighbourPull),
            BoundPull = Settings.Double(K.CultureBoundPull),
            TownSource = Settings.Double(K.CultureTownSource),
            CastleSource = Settings.Double(K.CultureCastleSource),
            VillageSource = Settings.Double(K.CultureVillageSource),
            TownInertia = Settings.Double(K.CultureTownInertia),
            CastleInertia = Settings.Double(K.CultureCastleInertia),
            VillageInertia = Settings.Double(K.CultureVillageInertia),
            GovernorPull = Settings.Double(K.CultureGovernorPull),
            VillageGovernorFactor = Settings.Double(K.CultureVillageGovernorFactor),
            RealmBase = Settings.Double(K.CultureRealmBase),
            RealmGrowth = Settings.Double(K.CultureRealmGrowth)
        };

        // ------------------------------------------------------------------ outputs

        /// <summary>"The notables come over": at most one notable per settlement per day adopts the culture it lacks.</summary>
        private void ConvertNotables()
        {
            var threshold = Settings.Double(K.CultureNotablesThreshold);
            for (var i = 0; i < _map.Count; i++)
            {
                var id = _map[i].Id;
                var entry = _state.Find(id);
                if (entry == null || !_settlements.TryGetValue(id, out var settlement)) continue;
                var notables = CultureCommon.LivingNotables(settlement);
                if (notables.Count == 0) continue;
                var views = new List<NotableView>(notables.Count);
                foreach (var hero in notables) views.Add(new NotableView(hero.StringId, hero.Culture?.StringId, hero.Power));
                var pick = NotableConversion.Choose(views, entry, threshold, out var newCulture);
                if (pick < 0) continue;
                var culture = Culture(newCulture);
                if (culture == null) continue;
                var notable = notables[pick];
                Log.Debug("[" + FeatureId + "] " + notable.Name + " of " + settlement.Name + " adopts " + newCulture + " (was " +
                          notable.Culture?.StringId + ").");
                notable.Culture = culture;
            }
        }

        /// <summary>
        /// Sets each settlement's culture field: the leading culture of its mixture while the mixture and "the people
        /// change" are on (that culture's militia, villagers, townsfolk and new notables appear), otherwise the
        /// builders' culture.
        /// </summary>
        private void ApplyCultures(bool announce)
        {
            if (_state == null) return;
            var follow = Settings.On(K.CultureMixture) && Settings.On(K.CulturePopulation);
            foreach (var kv in _settlements)
            {
                var entry = _state.Find(kv.Key);
                if (entry == null) continue;
                var settlement = kv.Value;
                var currentId = settlement.Culture?.StringId;
                var wanted = follow ? entry.Leader(currentId) : entry.BuilderCulture;
                if (wanted == null || string.Equals(wanted, currentId, StringComparison.Ordinal)) continue;
                var culture = Culture(wanted);
                if (culture == null) continue;
                settlement.Culture = culture;
                if (!announce) continue;
                var text = settlement.Name + ": most of its people are now " + culture.Name + " (" + MixtureText(entry, 3) + ").";
                Log.Info("[" + FeatureId + "] " + text);
                if (NetworkRole.HasLocalPlayer) InformationManager.DisplayMessage(new InformationMessage(text));
            }
        }

        private void PublishDisplay()
        {
            if (!NetworkRole.HasLocalPlayer || _state == null) return;
            if (!Settings.On(K.CultureMixture) || !Settings.On(K.CultureNameplate))
            {
                NameplateText.Publish(null);
                return;
            }

            var mixedBelow = (int)Math.Round(Settings.Double(K.CultureNameplateMixedBelow) * CultureDrift.Million);
            var movedFrom = (int)Math.Round(Settings.Double(K.CultureNameplateMovedFromPercent) * 10000);
            var maxCultures = Settings.Int(K.CultureNameplateMaxCultures);
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in _settlements)
            {
                var entry = _state.Find(kv.Key);
                var text = MixtureDisplay.Describe(entry, ShortName, maxCultures, ShownPartsFloor, mixedBelow, movedFrom);
                if (!string.IsNullOrEmpty(text)) texts[kv.Key] = text;
            }

            NameplateText.Publish(texts);
        }

        // ------------------------------------------------------------------ queries

        internal MixtureEntry EntryOf(Settlement settlement) => settlement == null ? null : _state?.Find(settlement.StringId);

        internal string Describe()
        {
            if (!IsReady) return "no campaign data yet";
            int mixed = 0, turned = 0;
            foreach (var kv in _settlements)
            {
                var entry = _state.Find(kv.Key);
                if (entry == null) continue;
                if (entry.PartsOf(entry.Leader()) < 995000) mixed++;
                if (!string.Equals(entry.Leader(entry.BuilderCulture), entry.BuilderCulture, StringComparison.Ordinal)) turned++;
            }

            return "day " + _state.LastStepDay + ", " + _map.Count + " settlements, " + mixed + " mixed, " + turned +
                   " turned from their builders' culture, fingerprint " + _state.Fingerprint();
        }

        internal string Report(string query)
        {
            if (!IsReady) return "No culture data: no campaign is running.";
            if (string.IsNullOrWhiteSpace(query))
            {
                var sb = new StringBuilder();
                sb.AppendLine("Culture mixture: " + Describe() + ". Role " + NetworkRole.Name + ".");
                sb.AppendLine("Compare the fingerprint on both machines in co-op; if they differ, rejoin to resync.");
                var list = new List<KeyValuePair<string, MixtureEntry>>();
                foreach (var kv in _settlements)
                {
                    var entry = _state.Find(kv.Key);
                    if (entry != null && entry.PartsOf(entry.Leader()) < 995000) list.Add(new KeyValuePair<string, MixtureEntry>(kv.Key, entry));
                }

                list.Sort((a, b) =>
                {
                    var c = a.Value.PartsOf(a.Value.Leader()).CompareTo(b.Value.PartsOf(b.Value.Leader()));
                    return c != 0 ? c : string.CompareOrdinal(a.Key, b.Key);
                });
                for (var i = 0; i < list.Count && i < 15; i++)
                {
                    sb.AppendLine("  " + _settlements[list[i].Key].Name + " (" + list[i].Key + "): " + MixtureText(list[i].Value, 4));
                }

                sb.Append("Usage: sns.culture <settlement name or id> for details.");
                return sb.ToString();
            }

            var settlement = FindSettlement(query.Trim());
            if (settlement == null) return "No town, castle or village named or with id '" + query + "'.";
            var e = EntryOf(settlement);
            if (e == null) return settlement.Name + " has no culture mixture.";
            var text = new StringBuilder();
            text.AppendLine(settlement.Name + " (" + settlement.StringId + "): " + MixtureText(e, 8));
            text.AppendLine("  shows " + settlement.Culture?.StringId + "; built by " + e.BuilderCulture + "; realm " + (e.RealmCulture ?? "none") +
                            ", tenure " + e.TenureDays + " day(s); moved " +
                            (e.MovedToday / 10000d).ToString("0.00", CultureInfo.InvariantCulture) + "% on the last step");
            foreach (var hero in CultureCommon.LivingNotables(settlement))
            {
                text.AppendLine("  notable " + hero.Name + ": " + hero.Culture?.StringId + ", power " +
                                hero.Power.ToString("0", CultureInfo.InvariantCulture));
            }

            return text.ToString().TrimEnd();
        }

        private Settlement FindSettlement(string query)
        {
            if (_settlements.TryGetValue(query, out var byId)) return byId;
            foreach (var kv in _settlements)
            {
                if (string.Equals(kv.Value.Name?.ToString(), query, StringComparison.OrdinalIgnoreCase)) return kv.Value;
            }

            return null;
        }

        private string MixtureText(MixtureEntry entry, int max)
        {
            var parts = new List<KeyValuePair<string, int>>(entry.Parts);
            parts.Sort((a, b) => a.Value != b.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
            var sb = new StringBuilder();
            for (var i = 0; i < parts.Count && i < max; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(ShortName(parts[i].Key)).Append(' ')
                    .Append((parts[i].Value / 10000d).ToString("0.0", CultureInfo.InvariantCulture)).Append('%');
            }

            return sb.ToString();
        }

        private CultureObject Culture(string id)
        {
            if (id == null) return null;
            if (_cultures.TryGetValue(id, out var culture)) return culture;
            culture = CultureCommon.FindCulture(id);
            if (culture != null) _cultures[id] = culture;
            return culture;
        }

        private string ShortName(string id)
        {
            if (id == null) return null;
            if (_shortNames.TryGetValue(id, out var name)) return name;
            name = MixtureDisplay.Abbreviate(Culture(id)?.Name?.ToString()) ?? id;
            _shortNames[id] = name;
            return name;
        }
    }
}
