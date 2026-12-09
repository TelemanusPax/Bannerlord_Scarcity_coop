using System;
using System.Collections.Generic;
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
    /// Campaign side of arrow logistics. Every state change runs on the authority only (single player, or the Coop
    /// server); Coop replicates the item roster changes (ItemRoster.AddToCounts) and the trades (gold) to clients.
    /// - after each battle, spent supplies are removed (measured shots in the player's single-player battles,
    ///   otherwise an estimate); the winners get ammo.win_recovery_percent of the spent supplies back, losers and
    ///   retreating parties nothing;
    /// - towns restock their market every day; AI lords buy supplies in towns;
    /// - once per campaign, lords get starting supplies and the player a few crates; on a Coop server each player's
    ///   party gets the player's crates once, the first hour it exists (the campaign's start gives them only to the
    ///   save's main party, which there is no player's), so a new co-op character doesn't start with empty quivers.
    /// A player's party (ammo.heroes.enabled) also pays for its heroes' ammunition, and its crates are counted
    /// exactly: the fraction of a crate a battle used is carried over until it adds up to a whole crate (AI lords keep
    /// the stochastic rounding).
    /// Save data: one bool and two strings (the carried-over fractions, <see cref="AmmoDebts"/>, and the co-op players
    /// already given their crates, <see cref="StartSupplied"/>) under versioned keys.
    /// </summary>
    internal sealed class AmmunitionCampaignBehavior : CampaignBehaviorBase
    {
        private const string StartGivenKey = "sns_ammo_start_v1";
        private const string DebtKey = "sns_ammo_debt_v1";
        private const string PlayersKey = "sns_ammo_start_players_v1";

        private bool _startGiven;
        private AmmoDebts _debts = new AmmoDebts();
        private StartSupplied _playersGiven = new StartSupplied();

        public override void RegisterEvents()
        {
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, OnMapEventEnded);
            CampaignEvents.DailyTickTownEvent.AddNonSerializedListener(this, OnDailyTickTown);
            CampaignEvents.SettlementEntered.AddNonSerializedListener(this, OnSettlementEntered);
            CampaignEvents.DailyTickPartyEvent.AddNonSerializedListener(this, OnDailyTickParty);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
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
                // Unreadable: nobody owes a fraction of a crate (at most one crate per player's party is lost).
                _debts = new AmmoDebts();
                Log.Warn("Ammunition: could not read " + DebtKey + " from the save (" + ex.Message + "); starting fresh.");
            }

            try
            {
                var text = dataStore.IsSaving ? _playersGiven.Serialize() : null;
                dataStore.SyncData(PlayersKey, ref text);
                if (dataStore.IsLoading) _playersGiven = StartSupplied.Parse(text);
            }
            catch (Exception ex)
            {
                // Unreadable: co-op players' parties are topped up to the starting crates once more.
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
        /// Coop server: each player's party gets the player's starting crates once, recorded by hero. Its heroes draw
        /// their ammunition from the crates (ammo.heroes.enabled), so without them a new co-op character's first
        /// battle would start with empty quivers. Single-player: the main party had them with the lords' supplies.
        /// </summary>
        private void GivePlayersStartingSupplies()
        {
            if (!NetworkRole.IsCoopServer) return;
            var start = Settings.Int(K.AmmoPlayerStartSupplies);
            if (start <= 0) return;
            foreach (var party in MobileParty.AllLordParties)
            {
                if (party == null || party.IsMainParty || !party.IsActive) continue;
                var leader = party.LeaderHero;
                if (leader == null || _playersGiven.Contains(leader.StringId) || !PlayerHeroes.IsHumanPlayer(leader)) continue;
                if (!_playersGiven.Add(leader.StringId)) continue;
                var add = start - PartySupply.Stock(party);
                if (add > 0) PartySupply.Change(party.ItemRoster, add);
                Log.Info("Ammunition: " + Math.Max(0, add) + " starting crate(s) for " + leader.Name + "'s party (a co-op player).");
            }
        }

        private static void GiveStartingSupplies()
        {
            var perItem = Settings.Double(K.AmmoTroopsPerSupply);
            var startPercent = Settings.Double(K.AmmoStartPercent);
            var lords = 0;
            var crates = 0;
            foreach (var party in MobileParty.AllLordParties)
            {
                if (party == null || party.IsMainParty || !party.IsActive) continue;
                var need = AmmoSupply.ItemsNeeded(PartySupply.HealthyRangedTroops(party), perItem, startPercent);
                var add = need - PartySupply.Stock(party);
                if (add <= 0) continue;
                PartySupply.Change(party.ItemRoster, add);
                lords++;
                crates += add;
            }

            var main = MobileParty.MainParty;
            var playerCrates = Settings.Int(K.AmmoPlayerStartSupplies) - PartySupply.Stock(main);
            if (main != null && playerCrates > 0) PartySupply.Change(main.ItemRoster, playerCrates);
            Log.Info("Ammunition: starting supplies given to " + lords + " lord parties (" + crates + " crates)" +
                     (main != null && playerCrates > 0 ? " and " + playerCrates + " crates to the player" : "") + ".");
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

        private void Consume(MapEvent mapEvent, MapEventSide side, Dictionary<PartyBase, double> measured)
        {
            if (side == null) return;
            var won = mapEvent.HasWinner && mapEvent.WinningSide == side.MissionSide;
            var perItem = Settings.Double(K.AmmoTroopsPerSupply);
            var recovery = Settings.Double(K.AmmoWinRecoveryPercent);
            foreach (var mapEventParty in side.Parties)
            {
                var party = mapEventParty?.Party;
                var mobile = party?.MobileParty;
                if (!PartySupply.KeepsStock(mobile)) continue;
                var stock = PartySupply.Stock(mobile);
                if (stock <= 0) continue;
                var player = PartySupply.HeroesUseSupplies(mobile);

                double loads;
                if (measured != null)
                {
                    measured.TryGetValue(party, out loads);
                }
                else
                {
                    // Estimate: heroes (player parties only) are supplied first, the troops share the rest.
                    var fought = RangedTroopsInBattle(mapEventParty);
                    var heroes = player ? HeroesWithAmmoInBattle(mapEventParty) : 0;
                    if (fought <= 0 && heroes <= 0) continue;
                    var minPercent = Settings.Double(K.AmmoMinPercent);
                    var usePercent = Settings.Double(K.AmmoBattleUsePercent);
                    loads = AmmoSupply.EstimateLoadsSpent(heroes, AmmoSupply.HeroFraction(stock, perItem, heroes, minPercent), usePercent) +
                            AmmoSupply.EstimateLoadsSpent(fought,
                                AmmoSupply.TroopFractionAfterHeroes(stock, perItem, heroes, fought, minPercent), usePercent);
                }

                var spent = AmmoSupply.ItemsSpent(loads, perItem);
                if (spent <= 0) continue;
                int remove;
                var owed = 0.0;
                if (player)
                {
                    // Exact: a hero's few arrows cost a fraction of a crate, paid once the fractions add up to a crate.
                    remove = AmmoSupply.CratesToRemoveWithDebt(stock, _debts.Get(mobile.StringId),
                        AmmoSupply.NetItemsConsumed(spent, won, recovery), out owed);
                    _debts.Set(mobile.StringId, owed);
                }
                else
                {
                    var hash = ArmyTemplates.StableHash(mobile.StringId + "|" + (long)CampaignTime.Now.ToDays + "|" +
                                                        mapEvent.StringId + "|" + (int)side.MissionSide);
                    remove = AmmoSupply.ItemsToRemove(stock, spent, won, recovery, hash);
                }

                if (remove > 0) PartySupply.Change(mobile.ItemRoster, -remove);

                if (mobile.IsMainParty && NetworkRole.HasLocalPlayer && Settings.On(K.AmmoNotify))
                {
                    var used = Math.Round(spent, 1);
                    InformationManager.DisplayMessage(new InformationMessage(
                        "Ammunition: about " + used + " crate(s) shot" + (measured != null ? "" : " (estimated)") +
                        (won ? ", part recovered from the field" : ", nothing recovered") + "; " + remove +
                        " crate(s) used up, " + PartySupply.Stock(mobile) + " left" +
                        (owed > 0 ? " (" + Math.Round(owed, 2) + " of a crate carried over)" : "") + ".",
                        remove > 0 ? Colors.Yellow : Colors.Green));
                }
            }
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

        private static void OnDailyTickTown(Town town)
        {
            if (!Active || town == null || !town.IsTown) return;
            try
            {
                var settlement = town.Settlement;
                if (settlement == null || settlement.IsUnderSiege) return;
                var add = AmmoSupply.TownRestock(PartySupply.Stock(settlement.ItemRoster), Settings.Int(K.AmmoTownStock),
                    Settings.Int(K.AmmoTownRestockPerDay));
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

        /// <summary>An AI lord in a friendly town tops his supplies up to ammo.ai_target_percent.</summary>
        private static void TryBuy(MobileParty party, Settlement settlement)
        {
            if (!Active || party == null || settlement == null || !settlement.IsTown) return;
            if (!party.IsLordParty || party.IsMainParty || party.IsDisbanding) return;
            var leader = party.LeaderHero;
            if (leader == null || leader.IsHumanPlayerCharacter) return;
            try
            {
                var town = settlement.Town;
                if (town == null || settlement.Party == null || settlement.IsUnderSiege) return;
                if (FactionManager.IsAtWarAgainstFaction(party.MapFaction, settlement.MapFaction)) return;

                var have = PartySupply.Stock(party);
                var target = AmmoSupply.ItemsNeeded(PartySupply.HealthyRangedTroops(party),
                    Settings.Double(K.AmmoTroopsPerSupply), Settings.Double(K.AmmoAiTargetPercent));
                if (have >= target) return;
                var available = PartySupply.Stock(settlement.ItemRoster);
                if (available <= 0) return;

                var item = SupplyItem.Item;
                var price = town.GetItemPrice(item, party, false);
                var count = AmmoSupply.ItemsToBuy(have, target, available, leader.Gold, price, Settings.Int(K.AmmoAiKeepGold));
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
