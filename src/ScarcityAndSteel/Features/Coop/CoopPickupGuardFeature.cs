using System;
using System.Collections.Generic;
using System.Globalization;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Source.Missions.Handlers;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// AI soldiers leave items on the ground in co-op battles (DECISIONS CO34). The friend's 1.6.0 crash in a co-op siege
    /// was the game's own search for something to pick up: <c>HumanAIComponent.ItemPickupTick</c> asks
    /// <c>Scene.SelectEntitiesInBoxWithScriptComponent&lt;SpawnedItemEntity&gt;</c> for the items near a soldier, and the
    /// engine's filter (TaleWorlds.Native.dll at 0x4c4730, inside <c>IMono_Scene::select_entities_in_box_with_script_component</c>)
    /// read an item the scene still listed after it had gone (address -1). Coop keeps the items on the ground the same in
    /// both players' battles by removing and re-creating them and by taking back pickups it can't match (43 in the last two
    /// minutes before that crash), so in a co-op battle that search is the exposed part. Battle only, every machine;
    /// nothing is saved.
    /// </summary>
    public sealed class CoopPickupGuardFeature : Feature
    {
        internal const string FeatureId = "coop.pickup_guard";

        public override string Id => FeatureId;

        public override string ToggleKey => K.CoopPickupGuard;

        public override void OnMissionBehaviorInitialize(Mission mission) => mission.AddMissionBehavior(new CoopPickupGuardLogic());

        public override string Describe() => CoopPickupGuardLogic.LastSummary ?? "no co-op battle yet";
    }

    /// <summary>
    /// In every battle of a co-op session (field battle, siege, sally-out; since 1.8.0 also hideouts and the lord's hall
    /// fight that Coop v0.1.9 added), every human soldier's AI gets the game's own switch
    /// (<see cref="HumanAIComponent.ForceDisablePickUpForAgent"/>, read only by <c>HumanAIComponent.OnTick</c>: it skips the
    /// search and the walk to an item). The switch is set when a soldier is built and, every 2 s, on any soldier whose AI
    /// was made since (the game makes a new one when a soldier's controller changes, as when Coop hands a battle to the
    /// other player). Players pick things up as usual; stone piles and engines are used through their own machines, not
    /// this search. Pickups seen after the switch are counted for the log.
    /// </summary>
    internal sealed class CoopPickupGuardLogic : MissionLogic
    {
        internal static string LastSummary;

        /// <summary>Autotest: guard this single-player battle as if it were a co-op one.</summary>
        internal static bool ForceForTest;

        /// <summary>Autotest: count pickups in a battle that is not guarded (the comparison).</summary>
        internal static bool CountForTest;

        /// <summary>The last battle's figures (read by the autotest).</summary>
        internal static bool LastGuarded;

        internal static int LastSwitchedOff;
        internal static int LastPickupsBySwitchedOff;
        internal static int LastAiPickups;
        internal static int LastPileItems;

        private const float SweepSeconds = 2f;

        private readonly HashSet<HumanAIComponent> _off = new HashSet<HumanAIComponent>();
        private readonly Dictionary<StonePile, int> _piles = new Dictionary<StonePile, int>();
        private Mission _subscribed;
        private bool _battle;
        private bool _coop;
        private bool _siege;
        private string _where = "battle";
        private bool _active;
        private bool _failed;
        private float _nextSweep;
        private int _atBuild;
        private int _later;
        private int _pickupsBySwitchedOff;
        private int _aiPickups;
        private int _playerPickups;
        private int _pileItems;

        public override void AfterStart()
        {
            try
            {
                LastSummary = null;
                var mission = Mission;
                if (mission == null) return;
                _coop = NetworkRole.CoopActive;
                _siege = mission.IsSiegeBattle || mission.IsSallyOutBattle;
                _battle = mission.IsFieldBattle || _siege;
                if (mission.IsNavalBattle || mission.IsNavalRaidBattle)
                {
                    // War Sails: the game calls these none of the three either, and a battle between ships has an end logic of its own (WS2).
                    _battle = true;
                    _where = mission.IsNavalBattle ? "sea battle" : "landing from the sea";
                }

                if (!_battle && _coop && mission.CombatType == Mission.MissionCombatType.Combat && mission.GetMissionBehavior<BattleEndLogic>() != null)
                {
                    // Hideouts and the lord's hall run without team AI, so the game calls them none of the three; like
                    // every battle they have its battle-end logic.
                    _battle = true;
                    _where = mission.GetMissionBehavior<LordsHallFightMissionController>() != null ? "lord's hall fight" : "hideout or other small fight";
                }
                else if (_siege)
                {
                    _where = "siege";
                }

                Check(mission);
            }
            catch (Exception ex)
            {
                Fail(ex, "AfterStart");
            }
        }

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            if (!_active || _failed) return;
            try
            {
                if (SwitchOff(agent)) _atBuild++;
            }
            catch (Exception ex)
            {
                Fail(ex, "build");
            }
        }

        public override void OnMissionTick(float dt)
        {
            if (!_battle || _failed) return;
            var mission = Mission;
            if (mission == null || mission.MissionEnded) return;
            try
            {
                if ((!_active && (_coop || ForceForTest)) || (_subscribed == null && CountForTest)) Check(mission);
                if (!_active || mission.CurrentTime < _nextSweep) return;
                _nextSweep = mission.CurrentTime + SweepSeconds;
                var agents = mission.Agents;
                for (var i = 0; i < agents.Count; i++)
                {
                    if (SwitchOff(agents[i])) _later++;
                }

                if (_siege) CountPiles(mission);
            }
            catch (Exception ex)
            {
                Fail(ex, "tick");
            }
        }

        public override void OnRemoveBehavior()
        {
            try
            {
                Unsubscribe();
                if (_battle && (_active || CountForTest))
                {
                    LastGuarded = _active;
                    LastSwitchedOff = _atBuild + _later;
                    LastPickupsBySwitchedOff = _pickupsBySwitchedOff;
                    LastAiPickups = _aiPickups;
                    LastPileItems = _pileItems;
                    LastSummary = Summary();
                    Log.Info("[" + CoopPickupGuardFeature.FeatureId + "] " + LastSummary + ".");
                }
            }
            catch (Exception ex)
            {
                Log.Error(CoopPickupGuardFeature.FeatureId, ex, "remove");
            }

            _off.Clear();
            _piles.Clear();
            base.OnRemoveBehavior();
        }

        /// <summary>Starts guarding (and counting) once the battle qualifies; cheap enough for every tick until then.</summary>
        private void Check(Mission mission)
        {
            if (!_battle || mission == null) return;
            if (!_active && (_coop || ForceForTest) && Settings.On(K.CoopPickupGuard))
            {
                _active = true;
                var agents = mission.Agents;
                for (var i = 0; i < agents.Count; i++)
                {
                    if (SwitchOff(agents[i])) _atBuild++;
                }

                _nextSweep = mission.CurrentTime + SweepSeconds;
                Log.Info("[" + CoopPickupGuardFeature.FeatureId + "] " + (_coop ? "co-op " : "autotest ") +
                         _where + ": AI soldiers leave items on the ground (" + _atBuild + " so far).");
            }

            if (_subscribed == null && (_active || CountForTest))
            {
                mission.OnItemPickUp += OnPickUp;
                _subscribed = mission;
            }
        }

        private bool SwitchOff(Agent agent)
        {
            if (agent == null || !agent.IsHuman) return false;
            var ai = agent.HumanAIComponent;
            if (ai == null || !_off.Add(ai)) return false;
            ai.ForceDisablePickUpForAgent();
            return true;
        }

        private void OnPickUp(Agent agent, SpawnedItemEntity item)
        {
            try
            {
                if (agent == null) return;
                if (agent.Controller == AgentControllerType.AI)
                {
                    _aiPickups++;
                    var ai = agent.HumanAIComponent;
                    if (ai != null && _off.Contains(ai)) _pickupsBySwitchedOff++;
                }
                else if (agent.Controller == AgentControllerType.Player)
                {
                    _playerPickups++;
                }
            }
            catch (Exception ex)
            {
                Fail(ex, "pickup");
            }
        }

        /// <summary>Siege: stones and fire pots taken from the piles on the walls since the last look (rises are ignored).</summary>
        private void CountPiles(Mission mission)
        {
            var objects = mission.MissionObjects;
            for (var i = 0; i < objects.Count; i++)
            {
                if (!(objects[i] is StonePile pile)) continue;
                var now = pile.AmmoCount;
                if (_piles.TryGetValue(pile, out var before) && now < before) _pileItems += before - now;
                _piles[pile] = now;
            }
        }

        private string Summary()
        {
            var text = _active
                ? (_coop ? "co-op " : "autotest ") + _where + ": ground pickups switched off for " +
                  (_atBuild + _later).ToString(CultureInfo.InvariantCulture) + " AI soldier(s) (" + _later + " after the start); pickups after: " +
                  _pickupsBySwitchedOff + " by them, " + (_aiPickups - _pickupsBySwitchedOff) + " by other AI soldiers, " + _playerPickups + " by players"
                : "not guarded (comparison) " + _where + ": " + _aiPickups + " pickup(s) by AI soldiers, " + _playerPickups + " by players";
            if (_siege) text += "; " + _pileItems + " stone(s) or fire pot(s) taken from the piles";
            if (_failed) text += "; stopped after an error";
            return text;
        }

        private void Unsubscribe()
        {
            if (_subscribed == null) return;
            _subscribed.OnItemPickUp -= OnPickUp;
            _subscribed = null;
        }

        private void Fail(Exception ex, string where)
        {
            // Fail safe: soldiers already switched off stay so; nothing more for the rest of this battle.
            _failed = true;
            Unsubscribe();
            Log.Error(CoopPickupGuardFeature.FeatureId, ex, where);
        }
    }
}
