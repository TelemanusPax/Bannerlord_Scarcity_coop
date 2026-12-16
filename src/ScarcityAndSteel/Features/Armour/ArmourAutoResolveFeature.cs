using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ScarcityAndSteel.Core.Armour;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.Armour
{
    /// <summary>
    /// Auto-resolve reflects the armour curve (DECISIONS AT33, AT34): a simulated hit on a troop does
    /// <see cref="AutoResolveArmour.DamageFactor"/> of its damage, from the troop's armour with and without the curve
    /// (the whole of it by default since 1.6.0). Troop strengths are left to the game: counting armour there would change
    /// every AI decision built on strength (AT34).
    /// Registered for every campaign; only the machine that simulates battles uses it (single player, or the Coop
    /// server). Uses no randomness of its own.
    /// </summary>
    public sealed class ArmourAutoResolveFeature : Feature
    {
        internal const string FeatureId = "armour.autoresolve";

        public override string Id => FeatureId;

        public override string ToggleKey => K.ArmourAutoResolve;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new ArmourSimulationModel());
        }

        public override void OnGameEnd(Game game) => ArmourSimulationModel.Forget();

        public override string Describe()
        {
            if (!Settings.On(K.Armour)) return "armour buffs off, auto-resolve unchanged";
            return "weight " + Settings.Double(K.ArmourAutoResolveWeight).ToString("0.##", CultureInfo.InvariantCulture) +
                   ", damage taken by tier " + ArmourSimulationModel.TierSummary();
        }
    }

    /// <summary>Decorator over the combat simulation model: scales the damage of simulated hits on armoured troops.</summary>
    internal sealed class ArmourSimulationModel : CombatSimulationModel
    {
        private static readonly Dictionary<CharacterObject, double> Factors = new Dictionary<CharacterObject, double>();

        /// <summary>At the campaign's end, so nothing of it stays in memory (DECISIONS PF5).</summary>
        internal static void Forget() => Factors.Clear();

        private static int _factorsGeneration = int.MinValue;
        private static double _factorsStrength = double.NaN;

        public override ExplainedNumber SimulateHit(CharacterObject strikerTroop, CharacterObject struckTroop, PartyBase strikerParty,
            PartyBase struckParty, float strikerAdvantage, MapEvent battle, BattleEnvironment battleEnvironment, float strikerSideMorale,
            float struckSideMorale)
        {
            var result = BaseModel.SimulateHit(strikerTroop, struckTroop, strikerParty, struckParty, strikerAdvantage, battle,
                battleEnvironment, strikerSideMorale, struckSideMorale);
            try
            {
                if (struckTroop == null || !Settings.On(K.ArmourAutoResolve) || !Settings.On(K.Armour)) return result;
                var factor = Factor(struckTroop);
                return factor >= 1 ? result : new ExplainedNumber((float)(result.ResultNumber * factor));
            }
            catch (Exception ex)
            {
                Log.Error(ArmourAutoResolveFeature.FeatureId, ex, "simulated hit");
                return result;
            }
        }

        /// <summary>The troop's damage factor; regular troops are cached (all their battle outfits averaged), heroes are not.</summary>
        internal static double Factor(CharacterObject troop)
        {
            var strength = Settings.Double(K.ArmourAutoResolveWeight);
            if (troop.IsHero)
            {
                var equipment = troop.HeroObject?.BattleEquipment;
                if (equipment == null) return 1;
                PartArmour heroNow = default, heroVanilla = default;
                AddEquipment(equipment, ref heroNow, ref heroVanilla);
                return AutoResolveArmour.DamageFactor(heroVanilla, heroNow, strength);
            }

            if (_factorsGeneration != ArmourApplier.Generation || !_factorsStrength.Equals(strength))
            {
                Factors.Clear();
                _factorsGeneration = ArmourApplier.Generation;
                _factorsStrength = strength;
            }

            if (Factors.TryGetValue(troop, out var cached)) return cached;
            PartArmour now = default, vanilla = default;
            var outfits = 0;
            foreach (var equipment in troop.BattleEquipments)
            {
                if (equipment == null) continue;
                AddEquipment(equipment, ref now, ref vanilla);
                outfits++;
            }

            var factor = outfits == 0
                ? 1
                : AutoResolveArmour.DamageFactor(Scale(vanilla, 1.0 / outfits), Scale(now, 1.0 / outfits), strength);
            Factors[troop] = factor;
            return factor;
        }

        /// <summary>Mean factor of the game's regular troops by tier, for the log ("T1 1.00, ..., T6 0.71").</summary>
        internal static string TierSummary()
        {
            // The game's troops end at tier 6; other mods have higher ones.
            var sums = new double[16];
            var counts = new int[16];
            var troops = MBObjectManager.Instance?.GetObjectTypeList<CharacterObject>();
            if (troops == null) return "(no troops loaded)";
            foreach (var troop in troops)
            {
                if (troop == null || troop.IsHero || !troop.IsSoldier) continue;
                var tier = troop.Tier;
                if (tier < 1 || tier >= sums.Length) continue;
                sums[tier] += Factor(troop);
                counts[tier]++;
            }

            var text = new StringBuilder();
            for (var tier = 1; tier < sums.Length; tier++)
            {
                if (counts[tier] == 0) continue;
                if (text.Length > 0) text.Append(", ");
                text.Append('T').Append(tier).Append(" x").Append((sums[tier] / counts[tier]).ToString("0.00", CultureInfo.InvariantCulture));
            }

            return text.Length == 0 ? "(no regular troops)" : text.ToString();
        }

        private static void AddEquipment(Equipment equipment, ref PartArmour now, ref PartArmour vanilla)
        {
            for (var slot = EquipmentIndex.ArmorItemBeginSlot; slot < EquipmentIndex.ArmorItemEndSlot; slot++)
            {
                var element = equipment[slot];
                var item = element.Item;
                var armour = item?.ArmorComponent;
                if (armour == null) continue;
                double head = element.GetModifiedHeadArmor(), body = element.GetModifiedBodyArmor();
                double arms = element.GetModifiedArmArmor(), legs = element.GetModifiedLegArmor();
                now.Head += head;
                now.Body += body;
                now.Arms += arms;
                now.Legs += legs;
                if (ArmourApplier.TryGetVanilla(item, out var vHead, out var vBody, out var vLeg, out var vArm))
                {
                    head -= armour.HeadArmor - vHead;
                    body -= armour.BodyArmor - vBody;
                    arms -= armour.ArmArmor - vArm;
                    legs -= armour.LegArmor - vLeg;
                }

                vanilla.Head += Math.Max(0, head);
                vanilla.Body += Math.Max(0, body);
                vanilla.Arms += Math.Max(0, arms);
                vanilla.Legs += Math.Max(0, legs);
            }
        }

        private static PartArmour Scale(PartArmour a, double k) => new PartArmour(a.Head * k, a.Body * k, a.Arms * k, a.Legs * k);

        // ---- Everything else delegates ---------------------------------------------------------------------------

        public override ExplainedNumber SimulateHit(Ship strikerShip, Ship struckShip, PartyBase strikerParty, PartyBase struckParty,
            SiegeEngineType siegeEngine, float strikerAdvantage, MapEvent battle, out int troopCasualties) =>
            BaseModel.SimulateHit(strikerShip, struckShip, strikerParty, struckParty, siegeEngine, strikerAdvantage, battle, out troopCasualties);

        public override (int defenderRounds, int attackerRounds) GetSimulationTicksForBattleRound(MapEvent mapEvent) =>
            BaseModel.GetSimulationTicksForBattleRound(mapEvent);

        public override void GetBattleAdvantage(MapEvent mapEvent, out ExplainedNumber defenderAdvantage, out ExplainedNumber attackerAdvantage) =>
            BaseModel.GetBattleAdvantage(mapEvent, out defenderAdvantage, out attackerAdvantage);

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
