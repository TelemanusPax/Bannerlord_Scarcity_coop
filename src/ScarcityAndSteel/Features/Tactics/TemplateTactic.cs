using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Army;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Tactics;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Tactics
{
    /// <summary>
    /// One extra option for a team's vanilla tactic choice. It picks the commander's culture template closest to the
    /// army on the field (<see cref="TacticSelector"/>), then drives the formations through the plan's phases
    /// (<see cref="TacticBrain"/>: opening, commit, assault) with the game's own formation behaviours. Its weight
    /// (<see cref="TacticBrain.PlanWeight"/>) beats the vanilla options while the plan is active; at fallback (the side
    /// is clearly losing) or when switched off it drops below every vanilla weight and the vanilla tactics, including
    /// retreat, take over.
    /// Deterministic: decisions use only mission time and battle counts.
    /// </summary>
    internal sealed class TemplateTactic : TacticComponent
    {
        /// <summary>
        /// Weight while the plan is not in force. Below every vanilla weight (they are never negative), so the team
        /// AI always prefers a vanilla tactic then and leaves this one even if all vanilla options weigh 0.
        /// </summary>
        private const float InactiveWeight = -1f;

        private static int _errorsLogged;

        private readonly TacticsMissionLogic _logic;
        private ArmyTemplate _template;
        private TacticPlan _plan;
        private string _culture;
        private bool _resolved;
        private TacticPhase _phase = TacticPhase.Opening;
        private TacticPhase? _appliedPhase;
        private bool _formationsDirty = true;
        private float _startTime = -1f;
        private double _startRatio = 1;
        private bool _announced;

        public TemplateTactic(Team team, TacticsMissionLogic logic) : base(team)
        {
            _logic = logic;
        }

        protected override float GetTacticWeight()
        {
            try
            {
                if (!Usable()) return InactiveWeight;
                Resolve();
                if (_plan == null) return InactiveWeight;
                UpdatePhase();
                var weight = TacticBrain.Weight(true, _phase);
                return weight > 0f ? weight : InactiveWeight;
            }
            catch (Exception ex)
            {
                LogError(ex, "weight");
                return InactiveWeight;
            }
        }

        protected override void OnApply()
        {
            base.OnApply();
            _formationsDirty = true;
            _appliedPhase = null;
            try
            {
                Announce();
            }
            catch (Exception ex)
            {
                LogError(ex, "announce");
            }
        }

        public override void TickOccasionally()
        {
            if (!AreFormationsCreated) return;
            try
            {
                if (_plan != null && Usable())
                {
                    UpdatePhase();
                    if (_phase != TacticPhase.Fallback)
                    {
                        if (CheckAndSetAvailableFormationsChanged() || _formationsDirty)
                        {
                            ManageFormationCounts();
                            _formationsDirty = false;
                            _appliedPhase = null;
                        }

                        if (_appliedPhase != _phase || IsTacticReapplyNeeded)
                        {
                            ApplyOrders();
                            _appliedPhase = _phase;
                            IsTacticReapplyNeeded = false;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogError(ex, "tick");
            }

            base.TickOccasionally();
        }

        protected override void ManageFormationCounts()
        {
            var together = _plan != null && _plan.KeepCavalryTogether;
            ManageFormationCounts(1, 1, together ? 1 : 2, 1);

            _mainInfantry = Sorted(q => q.IsInfantryFormation).FirstOrDefault();
            if (_mainInfantry != null)
            {
                _mainInfantry.AI.IsMainFormation = true;
                _mainInfantry.AI.Side = FormationAI.BehaviorSide.Middle;
            }

            _archers = Sorted(q => q.IsRangedFormation).FirstOrDefault();

            var cavalry = Sorted(q => q.IsCavalryFormation);
            _leftCavalry = cavalry.Count > 0 ? cavalry[0] : null;
            _rightCavalry = cavalry.Count > 1 ? cavalry[1] : null;
            if (_leftCavalry != null) _leftCavalry.AI.Side = together ? FormationAI.BehaviorSide.Right : FormationAI.BehaviorSide.Left;
            if (_rightCavalry != null) _rightCavalry.AI.Side = FormationAI.BehaviorSide.Right;

            _rangedCavalry = Sorted(q => q.IsRangedCavalryFormation).FirstOrDefault();
        }

        protected override bool CheckAndSetAvailableFormationsChanged()
        {
            var count = Team.GetAIControlledFormationCount();
            if (count != _AIControlledFormationCount)
            {
                _AIControlledFormationCount = count;
                IsTacticReapplyNeeded = true;
                return true;
            }

            return Lost(_mainInfantry, q => q.IsInfantryFormation) || Lost(_archers, q => q.IsRangedFormation) ||
                   Lost(_leftCavalry, q => q.IsCavalryFormation) || Lost(_rightCavalry, q => q.IsCavalryFormation) ||
                   Lost(_rangedCavalry, q => q.IsRangedCavalryFormation);
        }

        private bool Usable()
        {
            if (!Settings.On(K.Tactics)) return false;
            if (Team.IsPlayerTeam && !Settings.On(K.TacticsPlayerTeam)) return false;
            return !_logic.HasRemotePuppets(Team);
        }

        private void Resolve()
        {
            if (_resolved) return;
            var agents = Team.ActiveAgents;
            if (agents == null || agents.Count == 0) return; // nobody on the field yet; try again later
            _culture = CommanderCulture();
            _template = TacticSelector.Select(_culture, Composition(), Settings.On(K.TacticsOtherCultures));
            _plan = _template != null ? TacticPlans.For(_template.Id) : null;
            _resolved = true;
            Log.Info("Tactics: " + Team.Side + " team" + (Team.IsPlayerTeam ? " (player)" : "") + ", commander culture " +
                     (_culture ?? "unknown") + " -> " + (_plan != null ? _template.Id + " (" + _plan.Style + ")" : "vanilla tactics") + ".");
        }

        private void UpdatePhase()
        {
            var now = Team.Mission.CurrentTime;
            var ratio = _logic.ActiveRatio(Team.Side);
            if (_startTime < 0f)
            {
                _startTime = now;
                _startRatio = ratio;
            }

            var situation = new TacticSituation
            {
                ElapsedSeconds = now - _startTime,
                EnemyLossFraction = _logic.LossFraction(TacticsMissionLogic.Opposite(Team.Side)),
                OwnToEnemyRatio = ratio,
                StartOwnToEnemyRatio = _startRatio
            };
            var thresholds = new TacticThresholds
            {
                CommitEnemyLossPercent = Settings.Double(K.TacticsCommitEnemyLoss),
                CommitSeconds = Settings.Double(K.TacticsCommitSeconds),
                AssaultEnemyLossPercent = Settings.Double(K.TacticsAssaultEnemyLoss),
                AssaultSeconds = Settings.Double(K.TacticsAssaultSeconds),
                FallbackRatio = Settings.Double(K.TacticsFallbackRatio)
            };
            var next = TacticBrain.NextPhase(_plan, _phase, situation, thresholds);
            if (next == _phase) return;
            Log.Debug("Tactics: " + Team.Side + " team " + _template.Id + " " + _phase + " -> " + next + " after " +
                      Math.Round(situation.ElapsedSeconds) + " s (enemy losses " +
                      Math.Round(situation.EnemyLossFraction * 100) + "%, strength ratio " + Math.Round(ratio, 2) + ").");
            _phase = next;
        }

        private void ApplyOrders()
        {
            var orders = _plan.OrdersFor(_phase);
            Infantry(_mainInfantry, orders.Infantry);
            Ranged(_archers, orders.Ranged);
            Cavalry(_leftCavalry, orders.Cavalry);
            Cavalry(_rightCavalry, orders.Cavalry);
            HorseArchers(_rangedCavalry, orders.HorseArchers);
        }

        private void Infantry(Formation formation, InfantryOrder order)
        {
            if (!Prepare(formation)) return;
            switch (order)
            {
                case InfantryOrder.Hold:
                    Weight<BehaviorDefend>(formation);
                    break;
                case InfantryOrder.HoldHighGround:
                    var highGround = Weight<BehaviorHoldHighGround>(formation);
                    if (highGround != null) highGround.RangedAllyFormation = _archers;
                    break;
                case InfantryOrder.CautiousAdvance:
                case InfantryOrder.Advance:
                    Weight<BehaviorAdvance>(formation);
                    break;
                default:
                    Weight<BehaviorTacticalCharge>(formation);
                    Weight<BehaviorCharge>(formation);
                    break;
            }
        }

        private void Ranged(Formation formation, RangedOrder order)
        {
            if (!Prepare(formation)) return;
            switch (order)
            {
                case RangedOrder.BehindInfantry:
                    if (_mainInfantry != null && _mainInfantry.CountOfUnits > 0)
                    {
                        var behind = Weight<BehaviorSkirmishBehindFormation>(formation);
                        if (behind != null) behind.ReferenceFormation = _mainInfantry;
                        Weight<BehaviorScreenedSkirmish>(formation);
                    }
                    else
                    {
                        Weight<BehaviorSkirmishLine>(formation);
                    }

                    break;
                case RangedOrder.Line:
                    Weight<BehaviorSkirmishLine>(formation);
                    break;
                case RangedOrder.Skirmish:
                    Weight<BehaviorSkirmish>(formation);
                    Weight<BehaviorScreenedSkirmish>(formation);
                    break;
                default:
                    Weight<BehaviorCharge>(formation);
                    break;
            }
        }

        private static void Cavalry(Formation formation, CavalryOrder order)
        {
            if (!Prepare(formation)) return;
            switch (order)
            {
                case CavalryOrder.GuardFlanks:
                    var protect = Weight<BehaviorProtectFlank>(formation);
                    if (protect != null) protect.FlankSide = formation.AI.Side;
                    Weight<BehaviorCavalryScreen>(formation);
                    break;
                case CavalryOrder.Screen:
                    Weight<BehaviorCavalryScreen>(formation);
                    break;
                case CavalryOrder.Reserve:
                    Weight<BehaviorReserve>(formation);
                    break;
                case CavalryOrder.Flank:
                    Weight<BehaviorFlank>(formation);
                    break;
                case CavalryOrder.RepeatedCharge:
                    Weight<BehaviorTacticalCharge>(formation);
                    Weight<BehaviorFlank>(formation);
                    break;
                default:
                    Weight<BehaviorTacticalCharge>(formation);
                    Weight<BehaviorCharge>(formation);
                    break;
            }
        }

        private static void HorseArchers(Formation formation, HorseArcherOrder order)
        {
            if (!Prepare(formation)) return;
            switch (order)
            {
                case HorseArcherOrder.Harass:
                    Weight<BehaviorHorseArcherSkirmish>(formation);
                    Weight<BehaviorMountedSkirmish>(formation);
                    break;
                case HorseArcherOrder.GuardFlanks:
                    var protect = Weight<BehaviorProtectFlank>(formation);
                    if (protect != null) protect.FlankSide = FormationAI.BehaviorSide.Left;
                    break;
                case HorseArcherOrder.Charge when HorseArcherOrders.KeepShooting(formation):
                    Weight<BehaviorHorseArcherSkirmish>(formation);
                    Weight<BehaviorMountedSkirmish>(formation);
                    break;
                default:
                    Weight<BehaviorCharge>(formation);
                    break;
            }
        }

        /// <summary>Vanilla pattern: clear the weights, restore the always-available defaults (charge, pull back, stop, reserve).</summary>
        private static bool Prepare(Formation formation)
        {
            if (formation == null || formation.CountOfUnits == 0 || formation.AI == null) return false;
            formation.AI.ResetBehaviorWeights();
            SetDefaultBehaviorWeights(formation);
            return true;
        }

        /// <summary>Gives a behaviour full weight if the formation has it (SetBehaviorWeight throws when it does not).</summary>
        private static T Weight<T>(Formation formation) where T : BehaviorComponent
        {
            var behavior = formation.AI.GetBehavior<T>();
            if (behavior != null) behavior.WeightFactor = 1f;
            return behavior;
        }

        private List<Formation> Sorted(Func<FormationQuerySystem, bool> isClass)
        {
            return ChooseAndSortByPriority(FormationsIncludingEmpty, f => f.CountOfUnits > 0 && isClass(f.QuerySystem),
                f => f.IsAIControlled, f => f.QuerySystem.FormationPower);
        }

        private static bool Lost(Formation formation, Func<FormationQuerySystem, bool> isClass)
        {
            return formation != null && (formation.CountOfUnits == 0 || !isClass(formation.QuerySystem));
        }

        private string CommanderCulture()
        {
            var commander = Team.GeneralAgent ?? Team.Leader;
            var culture = commander?.Character?.Culture?.StringId;
            if (!string.IsNullOrEmpty(culture)) return culture;

            // No commander on the field: the culture most of the soldiers share (ties: ordinal order).
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var agent in Team.ActiveAgents)
            {
                var id = agent != null && agent.IsHuman ? agent.Character?.Culture?.StringId : null;
                if (string.IsNullOrEmpty(id)) continue;
                counts.TryGetValue(id, out var n);
                counts[id] = n + 1;
            }

            string best = null;
            var bestCount = 0;
            foreach (var pair in counts)
            {
                if (pair.Value > bestCount || (pair.Value == bestCount && string.CompareOrdinal(pair.Key, best) < 0))
                {
                    best = pair.Key;
                    bestCount = pair.Value;
                }
            }

            return best;
        }

        private double[] Composition()
        {
            var counts = new double[ArmyTemplates.RoleCount];
            foreach (var agent in Team.ActiveAgents)
            {
                if (agent == null || !agent.IsHuman) continue;
                RangedKind(agent, out var bow, out var crossbow);
                counts[(int)TacticSelector.RoleOf(agent.HasMount, bow, crossbow)]++;
            }

            return counts;
        }

        private static void RangedKind(Agent agent, out bool bow, out bool crossbow)
        {
            bow = false;
            crossbow = false;
            var equipment = agent.Equipment;
            if (equipment == null) return;
            for (var slot = EquipmentIndex.Weapon0; slot <= EquipmentIndex.Weapon3; slot++)
            {
                var weapon = equipment[slot];
                if (weapon.IsEmpty || weapon.Item == null) continue;
                switch (weapon.Item.ItemType)
                {
                    case ItemObject.ItemTypeEnum.Bow:
                    case ItemObject.ItemTypeEnum.Sling:
                        bow = true;
                        break;
                    case ItemObject.ItemTypeEnum.Crossbow:
                    case ItemObject.ItemTypeEnum.Musket:
                    case ItemObject.ItemTypeEnum.Pistol:
                        crossbow = true;
                        break;
                }
            }
        }

        private void Announce()
        {
            if (_announced || _template == null) return;
            _announced = true;
            if (!Settings.On(K.TacticsAnnounce) || !NetworkRole.HasLocalPlayer) return;
            var who = Team.IsPlayerTeam ? "Your army" : Team.IsPlayerAlly ? "An allied army" : "The enemy";
            InformationManager.DisplayMessage(new InformationMessage(
                who + " fights as " + _template.Name + ": " + _template.Tactics,
                Team.IsPlayerEnemy ? Colors.Red : Colors.Cyan));
        }

        private static void LogError(Exception ex, string where)
        {
            if (_errorsLogged++ < 5) Log.Error(TacticsFeature.FeatureId, ex, where);
        }
    }
}
