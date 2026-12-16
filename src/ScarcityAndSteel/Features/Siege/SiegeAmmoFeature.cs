using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Siege
{
    /// <summary>
    /// More ammunition for the defenders of a siege assault (DECISIONS SG7, <see cref="SiegeAmmo"/>): the multiplier is
    /// set by the walls' level. Battle only, every machine; nothing is saved.
    /// </summary>
    public sealed class SiegeAmmoFeature : Feature
    {
        internal const string FeatureId = "siege.ammo";

        public override string Id => FeatureId;

        public override string ToggleKey => K.SiegeAmmo;

        public override void OnMissionBehaviorInitialize(Mission mission) => mission.AddMissionBehavior(new SiegeAmmoLogic());

        public override string Describe()
            => "walls level 1 x" + Settings.Double(K.SiegeAmmoLevel1).ToString("0.#", CultureInfo.InvariantCulture) +
               ", level 3 x" + Settings.Double(K.SiegeAmmoLevel3).ToString("0.#", CultureInfo.InvariantCulture) + "; " +
               (SiegeAmmoLogic.LastSummary ?? "no siege assault yet");
    }

    /// <summary>
    /// In a siege assault the multiplier comes from the walls' level the scene was opened with ("level_1" to "level_3").
    /// At the start, and every few seconds after for anything new, each stone pile on the walls (stones and fire pots)
    /// and each defenders' catapult or ballista that is still untouched gets the multiplier's worth of ammunition (its
    /// current count is raised; the starting count the game draws the pile of ammunition from is kept, so the pile looks
    /// full until the extra is used). Every machine of a co-op battle does the same at the same point, so the counts Coop
    /// sends between them agree; anything already used or set by Coop is left alone. After deployment, every second, each
    /// defender this machine runs (soldiers and its own player) whose quiver, bag of bolts or stack of throwing weapons
    /// is down to a third is filled up from an extra supply of (multiplier - 1) full loads per stack, given when the
    /// soldier is first seen. Stones and fire pots carried from the piles are not topped up.
    /// </summary>
    internal sealed class SiegeAmmoLogic : MissionLogic
    {
        internal static string LastSummary;

        /// <summary>Stone piles and engines the last siege assault raised (read by the autotest).</summary>
        internal static int LastPiles;

        internal static int LastEngines;

        private const float ScanSeconds = 5f;
        private const float TopUpSeconds = 1f;
        private const int SlotCount = (int)EquipmentIndex.NumAllWeaponSlots;

        /// <summary>UsableMachine.AmmoPickUpPoints (protected).</summary>
        private static readonly PropertyInfo PickUpPoints = AccessTools.Property(typeof(UsableMachine), "AmmoPickUpPoints");

        private readonly HashSet<MissionObject> _looked = new HashSet<MissionObject>();
        private int[][] _supply = new int[256][];
        private bool _active;
        private bool _failed;
        private int _wallLevel;
        private double _multiplier;
        private float _nextScan;
        private float _nextTopUp;

        private int _piles;
        private int _pileAmmoBefore;
        private int _pileAmmoAfter;
        private int _engines;
        private int _engineAmmoBefore;
        private int _engineAmmoAfter;
        private int _soldiers;
        private int _stacks;
        private int _topUps;
        private int _itemsGiven;

        public override void AfterStart()
        {
            try
            {
                var mission = Mission;
                _active = mission != null && mission.IsSiegeBattle && Settings.On(K.SiegeAmmo) && !TaomBattles.Staged;
                if (!_active) return;
                _wallLevel = SiegeAmmo.WallLevel(mission.SceneLevels);
                _multiplier = SiegeAmmo.Multiplier(_wallLevel, Settings.Double(K.SiegeAmmoLevel1), Settings.Double(K.SiegeAmmoLevel3));
                if (_multiplier < 1.001)
                {
                    _active = false;
                    return;
                }

                Raise(mission);
                Log.Info("[" + SiegeAmmoFeature.FeatureId + "] siege assault, " + WallsText() + ": defenders' ammunition x" +
                         _multiplier.ToString("0.##", CultureInfo.InvariantCulture) + "; " + MachinesText() + ".");
            }
            catch (Exception ex)
            {
                _active = false;
                Log.Error(SiegeAmmoFeature.FeatureId, ex, "AfterStart");
            }
        }

        public override void OnMissionTick(float dt)
        {
            if (!_active || _failed) return;
            var mission = Mission;
            if (mission == null || mission.MissionEnded) return;
            var now = mission.CurrentTime;
            try
            {
                if (now >= _nextScan)
                {
                    _nextScan = now + ScanSeconds;
                    Raise(mission);
                }

                if (mission.IsDeploymentFinished && now >= _nextTopUp)
                {
                    _nextTopUp = now + TopUpSeconds;
                    TopUp(mission);
                }
            }
            catch (Exception ex)
            {
                // Fail safe: what was given stays; nothing more for the rest of this battle.
                _failed = true;
                Log.Error(SiegeAmmoFeature.FeatureId, ex, "tick");
            }
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            var index = affectedAgent?.Index ?? -1;
            if (index >= 0 && index < _supply.Length) _supply[index] = null;
        }

        public override void OnRemoveBehavior()
        {
            try
            {
                if (_active)
                {
                    var text = "Siege ammunition (" + WallsText() + ", x" + _multiplier.ToString("0.##", CultureInfo.InvariantCulture) + "): " +
                               MachinesText() + "; " + _soldiers + " defender(s) with " + _stacks + " stack(s) of arrows, bolts or " +
                               "throwing weapons, topped up " + _topUps + " time(s) with " + _itemsGiven + " item(s)" +
                               (_failed ? "; stopped after an error" : "");
                    LastSummary = text;
                    LastPiles = _piles;
                    LastEngines = _engines;
                    Log.Info(text + ".");
                }
            }
            catch (Exception ex)
            {
                Log.Error(SiegeAmmoFeature.FeatureId, ex, "remove");
            }

            base.OnRemoveBehavior();
        }

        private string WallsText() => _wallLevel > 0 ? "walls level " + _wallLevel : "walls level unknown (counted as 1)";

        private string MachinesText()
            => _piles + " stone pile(s) " + _pileAmmoBefore + " -> " + _pileAmmoAfter + ", " + _engines + " engine(s) " +
               _engineAmmoBefore + " -> " + _engineAmmoAfter;

        /// <summary>Each stone pile and defenders' engine not looked at yet: raised once if untouched.</summary>
        private void Raise(Mission mission)
        {
            var objects = mission.MissionObjects;
            for (var i = 0; i < objects.Count; i++)
            {
                var missionObject = objects[i];
                if (missionObject is StonePile pile)
                {
                    if (_looked.Add(pile)) RaisePile(pile);
                }
                else if (missionObject is RangedSiegeWeapon engine)
                {
                    if (!_looked.Contains(engine) && RaiseEngine(engine)) _looked.Add(engine);
                }
            }
        }

        private void RaisePile(StonePile pile)
        {
            if (pile.Side != BattleSideEnum.Defender) return;
            var start = pile.StartingAmmoCount;
            // The game starts a pile with its starting count; anything else was used or set by Coop already.
            if (start <= 0 || pile.AmmoCount != start) return;
            var raised = SiegeAmmo.MachineAmmo(start, _multiplier);
            if (raised <= start) return;
            pile.SetAmmo(raised);
            _piles++;
            _pileAmmoBefore += start;
            _pileAmmoAfter += raised;
        }

        /// <summary>False to look again at the next scan (the engine isn't set up yet).</summary>
        private bool RaiseEngine(RangedSiegeWeapon engine)
        {
            if (engine.Side != BattleSideEnum.Defender) return true;
            var start = engine.StartingAmmoCount;
            // The game keeps one shot loaded: an untouched engine counts its starting ammunition less one.
            var untouched = Math.Max(0, start - 1);
            if (start <= 0 || engine.AmmoCount != untouched) return true;
            // Redrawing the ammunition reads the engine's first pick-up point.
            if (!(PickUpPoints?.GetValue(engine) is List<StandingPoint> points) || points.Count == 0) return false;
            var raised = SiegeAmmo.MachineAmmo(start, _multiplier) - 1;
            if (raised <= untouched) return true;
            engine.SetAmmo(raised);
            _engines++;
            _engineAmmoBefore += start;
            _engineAmmoAfter += raised + 1;
            return true;
        }

        private void TopUp(Mission mission)
        {
            var agents = mission.Agents;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent == null || !agent.IsHuman || !agent.IsActive()) continue;
                var team = agent.Team;
                if (team == null || team.Side != BattleSideEnum.Defender) continue;
                if (!MissionAgents.IsLocalAi(agent) && !MissionAgents.IsLocalPlayer(agent)) continue;
                var supply = SupplyOf(agent);
                if (supply == null) continue;
                var equipment = agent.Equipment;
                for (var s = 0; s < SlotCount; s++)
                {
                    if (supply[s] <= 0) continue;
                    var slot = EquipmentIndex.WeaponItemBeginSlot + s;
                    var weapon = equipment[slot];
                    if (weapon.IsEmpty || !IsAmmo(weapon)) continue;
                    int amount = weapon.Amount;
                    var add = SiegeAmmo.TopUp(amount, weapon.ModifiedMaxAmount, supply[s]);
                    if (add <= 0) continue;
                    agent.SetWeaponAmountInSlot(slot, (short)(amount + add), false);
                    supply[s] -= add;
                    _topUps++;
                    _itemsGiven += add;
                }
            }
        }

        /// <summary>The soldier's extra supply per weapon slot, given the first time he is seen; null if he has none.</summary>
        private int[] SupplyOf(Agent agent)
        {
            var index = agent.Index;
            if (index < 0) return null;
            if (index >= _supply.Length) Array.Resize(ref _supply, Math.Max(index + 1, _supply.Length * 2));
            var supply = _supply[index];
            if (supply != null) return supply;
            supply = new int[SlotCount];
            var equipment = agent.Equipment;
            var any = false;
            for (var s = 0; s < SlotCount; s++)
            {
                var weapon = equipment[EquipmentIndex.WeaponItemBeginSlot + s];
                if (weapon.IsEmpty || !IsAmmo(weapon)) continue;
                supply[s] = SiegeAmmo.ExtraSupply(weapon.ModifiedMaxAmount, _multiplier);
                if (supply[s] <= 0) continue;
                any = true;
                _stacks++;
            }

            if (any) _soldiers++;
            _supply[index] = supply;
            return supply;
        }

        /// <summary>Arrows, bolts and throwing weapons; not the stones and fire pots carried from the walls' piles.</summary>
        private static bool IsAmmo(MissionWeapon weapon)
        {
            var item = weapon.Item;
            var primary = item?.PrimaryWeapon;
            if (primary == null || weapon.ModifiedMaxAmount <= 0) return false;
            if ((item.ItemFlags & ItemFlags.DropOnWeaponChange) != 0) return false;
            switch (primary.WeaponClass)
            {
                case WeaponClass.Arrow:
                case WeaponClass.Bolt:
                case WeaponClass.Cartridge:
                case WeaponClass.SlingStone:
                case WeaponClass.Stone:
                case WeaponClass.ThrowingAxe:
                case WeaponClass.ThrowingKnife:
                case WeaponClass.Javelin:
                    return true;
                default:
                    return false;
            }
        }
    }
}
