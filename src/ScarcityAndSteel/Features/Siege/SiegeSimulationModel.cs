using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Siege
{
    /// <summary>
    /// Decorator over the auto-resolve (combat simulation) model. In a siege assault map event (not naval) one
    /// defender counts as siege.autoresolve.defender_ratio attackers (<see cref="SiegeBalance"/>):
    ///  * ticks per round: the field-battle formula with ratio x the remaining defenders (replaces the game's
    ///    wall- and engine-driven siege formula);
    ///  * a hit on a defender does 1/ratio of its damage;
    ///  * the game's -10 % siege attacker advantage is cancelled, and its side-specific troop-type modifiers
    ///    (archers on the walls) are replaced by the mean of both sides' values.
    /// Everything else delegates. Runs where auto-resolve runs: single player, or the Coop server (Coop's clients do
    /// not simulate battles). Uses no randomness of its own.
    /// </summary>
    internal sealed class SiegeSimulationModel : CombatSimulationModel
    {
        private static AccessTools.FieldRef<MapEventSide, float> _leaderModifier;
        private static bool _leaderModifierLookedUp;
        private static double? _exponent;

        private static bool Applies(MapEvent mapEvent)
        {
            return mapEvent != null && Settings.On(K.SiegeAutoResolve) && mapEvent.IsSiegeAssault && !mapEvent.IsNavalMapEvent &&
                   mapEvent.DefenderSide != null && mapEvent.AttackerSide != null;
        }

        public override ExplainedNumber SimulateHit(CharacterObject strikerTroop, CharacterObject struckTroop, PartyBase strikerParty,
            PartyBase struckParty, float strikerAdvantage, MapEvent battle, BattleEnvironment battleEnvironment, float strikerSideMorale,
            float struckSideMorale)
        {
            var result = BaseModel.SimulateHit(strikerTroop, struckTroop, strikerParty, struckParty, strikerAdvantage, battle,
                battleEnvironment, strikerSideMorale, struckSideMorale);
            try
            {
                if (strikerParty == null || struckParty == null || !Applies(battle)) return result;
                var struckDefender = struckParty.Side == BattleSideEnum.Defender;
                var factor = ContextFactor(strikerTroop, struckTroop, strikerParty, struckParty, battle);
                if (!struckDefender && factor == 1.0) return result;
                var divisor = struckDefender ? Settings.Double(K.SiegeAutoResolveRatio) : 1.0;
                return new ExplainedNumber(SiegeBalance.HitDamage(result.ResultNumber, factor, divisor));
            }
            catch (Exception ex)
            {
                Log.Error(SiegeAutoResolveFeature.FeatureId, ex, "simulated hit");
                return result;
            }
        }

        public override (int defenderRounds, int attackerRounds) GetSimulationTicksForBattleRound(MapEvent mapEvent)
        {
            try
            {
                if (Applies(mapEvent))
                {
                    return SiegeBalance.SimulationTicks(mapEvent.DefenderSide.NumRemainingSimulationTroops,
                        mapEvent.AttackerSide.NumRemainingSimulationTroops, Settings.Double(K.SiegeAutoResolveRatio), mapEvent.IsInvulnerable,
                        (int)mapEvent.RetreatingSide);
                }
            }
            catch (Exception ex)
            {
                Log.Error(SiegeAutoResolveFeature.FeatureId, ex, "simulation ticks");
            }

            return BaseModel.GetSimulationTicksForBattleRound(mapEvent);
        }

        public override void GetBattleAdvantage(MapEvent mapEvent, out ExplainedNumber defenderAdvantage, out ExplainedNumber attackerAdvantage)
        {
            BaseModel.GetBattleAdvantage(mapEvent, out defenderAdvantage, out attackerAdvantage);
            try
            {
                if (Applies(mapEvent)) attackerAdvantage.AddFactor(-SiegeBalance.VanillaSiegeAttackerFactor);
            }
            catch (Exception ex)
            {
                Log.Error(SiegeAutoResolveFeature.FeatureId, ex, "battle advantage");
            }
        }

        /// <summary>
        /// Factor that swaps the side-specific troop-type modifiers of the striker and the struck troop for the shared
        /// ones (<see cref="SiegeBalance.ContextFactor"/>), read from the current military power model.
        /// </summary>
        private static double ContextFactor(CharacterObject striker, CharacterObject struck, PartyBase strikerParty, PartyBase struckParty,
            MapEvent battle)
        {
            if (striker == null || struck == null) return 1;
            var context = battle.SimulationContext;
            if (context == MapEvent.PowerCalculationContext.Estimated) return 1; // the game adds no context modifier then
            var model = Campaign.Current?.Models?.MilitaryPowerModel;
            if (model == null) return 1;

            double strikerNow = model.GetContextModifier(striker, strikerParty.Side, context);
            var strikerShared = SiegeBalance.SharedContext(model.GetContextModifier(striker, BattleSideEnum.Attacker, context),
                model.GetContextModifier(striker, BattleSideEnum.Defender, context));
            double struckNow = model.GetContextModifier(struck, struckParty.Side, context);
            var struckShared = SiegeBalance.SharedContext(model.GetContextModifier(struck, BattleSideEnum.Attacker, context),
                model.GetContextModifier(struck, BattleSideEnum.Defender, context));
            if (strikerNow == strikerShared && struckNow == struckShared) return 1;

            return SiegeBalance.ContextFactor(LeaderModifier(strikerParty), strikerNow, strikerShared, LeaderModifier(struckParty), struckNow,
                struckShared, HitPowerExponent);
        }

        /// <summary>
        /// How much the better troop's power counts in a simulated hit: the game's number, or the one of TAOM's own model,
        /// where quality counts less (0.5 in v2.0.42.3, from its settings file; read by name).
        /// </summary>
        private static double HitPowerExponent
        {
            get
            {
                if (!GameWorld.MiddleEarth) return SiegeBalance.HitPowerExponent;
                if (_exponent == null)
                {
                    var value = TaomMethods.OfModel<float>(Campaign.Current?.Models?.CombatSimulationModel,
                        "TAOM.Features.BattleBalance.Models.TaomCombatSimulationModel", "PowerRatioExponent",
                        "simulated sieges count on the game's value of better troops");
                    _exponent = value > 0f && value <= 2f ? value : SiegeBalance.HitPowerExponent;
                }

                return _exponent.Value;
            }
        }

        /// <summary>A new campaign reads the number again.</summary>
        internal static void Forget() => _exponent = null;

        /// <summary>The side's cached leader modifier (a private field the game's SimulateHit reads too); 0 if unreadable.</summary>
        private static float LeaderModifier(PartyBase party)
        {
            var side = party?.MapEventSide;
            if (side == null) return 0;
            if (!_leaderModifierLookedUp)
            {
                _leaderModifierLookedUp = true;
                try
                {
                    _leaderModifier = AccessTools.FieldRefAccess<MapEventSide, float>("LeaderSimulationModifier");
                }
                catch (Exception ex)
                {
                    Log.Warn("siege: MapEventSide.LeaderSimulationModifier not found (" + ex.Message + "); auto-resolve assumes 0.");
                }
            }

            return _leaderModifier == null ? 0f : _leaderModifier(side);
        }

        // ---- Everything else delegates ---------------------------------------------------------------------------

        public override ExplainedNumber SimulateHit(Ship strikerShip, Ship struckShip, PartyBase strikerParty, PartyBase struckParty,
            SiegeEngineType siegeEngine, float strikerAdvantage, MapEvent battle, out int troopCasualties) =>
            BaseModel.SimulateHit(strikerShip, struckShip, strikerParty, struckParty, siegeEngine, strikerAdvantage, battle, out troopCasualties);

        public override int GetNumberOfEquipmentsBuilt(Settlement settlement) => BaseModel.GetNumberOfEquipmentsBuilt(settlement);

        public override float GetMaximumSiegeEquipmentProgress(Settlement settlement) => BaseModel.GetMaximumSiegeEquipmentProgress(settlement);

        public override float GetSettlementAdvantage(Settlement settlement) => BaseModel.GetSettlementAdvantage(settlement);

        public override float GetShipSiegeEngineHitChance(Ship ship, SiegeEngineType siegeEngineType, BattleSideEnum battleSide) =>
            BaseModel.GetShipSiegeEngineHitChance(ship, siegeEngineType, battleSide);

        public override int GetPursuitRoundCount(MapEvent mapEvent) => BaseModel.GetPursuitRoundCount(mapEvent);

        public override float GetBluntDamageChance(CharacterObject strikerTroop, CharacterObject strikedTroop, PartyBase strikerParty,
            PartyBase strikedParty, MapEvent battle) =>
            BaseModel.GetBluntDamageChance(strikerTroop, strikedTroop, strikerParty, strikedParty, battle);

        public override CampaignTime GetSimulationTickInterval(MapEvent mapEvent) => BaseModel.GetSimulationTickInterval(mapEvent);

        public override int GetParticipatingTroopCount(MapEventSide side) => BaseModel.GetParticipatingTroopCount(side);

        public override float GetShipCombatImportance(Ship ship) => BaseModel.GetShipCombatImportance(ship);

        public override float GetShipCombatScore(Ship ship) => BaseModel.GetShipCombatScore(ship);
    }
}
