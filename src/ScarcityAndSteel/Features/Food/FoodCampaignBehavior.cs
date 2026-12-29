using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ScarcityAndSteel.Core.Food;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Food
{
    /// <summary>
    /// Owns the food state only this mod knows (refugees, hoards, herds, meat, raided villages) and advances it.
    /// Every change of campaign state happens on the authority only (single-player, or Coop's server), through
    /// properties Coop synchronises: Fief.FoodStocks, Town.Loyalty, Town.Prosperity and Village.Hearth. A co-op
    /// player's game keeps the state of the save it joined with, refreshed by "food.state" queries (see
    /// <see cref="FoodView"/>).
    /// </summary>
    internal sealed class FoodCampaignBehavior : CampaignBehaviorBase
    {
        internal const string SaveKey = "sns_food_v1";

        private static FoodCampaignBehavior _instance;

        private FoodState _state = new FoodState();
        private long _lastClientRefresh = long.MinValue;
        private long _errorDay = long.MinValue;

        public FoodCampaignBehavior()
        {
            _instance = this;
        }

        /// <summary>The behaviour of the running campaign, or null outside a campaign.</summary>
        internal static FoodCampaignBehavior Instance => _instance;

        internal FoodState State => _state;

        internal static void Forget()
        {
            _instance = null;
        }

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.TickEvent.AddNonSerializedListener(this, OnTick);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.DailyTickSettlementEvent.AddNonSerializedListener(this, OnDailyTickSettlement);
            CampaignEvents.VillageBeingRaided.AddNonSerializedListener(this, OnVillageBeingRaided);
            CampaignEvents.VillageLooted.AddNonSerializedListener(this, OnVillageLooted);
            CampaignEvents.VillageBecomeNormal.AddNonSerializedListener(this, OnVillageBecomeNormal);
        }

        private bool _fedAtStart;

        /// <summary>The first tick after a load: the players' fiefs that are short of food eat from their market at once.</summary>
        private void OnTick(float dt)
        {
            if (_fedAtStart || !NetworkRole.IsAuthority || !FoodPlayers.Known) return;
            _fedAtStart = true;
            try
            {
                FoodMarkets.FeedAll();
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "feeding the players' fiefs after loading");
            }
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                string text = null;
                if (dataStore.IsSaving) text = FoodSerializer.Write(_state);
                SavedTextStore.Sync(dataStore, SaveKey, ref text);
                if (!dataStore.IsLoading) return;
                if (text == null)
                {
                    _state = new FoodState();
                    Log.Info("[" + FoodGame.FeatureId + "] No food data in this save; refugees, hoards, herds and raided villages start fresh.");
                    return;
                }

                var state = FoodSerializer.Read(text, out var problem);
                if (state == null)
                {
                    _state = new FoodState();
                    Log.Warn("[" + FoodGame.FeatureId + "] " + problem + "; starting fresh.");
                    return;
                }

                if (problem != null) Log.Warn("[" + FoodGame.FeatureId + "] " + problem + "; those towns and villages start fresh.");
                state.Day = -1;
                _state = state;
            }
            catch (Exception ex)
            {
                _state = new FoodState();
                Log.Error(FoodGame.FeatureId, ex, "SyncData (starting fresh)");
            }
        }

        // ------------------------------------------------------------------ lifecycle

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                if (!NetworkRole.IsAuthority) return;
                var rules = FoodConfig.Read();
                var added = 0;
                foreach (var town in Town.AllFiefs)
                {
                    if (EnsureTown(town, rules, out _)) added++;
                }

                Log.Info("[" + FoodGame.FeatureId + "] " + _state.Towns.Count + " towns and castles (" + added + " new), " +
                         _state.Villages.Count + " village records.");
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "session launch");
            }
        }

        /// <summary>The town's state (authority); created with its starting herd the first time the mod sees the town.</summary>
        internal TownFood StateFor(Town town, FoodRules rules)
        {
            EnsureTown(town, rules, out var state);
            return state;
        }

        /// <summary>The town's state; created (with its starting herd) the first time the mod sees the town.</summary>
        private bool EnsureTown(Town town, FoodRules rules, out TownFood state)
        {
            state = null;
            var id = town?.Settlement?.StringId;
            if (!FoodSerializer.IsValidId(id)) return false;
            state = _state.Town(id);
            if (state != null) return false;
            state = _state.GetOrAddTown(id);
            if (rules.Livestock) state.Herd = FoodMath.HerdCap(town.Prosperity, rules) * FoodMath.Clamp01(rules.HerdStartShare);
            return true;
        }

        /// <summary>Once a day: co-op players' games refresh their own fiefs; the authority tidies old village records.</summary>
        private void OnDailyTick()
        {
            if (!NetworkRole.IsAuthority)
            {
                RefreshOwnFiefs();
                return;
            }

            try
            {
                ForgetRecoveredVillages(FoodConfig.Read());
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "village cleanup");
            }
        }

        /// <summary>
        /// Each town's and castle's daily step, on the authority. It listens to the same per-settlement daily event
        /// as the game's own town tick (Campaign.DailyTickSettlement calls Town.DailyTick), so each day's plan is
        /// applied by exactly one town tick whatever the order of the two listeners. In v1.5.7 the game's listener
        /// is added last (Campaign.OnSessionStart, after the behaviours register) and the event calls the newest
        /// listener first, so the town ticks first and the plan made here is applied by its next daily tick.
        /// </summary>
        private void OnDailyTickSettlement(Settlement settlement)
        {
            var town = settlement?.Town;
            if (town == null || !NetworkRole.IsAuthority) return;
            var today = FoodGame.Today();
            try
            {
                StepTown(town, FoodConfig.Read(), today);
            }
            catch (Exception ex)
            {
                if (_errorDay == today) return;
                _errorDay = today;
                Log.Error(FoodGame.FeatureId, ex, "daily step of " + settlement.StringId);
            }
        }

        private void StepTown(Town town, FoodRules rules, long today)
        {
            if (town?.Settlement == null) return;
            EnsureTown(town, rules, out var state);
            if (state == null) return;

            if (rules.Refugees && town.IsTown && state.Refugees.Count > 0) SettleRefugees(town, state, rules);

            var terms = FoodTerms.Compute(town, rules, includeMarket: false);
            var inputs = new TownDayInputs
            {
                Day = today,
                IsTown = town.IsTown,
                Stocks = town.FoodStocks,
                Approval = town.Loyalty,
                HerdFill = terms.HerdFill,
                HerdCap = FoodMath.HerdCap(town.Prosperity, rules),
                DailyEating = FoodGame.DailyEating(town, rules.Refugees && town.IsTown ? state.RefugeeTotal : 0, rules),
            };
            var plan = FoodDay.Plan(state, inputs, rules);
            if (plan.HerdLost > 0)
                Log.Debug("[" + FoodGame.FeatureId + "] " + town.Settlement.StringId + ": " + plan.HerdLost.ToString("0.#", CultureInfo.InvariantCulture) +
                          " animals lost for lack of fodder.");

            if (rules.AiDecisions && FoodPlayers.Known) AiDecide(town, state, rules, today);
            FoodMarkets.Feed(town, rules);
        }

        private static void SettleRefugees(Town town, TownFood state, FoodRules rules)
        {
            var cap = FoodMath.RefugeeCap(town.Prosperity, rules);
            var result = FoodDay.Settle(state, cap, rules);
            var perReturner = FoodMath.HearthPerReturner(rules);
            foreach (var home in result.Home)
            {
                var village = FoodGame.FindVillage(home.Key);
                if (village != null && perReturner > 0) village.Hearth += (float)(home.Value * perReturner);
            }

            var prosperity = result.JoinTown * FoodMath.ProsperityPerSettler(FoodGame.ProsperityPerFood(), rules);
            if (prosperity > 0) town.Prosperity += (float)prosperity;
            if (result.TurnedAway >= 1)
                Log.Debug("[" + FoodGame.FeatureId + "] " + town.Settlement.StringId + ": " +
                          result.TurnedAway.ToString("0", CultureInfo.InvariantCulture) + " refugees left (no room).");
        }

        private static void AiDecide(Town town, TownFood state, FoodRules rules, long today)
        {
            var owner = town.Settlement.OwnerClan?.Leader;
            if (owner == null || FoodPlayers.IsHuman(owner)) return;
            if (town.Governor != null && FoodPlayers.IsHuman(town.Governor)) return;

            var inputs = FoodActions.DecreeInputsFor(town, state, true, today);
            if (FoodDecrees.AiRequisitions(inputs, rules))
            {
                var amount = FoodActions.Requisition(town, state, rules, today);
                Log.Debug("[" + FoodGame.FeatureId + "] AI requisition in " + town.Settlement.StringId + ": " +
                          amount.ToString("0", CultureInfo.InvariantCulture) + " food.");
                inputs = FoodActions.DecreeInputsFor(town, state, true, today);
            }

            var percent = FoodDecrees.AiSlaughterPercent(inputs, rules);
            if (percent > 0)
            {
                var food = FoodActions.Slaughter(town, state, percent, rules, out var heads);
                Log.Debug("[" + FoodGame.FeatureId + "] AI slaughter in " + town.Settlement.StringId + ": " +
                          heads.ToString("0.#", CultureInfo.InvariantCulture) + " animals, " + food.ToString("0", CultureInfo.InvariantCulture) + " food.");
            }
        }

        /// <summary>Village records whose recovery is long over are dropped (keeps the save small).</summary>
        private void ForgetRecoveredVillages(FoodRules rules)
        {
            var now = FoodGame.Now();
            var keepDays = Math.Max(rules.RaidRecoveryDays, 84) + 1;
            var drop = _state.Villages.Values
                .Where(v => v.RaidStartHearth < 0 && (double.IsNaN(v.LootDay) || now - v.LootDay > keepDays))
                .Select(v => v.Id)
                .ToList();
            foreach (var id in drop) _state.Villages.Remove(id);
        }

        /// <summary>A co-op player's game: asks the authority for the player's own fiefs every few days.</summary>
        private void RefreshOwnFiefs()
        {
            try
            {
                var every = Settings.Int(K.FoodClientRefreshDays);
                if (every <= 0 || !SnsNet.Available) return;
                var today = FoodGame.Today();
                if (_lastClientRefresh != long.MinValue && today - _lastClientRefresh < every) return;
                _lastClientRefresh = today;
                var clan = Hero.MainHero?.Clan;
                if (clan?.Fiefs == null) return;
                foreach (var fief in clan.Fiefs)
                {
                    var id = fief?.Settlement?.StringId;
                    if (!string.IsNullOrEmpty(id)) FoodQueries.Ask(id);
                }
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "refreshing own fiefs");
            }
        }

        // ------------------------------------------------------------------ raids

        private void OnVillageBeingRaided(Village village)
        {
            try
            {
                if (!NetworkRole.IsAuthority) return;
                var id = village?.Settlement?.StringId;
                if (!FoodSerializer.IsValidId(id)) return;
                var record = _state.GetOrAddVillage(id);
                if (record.RaidStartHearth < 0) record.RaidStartHearth = village.Hearth;
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "village being raided");
            }
        }

        private void OnVillageBecomeNormal(Village village)
        {
            try
            {
                if (!NetworkRole.IsAuthority) return;
                var record = _state.Village(village?.Settlement?.StringId);
                if (record != null) record.RaidStartHearth = -1;
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "village back to normal");
            }
        }

        private void OnVillageLooted(Village village)
        {
            try
            {
                if (!NetworkRole.IsAuthority) return;
                var id = village?.Settlement?.StringId;
                if (!FoodSerializer.IsValidId(id)) return;
                var rules = FoodConfig.Read();
                var record = _state.GetOrAddVillage(id);
                var lost = FoodMath.LostHearth(record.RaidStartHearth, village.Hearth);
                record.RaidStartHearth = -1;
                record.LootDay = FoodGame.Now();
                if (!rules.Refugees) return;

                var people = FoodMath.FleeingPeople(lost, rules);
                if (people < 1) return;
                var refuge = FindRefuge(village);
                if (refuge == null)
                {
                    Log.Debug("[" + FoodGame.FeatureId + "] " + people.ToString("0", CultureInfo.InvariantCulture) + " refugees from " + id +
                              " found no town to flee to.");
                    return;
                }

                EnsureTown(refuge, rules, out var state);
                if (state == null) return;
                var taken = FoodDay.Admit(state, id, people, FoodMath.RefugeeCap(refuge.Prosperity, rules));
                Log.Debug("[" + FoodGame.FeatureId + "] " + id + " looted: " + lost.ToString("0", CultureInfo.InvariantCulture) + " hearths lost, " +
                          taken.ToString("0", CultureInfo.InvariantCulture) + " of " + people.ToString("0", CultureInfo.InvariantCulture) +
                          " refugees taken in by " + refuge.Settlement.StringId + ".");
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "village looted");
            }
        }

        /// <summary>
        /// The nearest town (not castle, not besieged) of the village's realm; else the nearest town whose realm isn't
        /// at war with it. Straight-line distance on the map.
        /// </summary>
        internal static Town FindRefuge(Village village)
        {
            var from = village?.Settlement;
            if (from == null) return null;
            var faction = from.MapFaction;
            var position = from.GetPosition2D;
            Town own = null, friendly = null;
            float ownDistance = float.MaxValue, friendlyDistance = float.MaxValue;
            foreach (var town in Town.AllTowns)
            {
                var settlement = town?.Settlement;
                if (settlement == null || !town.IsTown || town.IsUnderSiege) continue;
                var distance = position.DistanceSquared(settlement.GetPosition2D);
                var townFaction = settlement.MapFaction;
                if (faction != null && townFaction == faction)
                {
                    if (distance < ownDistance)
                    {
                        ownDistance = distance;
                        own = town;
                    }
                }
                else if (faction == null || townFaction == null || !FactionManager.IsAtWarAgainstFaction(faction, townFaction))
                {
                    if (distance < friendlyDistance)
                    {
                        friendlyDistance = distance;
                        friendly = town;
                    }
                }
            }

            return own ?? friendly;
        }

        // ------------------------------------------------------------------ console

        internal string Report(string filter)
        {
            var rules = FoodConfig.Read();
            var sb = new StringBuilder();
            var today = FoodGame.Today();
            sb.AppendLine("Food (" + NetworkRole.Name + ", day " + today + "): " + _state.Towns.Count + " towns and castles, " +
                          _state.Villages.Count + " village records. Columns: stocks/limit change hoard herd meat refugees.");
            var shown = 0;
            foreach (var town in Town.AllFiefs)
            {
                var settlement = town?.Settlement;
                if (settlement == null) continue;
                if (!string.IsNullOrEmpty(filter) &&
                    settlement.StringId.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (settlement.Name?.ToString() ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var view = FoodView.For(town);
                var state = view.Town;
                sb.Append("  ").Append(settlement.StringId).Append(' ').Append(settlement.Name)
                    .Append(": ").Append(town.FoodStocks.ToString("0", CultureInfo.InvariantCulture)).Append('/')
                    .Append(town.FoodStocksUpperLimit().ToString(CultureInfo.InvariantCulture))
                    .Append(' ').Append(Fmt.Signed(town.FoodChange))
                    .Append(" hoard ").Append(state.Hoard.ToString("0", CultureInfo.InvariantCulture))
                    .Append(" herd ").Append(state.Herd.ToString("0.#", CultureInfo.InvariantCulture)).Append('/')
                    .Append(FoodMath.HerdCap(town.Prosperity, rules).ToString("0", CultureInfo.InvariantCulture))
                    .Append(" meat ").Append(state.Meat.ToString("0", CultureInfo.InvariantCulture))
                    .Append(" refugees ").Append(state.RefugeeTotal.ToString("0", CultureInfo.InvariantCulture))
                    .Append(" (").Append(view.Source).Append(')').AppendLine();
                if (++shown >= 40 && string.IsNullOrEmpty(filter))
                {
                    sb.AppendLine("  ... (give part of a name to filter)");
                    break;
                }
            }

            foreach (var village in _state.Villages.Values.OrderBy(v => v.Id, StringComparer.Ordinal))
            {
                if (!string.IsNullOrEmpty(filter) && village.Id.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var since = double.IsNaN(village.LootDay) ? double.NaN : FoodGame.Now() - village.LootDay;
                sb.Append("  village ").Append(village.Id).Append(": ")
                    .Append(double.IsNaN(since) ? "not looted" : "looted " + since.ToString("0.#", CultureInfo.InvariantCulture) + " days ago, yields " +
                        Fmt.Percent(FoodMath.RaidFactor(since, rules)) + "%")
                    .Append(village.RaidStartHearth >= 0 ? ", being raided (start hearth " + village.RaidStartHearth.ToString("0", CultureInfo.InvariantCulture) + ")" : "")
                    .AppendLine();
            }

            return sb.ToString().TrimEnd();
        }

        internal string Describe()
        {
            var refugees = _state.Towns.Values.Sum(t => t.RefugeeTotal);
            var hoard = _state.Towns.Values.Sum(t => t.Hoard);
            return _state.Towns.Count + " fiefs, " + refugees.ToString("0", CultureInfo.InvariantCulture) + " refugees, " +
                   hoard.ToString("0", CultureInfo.InvariantCulture) + " food hoarded";
        }
    }
}
