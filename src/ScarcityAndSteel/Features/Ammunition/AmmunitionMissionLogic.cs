using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Ammunition;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Ammunition
{
    /// <summary>
    /// Mission side of arrow logistics, on every machine for the agents that machine simulates: when a soldier is
    /// built, his arrows/bolts (and, with ammo.thrown, throwing weapons) are cut to his party's supply share. Heroes of
    /// a player's party (ammo.heroes.enabled) are cut to the heroes' share, which the supplies fill first; their
    /// throwing weapons follow ammo.heroes.thrown. AI lords' heroes keep their kit. On the single-player authority it
    /// also counts the shots per party (troops and heroes) for <see cref="AmmoLedger"/>, and a second mission of the
    /// same battle (after a retreat) starts from the stock minus the shots of the earlier missions, which are only
    /// deducted when the battle ends; at the start of the player's battle it says how full the troops' and the
    /// heroes' quivers are.
    /// </summary>
    internal sealed class AmmunitionMissionLogic : MissionLogic
    {
        private sealed class Tracked
        {
            public PartyBase Party;
            public double FullLoad;
            public bool CountsThrown;
        }

        private readonly Dictionary<PartyBase, double> _fractions = new Dictionary<PartyBase, double>();
        private readonly Dictionary<PartyBase, double> _heroFractions = new Dictionary<PartyBase, double>();
        private readonly Dictionary<Agent, Tracked> _tracked = new Dictionary<Agent, Tracked>();
        private Dictionary<PartyBase, double> _spentBefore = new Dictionary<PartyBase, double>();
        private bool _started;
        private bool _measure;

        public override void AfterStart()
        {
            EnsureStarted();
        }

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            try
            {
                if (agent == null || !agent.IsHuman || !Settings.On(K.Ammo)) return;
                EnsureStarted();
                if (MissionAgents.IsRemotePuppet(agent)) return; // its owner's machine sets its ammunition
                var troop = agent.Character;
                if (troop == null) return;

                var party = agent.Origin?.BattleCombatant as PartyBase;
                double fraction;
                bool thrown;
                if (troop.IsHero)
                {
                    // The player and companions draw on the party's supplies; AI lords and custom-battle heroes keep their kit.
                    if (!HeroesUseSupplies(party)) return;
                    fraction = HeroFractionFor(party);
                    thrown = Settings.On(K.AmmoHeroesThrown);
                }
                else
                {
                    fraction = FractionFor(party);
                    thrown = Settings.On(K.AmmoThrown);
                }

                var equipment = agent.Equipment;
                if (equipment == null) return;

                var fullLoad = 0;
                for (var slot = EquipmentIndex.Weapon0; slot <= EquipmentIndex.Weapon3; slot++)
                {
                    var weapon = equipment[slot];
                    if (weapon.IsEmpty || !Scaled(weapon, thrown)) continue;
                    int amount = weapon.Amount;
                    if (amount <= 0) continue;
                    fullLoad += amount;
                    var scaled = AmmoSupply.ScaleAmmo(amount, fraction);
                    if (scaled != amount) agent.SetWeaponAmountInSlot(slot, (short)scaled, false);
                }

                if (_measure && party != null && fullLoad > 0)
                {
                    AmmoLedger.Register(party);
                    _tracked[agent] = new Tracked { Party = party, FullLoad = fullLoad, CountsThrown = thrown };
                }
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "OnAgentBuild");
            }
        }

        public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex, Vec3 position,
            Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
        {
            try
            {
                if (!_measure || shooterAgent == null || !_tracked.TryGetValue(shooterAgent, out var tracked)) return;
                if (!tracked.CountsThrown && IsThrownShot(shooterAgent, weaponIndex)) return;
                AmmoLedger.AddLoads(tracked.Party, 1.0 / tracked.FullLoad);
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "OnAgentShootMissile");
            }
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            if (affectedAgent != null) _tracked.Remove(affectedAgent);
        }

        protected override void OnEndMission()
        {
            _tracked.Clear();
            _fractions.Clear();
            _heroFractions.Clear();
            _spentBefore.Clear();
        }

        private void EnsureStarted()
        {
            if (_started) return;
            _started = true;
            try
            {
                if (Campaign.Current == null || !Settings.On(K.Ammo) || SupplyItem.Item == null) return;
                var mapEvent = MapEvent.PlayerMapEvent;
                if (mapEvent == null) return; // not a battle (tournament, town brawl, ...)

                _measure = NetworkRole.IsAuthority && Settings.On(K.AmmoMeasurePlayerBattles);
                if (_measure)
                {
                    AmmoLedger.Begin(mapEvent);
                    // A second mission of this battle (retreat, then attack again): what was shot before is not
                    // deducted until the battle ends, so the quivers start from the stock minus those shots.
                    _spentBefore = AmmoLedger.Snapshot(mapEvent);
                }

                var main = MobileParty.MainParty;
                if (main == null || !NetworkRole.HasLocalPlayer || !Settings.On(K.AmmoNotify)) return;
                var spent = SpentBefore(main.Party);
                if (PartySupply.HealthyRangedTroops(main) > 0)
                {
                    var fraction = PartySupply.CarriedFraction(main, spent);
                    InformationManager.DisplayMessage(new InformationMessage(
                        "Ammunition: your ranged troops carry " + Percent(fraction) + "% of a full load (" +
                        PartySupply.Stock(main) + " Ammunition Supplies" + (spent > 0
                            ? ", about " + AmmoText.Supplies(AmmoSupply.SuppliesSpent(spent, PartySupply.SoldiersPerSupply)) +
                              " of them already shot in this battle"
                            : "") + ").", ColorFor(fraction)));
                }

                // Once per battle: the player's own (and companions') quivers, when they are not full.
                if (!PartySupply.HeroesUseSupplies(main) || PartySupply.HeroesNeedingAmmo(main) <= 0) return;
                var heroFraction = PartySupply.HeroFraction(main, spent);
                if (heroFraction >= 1) return;
                InformationManager.DisplayMessage(new InformationMessage(
                    "Your quivers are at " + Percent(heroFraction) + "%: buy Ammunition Supplies in a town.", ColorFor(heroFraction)));
            }
            catch (Exception ex)
            {
                Log.Error(AmmunitionFeature.FeatureId, ex, "mission start");
            }
        }

        private double FractionFor(PartyBase party)
        {
            if (Campaign.Current == null || party == null) return PartySupply.UnsuppliedFraction;
            if (_fractions.TryGetValue(party, out var cached)) return cached;
            var fraction = PartySupply.CarriedFraction(party.MobileParty, SpentBefore(party));
            _fractions[party] = fraction;
            return fraction;
        }

        /// <summary>Loads the party shot in earlier missions of this battle (single-player authority; else 0).</summary>
        private double SpentBefore(PartyBase party)
        {
            return party != null && _spentBefore.TryGetValue(party, out var loads) ? loads : 0;
        }

        private static bool HeroesUseSupplies(PartyBase party)
        {
            return Campaign.Current != null && party != null && PartySupply.HeroesUseSupplies(party.MobileParty);
        }

        private double HeroFractionFor(PartyBase party)
        {
            if (_heroFractions.TryGetValue(party, out var cached)) return cached;
            var fraction = PartySupply.HeroFraction(party.MobileParty, SpentBefore(party));
            _heroFractions[party] = fraction;
            return fraction;
        }

        private static double Percent(double fraction) => Math.Round(fraction * 100, MidpointRounding.AwayFromZero);

        private static Color ColorFor(double fraction) => fraction < 0.5 ? Colors.Red : fraction < 1 ? Colors.Yellow : Colors.Green;

        /// <summary>Arrows, bolts and other ammunition; throwing weapons only when ammo.thrown is on.</summary>
        private static bool Scaled(MissionWeapon weapon, bool thrown)
        {
            if (weapon.IsAnyAmmo()) return true;
            return thrown && weapon.IsAnyConsumable();
        }

        private static bool IsThrownShot(Agent shooter, EquipmentIndex weaponIndex)
        {
            if (weaponIndex < EquipmentIndex.Weapon0 || weaponIndex > EquipmentIndex.Weapon3) return false;
            var weapon = shooter.Equipment[weaponIndex];
            // A bow or crossbow stays in its slot; a thrown stack is consumable (or empty after the last throw).
            return weapon.IsEmpty || (weapon.IsAnyConsumable() && !weapon.IsAnyAmmo());
        }
    }
}
