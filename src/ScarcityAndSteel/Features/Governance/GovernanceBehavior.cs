using System;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Core.Governance;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Governance
{
    /// <summary>
    /// The government state (Core <see cref="GovState"/>): fief tax rates, realms' noble tax rates, days at or below
    /// the rebellion line and the noble tax on its way to rulers. Saved under one versioned key as text, so a save
    /// still loads without the mod; unreadable text starts fresh with a warning.
    /// <list type="bullet">
    /// <item>Authority (single-player, Coop's server): changes it: the daily tick (AI tax rates, rebellion days,
    /// ledgers of fallen realms), owner changes (a new owner starts a fresh rebellion count), and the players'
    /// requests "gov.tax" and "gov.noble_tax", refused unless the sender leads the owner clan / rules the realm.</item>
    /// <item>Players' games: have the state from the save they loaded, plus "gov.state" answers (asked for when the
    /// Governance window opens), which update the local copy the models and the window read.</item>
    /// </list>
    /// </summary>
    internal sealed class GovernanceBehavior : CampaignBehaviorBase
    {
        internal const string SaveKey = "sns_gov_v1";

        private static GovernanceBehavior _instance;
        private GovState _state = new GovState();

        public GovernanceBehavior()
        {
            _instance = this;
        }

        /// <summary>This game's state (null outside a campaign).</summary>
        public static GovState CurrentState => _instance?._state;

        internal static void Forget() => _instance = null;

        public override void RegisterEvents()
        {
            _instance = this;
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnSettlementOwnerChanged);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                string text = null;
                if (dataStore.IsSaving && _state != null) text = GovSerializer.Write(_state);
                SavedTextStore.Sync(dataStore, SaveKey, ref text);
                if (!dataStore.IsLoading) return;
                if (text == null)
                {
                    _state = new GovState();
                    Log.Info("[" + Gov.AreaId + "] No government data in this save: every fief starts at the default tax rate.");
                    return;
                }

                var loaded = GovSerializer.Read(text, out var problem);
                if (loaded == null)
                {
                    _state = new GovState();
                    Log.Warn("[" + Gov.AreaId + "] " + problem + "; starting fresh (default tax rates, no rebellion days).");
                    return;
                }

                _state = loaded;
                if (problem != null) Log.Warn("[" + Gov.AreaId + "] " + problem + ".");
                Log.Info("[" + Gov.AreaId + "] Loaded " + _state.TaxRates.Count + " tax rate(s), " + _state.NobleRates.Count +
                         " noble tax decree(s), fingerprint " + _state.Fingerprint() + ".");
            }
            catch (Exception ex)
            {
                _state = new GovState();
                Log.Error(Gov.AreaId, ex, "SyncData");
            }
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            if (!NetworkRole.HasLocalPlayer) return;
            try
            {
                GovMenus.Add(starter);
            }
            catch (Exception ex)
            {
                Log.Error(Gov.AreaId, ex, "menu options");
            }
        }

        // ------------------------------------------------------------------ authority: daily

        private void OnDailyTick()
        {
            if (!NetworkRole.IsAuthority || _state == null) return;
            try
            {
                CountRebellionDays();
            }
            catch (Exception ex)
            {
                Log.Error(Gov.AreaId, ex, "rebellion days");
            }

            try
            {
                AdjustAiTaxes();
            }
            catch (Exception ex)
            {
                Log.Error(Gov.AreaId, ex, "AI tax rates");
            }

            try
            {
                SettleFallenRealms();
            }
            catch (Exception ex)
            {
                Log.Error(Gov.AreaId, ex, "noble tax ledgers");
            }
        }

        /// <summary>Consecutive days each town spent at or below the rebellion line (castles never rebel).</summary>
        private void CountRebellionDays()
        {
            if (!Settings.On(K.GovRebellion))
            {
                _state.DaysBelow.Clear();
                return;
            }

            var line = Gov.RebellionLine();
            foreach (var settlement in Settlement.All)
            {
                if (settlement == null || !settlement.IsTown || settlement.Town == null) continue;
                var id = settlement.StringId;
                _state.SetDays(id, RebellionClock.Next(_state.Days(id), settlement.Town.Loyalty, line));
            }
        }

        /// <summary>AI lords move each fief's rate one step a day (Core <see cref="AiTax"/>); players' fiefs never change.</summary>
        private void AdjustAiTaxes()
        {
            if (!Settings.On(K.GovTax) || !Settings.On(K.GovTaxAi)) return;
            var ai = Gov.AiTaxParams();
            var p = Gov.ApprovalParams();
            var defaultRate = Gov.DefaultRate();
            var changed = 0;
            foreach (var settlement in Settlement.All)
            {
                if (!Gov.IsFief(settlement) || settlement.OwnerClan == null || GovPlayers.OwnedByPlayer(settlement)) continue;
                var town = Gov.ApprovalTown(settlement);
                if (town == null) continue;
                Approval.FoodShareOf(town.FoodStocks, town.FoodChange, p, out var food, out _);
                var current = Gov.TaxRate(settlement);
                var next = AiTax.Next(current, town.Loyalty, food != FoodState.Fed, ai);
                if (next == current) continue;
                _state.SetTaxRate(settlement.StringId, next, defaultRate);
                changed++;
            }

            if (changed > 0) Log.Debug("[" + Gov.AreaId + "] AI lords changed " + changed + " tax rate(s).");
        }

        /// <summary>Noble tax owed to a realm that fell goes to its last ruler (or is dropped when there is none).</summary>
        private void SettleFallenRealms()
        {
            if (_state.CrownLedger.Count == 0) return;
            foreach (var id in _state.CrownLedger.Keys.ToList())
            {
                var kingdom = Gov.FindKingdom(id);
                if (kingdom != null && !kingdom.IsEliminated) continue;
                var owed = _state.TakeFromLedger(id);
                var leader = kingdom?.RulingClan?.Leader;
                if (owed > 0 && leader != null && leader.IsAlive)
                    GiveGoldAction.ApplyBetweenCharacters(null, leader, owed, true);
                Log.Info("[" + Gov.AreaId + "] Realm " + id + " is gone: " + owed + " noble tax " +
                         (leader != null && leader.IsAlive ? "paid to its last ruler." : "dropped (no ruler)."));
            }
        }

        private void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim, Hero newOwner, Hero oldOwner,
            Hero capturerHero, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            if (!NetworkRole.IsAuthority || _state == null || settlement == null) return;
            try
            {
                _state.SetDays(settlement.StringId, 0);
            }
            catch (Exception ex)
            {
                Log.Error(Gov.AreaId, ex, "owner change");
            }
        }

        // ------------------------------------------------------------------ authority: players' requests

        /// <summary>"gov.tax": key = settlement StringId, body = rate in percent. Only the owner clan's leader.</summary>
        internal static string HandleTaxRequest(SnsRequest request)
        {
            var state = CurrentState;
            if (state == null) return "the government data isn't loaded";
            if (!Settings.On(K.GovTax)) return "fief tax rates are switched off in this game's settings";
            var settlement = Gov.FindSettlement(request.Key);
            if (!Gov.IsFief(settlement)) return "no town, castle or village '" + request.Key + "'";
            var lord = Gov.FiefLord(settlement);
            if (lord == null || request.Sender != lord)
                return "only the leader of the clan that owns " + Gov.Name(settlement) + " sets its taxes";
            if (!TaxRates.TryParse(request.Body, out var value)) return "'" + request.Body + "' is not a tax rate";
            var rate = TaxRates.Normalize(value, Gov.MaxRate(), Gov.RateStep());
            state.SetTaxRate(settlement.StringId, rate, Gov.DefaultRate());
            Log.Info("[" + Gov.AreaId + "] " + request.Sender.Name + " set the tax rate of " + Gov.Name(settlement) + " to " + Gov.Percent(rate) + ".");
            return null;
        }

        /// <summary>"gov.noble_tax": key = kingdom StringId, body = percent. Only the realm's ruler.</summary>
        internal static string HandleNobleTaxRequest(SnsRequest request)
        {
            var state = CurrentState;
            if (state == null) return "the government data isn't loaded";
            if (!Settings.On(K.GovNobleTax)) return "the noble tax is switched off in this game's settings";
            var kingdom = Gov.FindKingdom(request.Key);
            if (kingdom == null || kingdom.IsEliminated) return "no realm '" + request.Key + "'";
            var ruler = kingdom.RulingClan?.Leader;
            if (ruler == null || request.Sender != ruler) return "only the ruler of " + Gov.Name(kingdom) + " sets its noble tax";
            if (!TaxRates.TryParse(request.Body, out var value)) return "'" + request.Body + "' is not a tax rate";
            var rate = NobleTax.Normalize(value, Gov.MaxNobleRate());
            state.SetNobleRate(kingdom.StringId, rate);
            Log.Info("[" + Gov.AreaId + "] " + request.Sender.Name + " set the noble tax of " + Gov.Name(kingdom) + " to " + Gov.Percent(rate) + ".");
            return null;
        }

        /// <summary>"gov.state": "s:&lt;settlement&gt;" = rate and rebellion days; "k:&lt;kingdom&gt;" = noble tax.</summary>
        internal static string HandleStateQuery(SnsRequest request)
        {
            var state = CurrentState;
            if (state == null || !GovStateText.TryParseKey(request.Key, out var kind, out var id)) return null;
            if (kind == 's')
            {
                var settlement = Gov.FindSettlement(id);
                return Gov.IsFief(settlement) ? GovStateText.FormatSettlement(Gov.TaxRate(settlement), state.Days(id)) : null;
            }

            var kingdom = Gov.FindKingdom(id);
            if (kingdom == null) return null;
            return GovStateText.FormatKingdom(state.NobleRate(id, Gov.DefaultNobleRate()), state.HasNobleRate(id));
        }

        // ------------------------------------------------------------------ players' games: answers

        /// <summary>A "gov.state" answer arrived: update this machine's copy (the authority's own is already right).</summary>
        internal static void OnStateReceived(string topic, string key)
        {
            if (topic != Gov.StateTopic) return;
            try
            {
                var state = CurrentState;
                if (state != null && !NetworkRole.IsAuthority && GovStateText.TryParseKey(key, out var kind, out var id))
                {
                    var fields = GovStateText.Parse(SnsNet.Cached(topic, key));
                    if (kind == 's')
                    {
                        if (fields.TryGetValue("rate", out var rate)) state.SetTaxRate(id, rate, Gov.DefaultRate());
                        if (fields.TryGetValue("days", out var days)) state.SetDays(id, days);
                    }
                    else if (fields.TryGetValue("noble", out var noble))
                    {
                        if (fields.TryGetValue("decreed", out var decreed) && decreed == 1) state.SetNobleRate(id, noble);
                        else state.NobleRates.Remove(id);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error(Gov.AreaId, ex, "state answer " + key);
            }

            GovernancePanels.NotifyChanged();
        }

        // ------------------------------------------------------------------ players' games: changes

        /// <summary>
        /// The player sets a fief's rate. Single-player: applied now. Co-op: sent to the host; this machine's copy
        /// shows the new rate at once, and a "gov.state" query brings back what the host decided.
        /// </summary>
        internal static void RequestTaxRate(Settlement settlement, int rate)
        {
            if (settlement == null) return;
            var problem = SnsNet.Send(Gov.TaxTopic, settlement.StringId, rate.ToString(CultureInfo.InvariantCulture));
            if (problem != null)
            {
                GovMessages.Refused("The tax rate of " + Gov.Name(settlement) + " stays: " + problem + ".");
            }
            else if (NetworkRole.IsCoopClient)
            {
                CurrentState?.SetTaxRate(settlement.StringId, TaxRates.Normalize(rate, Gov.MaxRate(), Gov.RateStep()), Gov.DefaultRate());
                SnsNet.Query(Gov.StateTopic, GovStateText.SettlementKey(settlement.StringId));
            }

            GovernancePanels.NotifyChanged();
        }

        internal static void RequestNobleRate(Kingdom kingdom, int rate)
        {
            if (kingdom == null) return;
            var problem = SnsNet.Send(Gov.NobleTaxTopic, kingdom.StringId, rate.ToString(CultureInfo.InvariantCulture));
            if (problem != null)
            {
                GovMessages.Refused("The noble tax of " + Gov.Name(kingdom) + " stays: " + problem + ".");
            }
            else if (NetworkRole.IsCoopClient)
            {
                CurrentState?.SetNobleRate(kingdom.StringId, NobleTax.Normalize(rate, Gov.MaxNobleRate()));
                SnsNet.Query(Gov.StateTopic, GovStateText.KingdomKey(kingdom.StringId));
            }

            GovernancePanels.NotifyChanged();
        }

        /// <summary>Authority: a town's days at or below the rebellion line start over (its people were fed; DECISIONS FD8).</summary>
        internal static int StartOver(Settlement settlement)
        {
            var state = CurrentState;
            var days = settlement == null || state == null ? 0 : state.Days(settlement.StringId);
            if (days > 0) state.SetDays(settlement.StringId, 0);
            return days;
        }

        /// <summary>Rebellion days of a town as this machine knows them (exact on the authority).</summary>
        internal static int DaysAtOrBelow(Settlement settlement)
            => settlement == null ? 0 : CurrentState?.Days(settlement.StringId) ?? 0;
    }
}
