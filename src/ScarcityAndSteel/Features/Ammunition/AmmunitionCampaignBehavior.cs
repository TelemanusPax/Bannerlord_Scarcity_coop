using System;
using System.Collections.Generic;
using System.Globalization;
using ScarcityAndSteel.Core.Ammunition;
using ScarcityAndSteel.Core.Army;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Ammunition
{
    /// <summary>
    /// Campaign side of arrow logistics. One Ammunition Supplies is one soldier's full load (ammo.soldiers_per_supply).
    /// Every state change runs on the authority only (single player, or the Coop server); Coop replicates the item
    /// roster changes (ItemRoster.AddToCounts) and the trades (gold) to clients.
    /// - after each battle, spent supplies are removed (measured shots in the player's single-player battles,
    ///   otherwise an estimate); the winners get ammo.win_recovery_percent of the spent supplies back; losers,
    ///   retreating, fleeing, surrendering and captured parties nothing;
    /// - a party that leaves a battle which goes on without it (the player leaving a battle he joined, a co-op player's
    ///   leave request, peace made mid-battle, ...) pays for what it shot when it leaves, with nothing recovered
    ///   (<see cref="LeaveBattlePatch"/>): it is no longer on its side when the battle ends;
    /// - towns restock their market every day; AI lords buy supplies in towns;
    /// - once per campaign, lords get starting supplies and the player ammo.player_start_supply; on a Coop server each
    ///   player's party gets them once, the first hour it exists (the campaign's start gives them only to the save's
    ///   main party, which there is no player's), so a new co-op character doesn't start with empty quivers.
    /// A player's party (ammo.heroes.enabled) also pays for its heroes' ammunition, and its supplies are counted
    /// exactly: the fraction of a supply a battle used is carried over until it adds up to a whole supply (AI lords
    /// keep the stochastic rounding).
    /// Save data: one bool, two strings (the carried-over fractions, <see cref="AmmoDebts"/>, and the co-op players
    /// already given their supplies, <see cref="StartSupplied"/>) and the unit marker under versioned keys. A save from
    /// the time of crates (five loads each, before 1.2.0) has no unit marker: its crates become five supplies each once,
    /// when it is loaded (<see cref="ConvertOldCrates"/>, DECISIONS AT28).
    /// </summary>
    internal sealed class AmmunitionCampaignBehavior : CampaignBehaviorBase
    {
        private const string StartGivenKey = "sns_ammo_start_v1";
        private const string DebtKey = "sns_ammo_debt_v1";
        private const string PlayersKey = "sns_ammo_start_players_v1";
        private const string UnitsKey = "sns_ammo_per_soldier_v1";
        private const string OldUnitsSettingKey = "ammo.troops_per_supply";

        private bool _startGiven;
        private AmmoDebts _debts = new AmmoDebts();
        private StartSupplied _playersGiven = new StartSupplied();
        private bool _oldCrates;

        public override void RegisterEvents()
        {
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, OnMapEventEnded);
            CampaignEvents.DailyTickTownEvent.AddNonSerializedListener(this, OnDailyTickTown);
            CampaignEvents.SettlementEntered.AddNonSerializedListener(this, OnSettlementEntered);
            CampaignEvents.DailyTickPartyEvent.AddNonSerializedListener(this, OnDailyTickParty);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, ConvertOldSaveOnce);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                var given = _startGiven;
                dataStore.SyncData(StartGivenKey, ref given);
                if (dataStore.IsLoading) _startGiven = given;
            }
            catch (Exception ex)
            {
                // Unreadable: start fresh (lords may get their starting supplies once more).
                _startGiven = false;
                Log.Warn("Ammunition: could not read " + StartGivenKey + " from the save (" + ex.Message + "); starting fresh.");
            }

            try
            {
                var text = dataStore.IsSaving ? _debts.Serialize() : null;
                dataStore.SyncData(DebtKey, ref text);
                if (dataStore.IsLoading)
                {
                    _debts = AmmoDebts.Parse(text, out var problem);
                    if (problem != null) Log.Warn("Ammunition: " + DebtKey + " in the save had " + problem + "; those parties start fresh.");
                }
            }
            catch (Exception ex)
            {
                // Unreadable: nobody owes a fraction of a supply (at most one supply per player's party is lost).
                _debts = new AmmoDebts();
                Log.Warn("Ammunition: could not read " + DebtKey + " from the save (" + ex.Message + "); starting fresh.");
            }

            try
            {
                // 1 in every save made since 1.2.0 (one supply = ammo.soldiers_per_supply loads); missing in older saves,
                // whose supplies are crates of their ammo.troops_per_supply loads.
                var perSoldier = dataStore.IsSaving ? 1 : 0;
                dataStore.SyncData(UnitsKey, ref perSoldier);
                if (dataStore.IsLoading) _oldCrates = perSoldier != 1;
            }
            catch (Exception ex)
            {
                _oldCrates = false;
                Log.Warn("Ammunition: could not read " + UnitsKey + " from the save (" + ex.Message + "); supplies are left as they are.");
            }

            try
            {
                var text = dataStore.IsSaving ? _playersGiven.Serialize() : null;
                dataStore.SyncData(PlayersKey, ref text);
                if (dataStore.IsLoading) _playersGiven = StartSupplied.Parse(text);
            }
            catch (Exception ex)
            {
                // Unreadable: co-op players' parties are topped up to the starting supplies once more.
                _playersGiven = new StartSupplied();
                Log.Warn("Ammunition: could not read " + PlayersKey + " from the save (" + ex.Message + "); starting fresh.");
            }
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            if (!NetworkRole.HasLocalPlayer) return;
            try
            {
                AmmunitionRestock.AddMenuOption(starter);
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "restock menu option");
            }
        }

        private static bool Active => NetworkRole.IsAuthority && Settings.On(K.Ammo) && SupplyItem.Item != null;

        /// <summary>
        /// The fraction of a supply this party has already used and still owes (players' parties only; 0 for the rest).
        /// Read through <see cref="PartySupply.Owed"/>, which applies it in single player (DECISIONS AT26).
        /// </summary>
        internal static double OwedBy(MobileParty party)
        {
            if (party == null) return 0;
            var behavior = Campaign.Current?.GetCampaignBehavior<AmmunitionCampaignBehavior>();
            return behavior?._debts == null ? 0 : behavior._debts.Get(party.StringId);
        }

        /// <summary>
        /// A save from before 1.2.0 (no <see cref="UnitsKey"/>): its Ammunition Supplies are crates of that save's
        /// ammo.troops_per_supply loads (5 unless changed). Once, when the session starts after loading it, every party's
        /// and settlement's count becomes the supplies holding as many loads, and a player's party's carried-over fraction
        /// of a crate becomes supplies too (DECISIONS AT28). Authority only (single player, Coop's server before anyone
        /// joins); Coop sends the counts to players like any other. Every later save carries the unit marker.
        /// </summary>
        private void ConvertOldSaveOnce(CampaignGameStarter starter)
        {
            if (!_oldCrates) return;
            _oldCrates = false;
            if (!NetworkRole.IsAuthority) return;
            try
            {
                ConvertOldCrates();
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "converting an old save's crates");
            }
        }

        private void ConvertOldCrates()
        {
            var item = SupplyItem.Item ?? Game.Current?.ObjectManager?.GetObject<ItemObject>(SupplyItem.ItemId);
            if (item == null) return;
            var saved = SettingsValues.RawNumber(SettingsService.SavedText, OldUnitsSettingKey);
            var oldPer = saved ?? AmmoSupply.OldLoadsPerCrate;
            var perSupply = PartySupply.SoldiersPerSupply;
            var element = new EquipmentElement(item);
            int rosters = 0, crates = 0, supplies = 0, mainBefore = -1, mainAfter = -1;

            foreach (var party in MobileParty.All)
            {
                var roster = party?.ItemRoster;
                if (roster == null) continue;
                var before = Math.Max(0, roster.GetItemNumber(item));
                var after = before > 0 ? AmmoSupply.SuppliesFromOldCrates(before, oldPer, perSupply) : 0;
                var owed = _debts.Get(party.StringId);
                if (owed > 0)
                {
                    var remove = AmmoSupply.SuppliesToRemoveWithDebt(after, 0, AmmoSupply.OwedFromOldCrates(owed, oldPer, perSupply),
                        out var owedAfter);
                    after -= remove;
                    _debts.Set(party.StringId, owedAfter);
                }

                if (party.IsMainParty)
                {
                    mainBefore = before;
                    mainAfter = after;
                }

                if (before <= 0 && after <= 0) continue;
                if (after != before) roster.AddToCounts(element, after - before);
                rosters++;
                crates += before;
                supplies += after;
            }

            foreach (var settlement in Settlement.All)
            {
                var roster = settlement?.ItemRoster;
                if (roster == null) continue;
                var before = Math.Max(0, roster.GetItemNumber(item));
                if (before <= 0) continue;
                var after = AmmoSupply.SuppliesFromOldCrates(before, oldPer, perSupply);
                if (after != before) roster.AddToCounts(element, after - before);
                rosters++;
                crates += before;
                supplies += after;
            }

            Log.Info("Ammunition: this save is from before 1.2.0, when a crate held " + oldPer.ToString("0.##", CultureInfo.InvariantCulture) +
                     " full loads" + (saved.HasValue ? " (its " + OldUnitsSettingKey + ")" : "") + ": " + crates + " crate(s) in " + rosters +
                     " parties and settlements became " + supplies + " Ammunition Supplies (one supply = " +
                     perSupply.ToString("0.##", CultureInfo.InvariantCulture) + " soldier's load).");
            if (mainBefore >= 0 && NetworkRole.HasLocalPlayer)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    AmmoText.OldSaveConverted(mainBefore, mainAfter, oldPer), Colors.Green));
            }
        }

        private void OnHourlyTick()
        {
            if (!Active) return;
            if (!_startGiven)
            {
                try
                {
                    GiveStartingSupplies();
                }
                catch (Exception ex)
                {
                    Log.Error(AmmunitionFeature.FeatureId, ex, "starting supplies");
                }
                finally
                {
                    _startGiven = true;
                }
            }

            try
            {
                GivePlayersStartingSupplies();
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "players' starting supplies");
            }
        }

        /// <summary>
        /// Coop server: each player's party gets the player's starting supplies once, recorded by hero. Its heroes draw
        /// their ammunition from the supplies (ammo.heroes.enabled), so without them a new co-op character's first
        /// battle would start with empty quivers. Single-player: the main party had them with the lords' supplies.
        /// </summary>
        private void GivePlayersStartingSupplies()
        {
            if (!NetworkRole.IsCoopServer) return;
            var start = Settings.Int(K.AmmoPlayerStartSupply);
            if (start <= 0) return;
            foreach (var party in MobileParty.AllLordParties)
            {
                if (party == null || party.IsMainParty || !party.IsActive) continue;
                var leader = party.LeaderHero;
                if (leader == null || _playersGiven.Contains(leader.StringId) || !PlayerHeroes.IsHumanPlayer(leader)) continue;
                if (!_playersGiven.Add(leader.StringId)) continue;
                var add = start - PartySupply.Stock(party);
                if (add > 0) PartySupply.Change(party.ItemRoster, add);
                Log.Info("Ammunition: " + AmmoText.Supplies(Math.Max(0, add)) + " given at the start to " + leader.Name +
                         "'s party (a co-op player).");
            }
        }

        private static void GiveStartingSupplies()
        {
            var perSupply = PartySupply.SoldiersPerSupply;
            var startPercent = Settings.Double(K.AmmoStartPercent);
            var lords = 0;
            var supplies = 0;
            foreach (var party in MobileParty.AllLordParties)
            {
                if (party == null || party.IsMainParty || !party.IsActive) continue;
                var need = AmmoSupply.SuppliesNeeded(PartySupply.HealthyRangedTroops(party), perSupply, startPercent);
                var add = need - PartySupply.Stock(party);
                if (add <= 0) continue;
                PartySupply.Change(party.ItemRoster, add);
                lords++;
                supplies += add;
            }

            var main = MobileParty.MainParty;
            var playerSupplies = Settings.Int(K.AmmoPlayerStartSupply) - PartySupply.Stock(main);
            if (main != null && playerSupplies > 0) PartySupply.Change(main.ItemRoster, playerSupplies);
            Log.Info("Ammunition: starting supplies given to " + lords + " lord parties (" + AmmoText.Supplies(supplies) + ")" +
                     (main != null && playerSupplies > 0 ? " and " + AmmoText.Supplies(playerSupplies) + " to the player" : "") + ".");
        }

        private void OnMapEventEnded(MapEvent mapEvent)
        {
            if (mapEvent == null) return;
            var measured = AmmoLedger.Take(mapEvent);
            if (!Active || mapEvent.IsRaid) return;
            try
            {
                if (measured == null && !HadFighting(mapEvent)) return;
                Consume(mapEvent, mapEvent.AttackerSide, measured);
                Consume(mapEvent, mapEvent.DefenderSide, measured);
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "battle end");
            }
        }

        /// <summary>
        /// Every way a battle ends: a side that won recovers part of its shots; every other end (lost, retreated, fled,
        /// surrendered, captured, or finished without a winner) recovers nothing.
        /// </summary>
        private void Consume(MapEvent mapEvent, MapEventSide side, Dictionary<PartyBase, double> measured)
        {
            if (side == null) return;
            var won = mapEvent.HasWinner && mapEvent.WinningSide == side.MissionSide;
            foreach (var mapEventParty in side.Parties)
            {
                var party = mapEventParty?.Party;
                if (party == null) continue;
                var loads = 0.0;
                if (measured != null) measured.TryGetValue(party, out loads);
                Charge(mapEvent, side, mapEventParty, measured != null, loads, won, false);
            }
        }

        /// <summary>
        /// Called by <see cref="LeaveBattlePatch"/> (any machine; acts on the authority only) just before a party is
        /// taken off a side of a battle that has not ended: the player leaving a battle he joined
        /// (PlayerEncounter.LeaveBattle), Coop's leave request for a co-op player's party, peace made mid-battle, a
        /// party leaving its army, and the like. A party removed when the battle ends (finalized) is charged by
        /// <see cref="OnMapEventEnded"/> instead.
        /// </summary>
        internal static void OnPartyLeavingBattle(PartyBase party, MapEventSide side)
        {
            var mapEvent = side?.MapEvent;
            if (party == null || mapEvent == null || mapEvent.IsFinalized || mapEvent.IsRaid) return;
            if (!Active || !PartySupply.KeepsStock(party.MobileParty)) return;
            var behavior = Campaign.Current?.GetCampaignBehavior<AmmunitionCampaignBehavior>();
            behavior?.ChargeLeavingParty(party, side, mapEvent);
        }

        private void ChargeLeavingParty(PartyBase party, MapEventSide side, MapEvent mapEvent)
        {
            MapEventParty mapEventParty = null;
            foreach (var candidate in side.Parties)
            {
                if (candidate?.Party != party) continue;
                mapEventParty = candidate;
                break;
            }

            if (mapEventParty == null) return;
            // Measured (the player's single-player battle): exactly what it shot. Otherwise the estimate, but only if
            // this party itself fought (a party that joins and leaves again has shot nothing).
            var measured = AmmoLedger.TakeParty(mapEvent, party, out var loads);
            if (!measured && !TookPart(mapEventParty)) return;
            var removed = Charge(mapEvent, side, mapEventParty, measured, loads, false, true);
            if (removed >= 0)
                Log.Info("Ammunition: " + party.Name + " left a battle before it ended; " + AmmoText.Supplies(removed) +
                         " used up, nothing recovered.");
        }

        /// <summary>
        /// Removes the supplies one party used in this battle. <paramref name="measured"/>: <paramref name="loads"/> are
        /// the counted shots; otherwise the shots are estimated (heroes of player parties supplied first, the troops
        /// share the rest, ammo.battle_use_percent of it fired). Returns the whole supplies removed, or -1 if the party
        /// keeps no stock or spent nothing.
        /// </summary>
        private int Charge(MapEvent mapEvent, MapEventSide side, MapEventParty mapEventParty, bool measured, double loads,
            bool won, bool leftEarly)
        {
            var mobile = mapEventParty?.Party?.MobileParty;
            if (!PartySupply.KeepsStock(mobile)) return -1;
            var stock = PartySupply.Stock(mobile);
            if (stock <= 0) return -1;
            var player = PartySupply.HeroesUseSupplies(mobile);
            var perSupply = PartySupply.SoldiersPerSupply;

            if (!measured)
            {
                var fought = RangedTroopsInBattle(mapEventParty);
                var heroes = player ? HeroesWithAmmoInBattle(mapEventParty) : 0;
                if (fought <= 0 && heroes <= 0) return -1;
                var minPercent = Settings.Double(K.AmmoMinPercent);
                var usePercent = Settings.Double(K.AmmoBattleUsePercent);
                // What the party carried in: its stock less the fraction of a supply it already owed (AT26; the same
                // rule as the battle's fill, PartySupply.Owed).
                var carried = AmmoSupply.LoadsLeft(stock, perSupply, 0, PartySupply.Owed(mobile));
                loads = AmmoSupply.EstimateLoadsSpent(heroes, AmmoSupply.HeroFractionOfLoads(carried, heroes, minPercent), usePercent) +
                        AmmoSupply.EstimateLoadsSpent(fought, AmmoSupply.TroopFractionOfLoads(carried, heroes, fought, minPercent), usePercent);
            }

            var spent = AmmoSupply.SuppliesSpent(loads, perSupply);
            if (spent <= 0) return -1;
            var recovery = Settings.Double(K.AmmoWinRecoveryPercent);
            int remove;
            var owed = 0.0;
            if (player)
            {
                // Exact: a hero's few arrows cost a fraction of a supply, paid once the fractions add up to a supply.
                remove = AmmoSupply.SuppliesToRemoveWithDebt(stock, _debts.Get(mobile.StringId),
                    AmmoSupply.NetSuppliesConsumed(spent, won, recovery), out owed);
                _debts.Set(mobile.StringId, owed);
            }
            else
            {
                var hash = ArmyTemplates.StableHash(mobile.StringId + "|" + (long)CampaignTime.Now.ToDays + "|" +
                                                    mapEvent.StringId + "|" + (int)side.MissionSide);
                remove = AmmoSupply.SuppliesToRemove(stock, spent, won, recovery, hash);
            }

            if (remove > 0) PartySupply.Change(mobile.ItemRoster, -remove);

            if (mobile.IsMainParty && NetworkRole.HasLocalPlayer && Settings.On(K.AmmoNotify))
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    AmmoText.BattleReport(spent, measured, won, leftEarly, remove, PartySupply.Stock(mobile), owed),
                    remove > 0 ? Colors.Yellow : Colors.Green));
            }

            return remove;
        }

        /// <summary>Heroes of the party in this battle whose battle equipment holds ammunition.</summary>
        private static int HeroesWithAmmoInBattle(MapEventParty mapEventParty)
        {
            var troops = mapEventParty?.Troops;
            if (troops == null) return 0;
            var thrown = Settings.On(K.AmmoHeroesThrown);
            var count = 0;
            foreach (var element in troops)
            {
                var troop = element.Troop;
                if (troop != null && troop.IsHero && PartySupply.CarriesAmmo(troop.HeroObject, thrown)) count++;
            }

            return count;
        }

        private static int RangedTroopsInBattle(MapEventParty mapEventParty)
        {
            var troops = mapEventParty?.Troops;
            if (troops == null) return 0;
            var count = 0;
            foreach (var element in troops)
            {
                var troop = element.Troop;
                if (troop != null && !troop.IsHero && troop.IsRanged) count++;
            }

            return count;
        }

        /// <summary>True if anyone on either side was killed or wounded (no ammunition is charged for a stand-off).</summary>
        private static bool HadFighting(MapEvent mapEvent)
        {
            return SideHadCasualties(mapEvent.AttackerSide) || SideHadCasualties(mapEvent.DefenderSide);
        }

        private static bool SideHadCasualties(MapEventSide side)
        {
            if (side == null) return false;
            foreach (var mapEventParty in side.Parties)
            {
                var troops = mapEventParty?.Troops;
                if (troops == null) continue;
                foreach (var element in troops)
                {
                    if (element.IsKilled || element.IsWounded) return true;
                }
            }

            return false;
        }

        /// <summary>
        /// True if this party itself fought in the battle so far: one of its troops was killed, wounded or routed, or
        /// scored a hit (battle experience gained, MapEventParty.OnTroopScoreHit).
        /// </summary>
        private static bool TookPart(MapEventParty mapEventParty)
        {
            var troops = mapEventParty?.Troops;
            if (troops == null) return false;
            foreach (var element in troops)
            {
                if (element.IsKilled || element.IsWounded || element.IsRouted || element.XpGained > 0) return true;
            }

            return false;
        }

        private static void OnDailyTickTown(Town town)
        {
            if (!Active || town == null || !town.IsTown) return;
            try
            {
                var settlement = town.Settlement;
                if (settlement == null || settlement.IsUnderSiege) return;
                var add = AmmoSupply.TownRestock(PartySupply.Stock(settlement.ItemRoster), Settings.Int(K.AmmoTownSupplies),
                    Settings.Int(K.AmmoTownSuppliesPerDay));
                if (add > 0) PartySupply.Change(settlement.ItemRoster, add);
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "town restock");
            }
        }

        private static void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
        {
            TryBuy(party, settlement);
        }

        private static void OnDailyTickParty(MobileParty party)
        {
            if (party == null || !party.IsLordParty) return;
            TryBuy(party, party.CurrentSettlement);
        }

        /// <summary>
        /// An AI lord in a friendly town tops his supplies up to ammo.ai_target_percent, at the market's price (the
        /// game's trade). Players' parties never buy on their own: in co-op the other players' parties are lord parties
        /// on the server, so they are left out with Coop's player check, like the main party.
        /// </summary>
        private static void TryBuy(MobileParty party, Settlement settlement)
        {
            if (!Active || party == null || settlement == null || !settlement.IsTown) return;
            if (!party.IsLordParty || party.IsMainParty || party.IsDisbanding) return;
            var leader = party.LeaderHero;
            if (leader == null || leader.IsHumanPlayerCharacter) return;
            try
            {
                if (PlayerHeroes.IsHumanPlayer(leader)) return;
                var town = settlement.Town;
                if (town == null || settlement.Party == null || settlement.IsUnderSiege) return;
                if (FactionManager.IsAtWarAgainstFaction(party.MapFaction, settlement.MapFaction)) return;

                var have = PartySupply.Stock(party);
                var target = AmmoSupply.SuppliesNeeded(PartySupply.HealthyRangedTroops(party), PartySupply.SoldiersPerSupply,
                    Settings.Double(K.AmmoAiTargetPercent));
                if (have >= target) return;
                var available = PartySupply.Stock(settlement.ItemRoster);
                if (available <= 0) return;

                var item = SupplyItem.Item;
                var price = town.GetItemPrice(item, party, false);
                var count = AmmoSupply.SuppliesToBuy(have, target, available, leader.Gold, price, Settings.Int(K.AmmoAiKeepGold));
                if (count <= 0) return;
                SellItemsAction.Apply(settlement.Party, party.Party, new ItemRosterElement(item, count), count, settlement);
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "AI purchase");
            }
        }
    }
}
