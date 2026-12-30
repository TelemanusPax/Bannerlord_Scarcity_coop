using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Tactics;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Tactics
{
    /// <summary>
    /// AI horse archers use their mobility (tactics.horse_archers.*, DECISIONS AT38). In the game their two behaviours ride in
    /// to 20 metres of dense foot, charge a lone formation outright and turn back from cavalry when it is on them. While they
    /// have arrows, both now follow <see cref="HorseArcherRules"/>. Field battles, every machine for the formations it steers.
    /// </summary>
    public sealed class HorseArcherFeature : Feature
    {
        internal const string FeatureId = "tactics.horse_archers";

        public override string Id => FeatureId;

        public override string ToggleKey => K.TacticsHorseArchers;

        public override string Describe() => "horse archers keep their distance: " + (Enabled ? "on" : "off") + ", orders to circle " + HorseArcherOrders.Circles + ", to withdraw " + HorseArcherOrders.Withdrawals;

        public override void OnMissionBehaviorInitialize(Mission mission) => HorseArcherOrders.Clear();

        public override void OnGameEnd(TaleWorlds.Core.Game game) => HorseArcherOrders.Clear();
    }

    [HarmonyPatch(typeof(BehaviorHorseArcherSkirmish), "CalculateCurrentOrder")]
    internal static class HorseArcherSkirmishPatch
    {
        private static void Postfix(BehaviorHorseArcherSkirmish __instance) => HorseArcherOrders.Correct(__instance);
    }

    [HarmonyPatch(typeof(BehaviorMountedSkirmish), "CalculateCurrentOrder")]
    internal static class MountedSkirmishPatch
    {
        private static void Postfix(BehaviorMountedSkirmish __instance) => HorseArcherOrders.Correct(__instance);
    }

    internal static class HorseArcherOrders
    {
        private sealed class State
        {
            public bool Withdrawing;
            public int Turn = 1;
            public bool HasArrows = true;
            public float NextCount;
            public bool ChargeOff;
        }

        /// <summary>A formation that may gallop until then.</summary>
        private sealed class Gallop
        {
            public Formation Formation;
            public float Until;
        }

        /// <summary>An order holds this long for the riders' speed; the game thinks about each formation about twice a second.</summary>
        private const float GallopSeconds = 2.5f;

        /// <summary>Read by the game's worker threads; replaced as a whole when a formation joins it.</summary>
        private static volatile Gallop[] _gallops = new Gallop[0];

        /// <summary>Below this share of riders with arrows left the formation fights as the game decides.</summary>
        private const double LeastWithArrows = 0.3;

        /// <summary>Own foot further off than this is no shelter.</summary>
        private const float ShelterDistance = 300f;

        private static readonly ConditionalWeakTable<Formation, State> States = new ConditionalWeakTable<Formation, State>();
        [ThreadStatic] private static List<HorseArcherRules.Foe> _foes;
        private static readonly Action<BehaviorComponent, MovementOrder> SetOrder =
            AccessTools.MethodDelegate<Action<BehaviorComponent, MovementOrder>>(AccessTools.PropertySetter(typeof(BehaviorComponent), "CurrentOrder"));

        private static bool _errorLogged;

        internal static int Circles;
        internal static int Withdrawals;

        internal static void Correct(BehaviorComponent behavior)
        {
            try
            {
                var formation = behavior.Formation;
                var mission = Mission.Current;
                if (formation?.Team == null || mission == null || formation.CountOfUnits == 0 || !Settings.On(K.TacticsHorseArchers)) return;
                if (mission.MissionTeamAIType != Mission.MissionTeamAITypeEnum.FieldBattle || !formation.QuerySystem.IsRangedCavalryFormation) return;
                var state = States.GetOrCreateValue(formation);
                if (!Shooting(formation, mission, state))
                {
                    Charge(formation, state, true);
                    return;
                }

                Charge(formation, state, false);

                var foes = _foes ?? (_foes = new List<HorseArcherRules.Foe>(16));
                foes.Clear();
                foreach (var team in mission.Teams)
                {
                    if (!team.IsEnemyOf(formation.Team)) continue;
                    foreach (var other in team.FormationsIncludingSpecialAndEmpty)
                        if (other.CountOfUnits >= 5) foes.Add(Foe(other));
                }

                if (foes.Count == 0) return;
                var at = formation.CachedAveragePosition;
                var radius = Math.Min(30f, Math.Max(formation.Width, formation.Depth) * 0.5f);
                var shelter = Shelter(formation, at);
                var order = HorseArcherRules.Decide(at.x, at.y, radius, foes,
                    HorseArcherRules.Distance(Settings.Double(K.TacticsHorseArchersDistance), formation.QuerySystem.MissileRangeAdjusted, radius), Settings.Double(K.TacticsHorseArchersCavalryDistance),
                    state.Withdrawing, state.Turn, shelter != null, shelter?.CachedAveragePosition.x ?? 0, shelter?.CachedAveragePosition.y ?? 0,
                    (x, y) => mission.IsPositionInsideBoundaries(new Vec2((float)x, (float)y)));
                if (order.Move == HorseArcherRules.Move.None) return;
                state.Withdrawing = order.Move == HorseArcherRules.Move.Withdraw;
                state.Turn = order.Turn;
                var place = formation.CachedMedianPosition;
                place.SetVec2(new Vec2((float)order.X, (float)order.Y));
                SetOrder(behavior, MovementOrder.MovementOrderMove(place));
                LetGallop(formation, mission.CurrentTime + GallopSeconds);
                if (state.Withdrawing) Withdrawals++;
                else Circles++;
            }
            catch (Exception ex)
            {
                if (_errorLogged) return;
                _errorLogged = true;
                Log.Error(HorseArcherFeature.FeatureId, ex, "where horse archers ride (further errors suppressed)");
            }
        }

        internal static void Clear() => _gallops = new Gallop[0];

        private static void LetGallop(Formation formation, float until)
        {
            var gallops = _gallops;
            foreach (var each in gallops)
            {
                if (each.Formation != formation) continue;
                each.Until = until;
                return;
            }

            var more = new Gallop[gallops.Length + 1];
            gallops.CopyTo(more, 0);
            more[gallops.Length] = new Gallop { Formation = formation, Until = until };
            _gallops = more;
        }

        /// <summary>
        /// Whether a rider may go as fast as his horse can (any thread; reads only). The game holds a formation that moves to a
        /// place to a trot of about 5 m/s, and cavalry that charges does twice that.
        /// </summary>
        internal static bool Gallops(Agent agent)
        {
            var gallops = _gallops;
            if (gallops.Length == 0 || !agent.HasMount) return false;
            var formation = agent.Formation;
            foreach (var each in gallops)
                if (each.Formation == formation) return Mission.Current != null && Mission.Current.CurrentTime < each.Until;
            return false;
        }

        /// <summary>The game's plain charge competes with the behaviours that shoot; it waits until the arrows are gone.</summary>
        private static void Charge(Formation formation, State state, bool on)
        {
            if (on && !state.ChargeOff) return;
            var charge = formation.AI?.GetBehavior<BehaviorCharge>();
            if (charge == null) return;
            charge.WeightFactor = on ? 1f : 0f;
            state.ChargeOff = !on;
        }

        private static HorseArcherRules.Foe Foe(Formation other)
        {
            var at = other.CachedAveragePosition;
            var velocity = other.CachedCurrentVelocity;
            return new HorseArcherRules.Foe
            {
                X = at.x,
                Y = at.y,
                VelocityX = velocity.x,
                VelocityY = velocity.y,
                // A wide line is no circle: half its width would keep riders in front of it out of range.
                Radius = Math.Min(40f, Math.Max(other.Depth, other.Width * 0.6f) * 0.5f),
                Cavalry = other.QuerySystem.IsCavalryFormation
            };
        }

        private static Formation Shelter(Formation formation, Vec2 at)
        {
            Formation best = null;
            var least = ShelterDistance * ShelterDistance;
            foreach (var other in formation.Team.FormationsIncludingEmpty)
            {
                if (other == formation || other.CountOfUnits < 10 || !other.QuerySystem.IsInfantryFormation) continue;
                var distance = other.CachedAveragePosition.DistanceSquared(at);
                if (distance >= least) continue;
                least = distance;
                best = other;
            }

            return best;
        }

        private static bool Shooting(Formation formation, Mission mission, State state)
        {
            if (mission.CurrentTime < state.NextCount && state.NextCount - mission.CurrentTime < 10f) return state.HasArrows;
            state.NextCount = mission.CurrentTime + 3f;
            int riders = 0, shooters = 0;
            formation.ApplyActionOnEachUnit(agent =>
            {
                riders++;
                if (HasShots(agent)) shooters++;
            });
            state.HasArrows = riders > 0 && shooters >= LeastWithArrows * riders;
            return state.HasArrows;
        }

        private static bool HasShots(Agent agent)
        {
            var equipment = agent.Equipment;
            if (equipment == null) return false;
            for (var slot = EquipmentIndex.Weapon0; slot <= EquipmentIndex.Weapon3; slot++)
            {
                var weapon = equipment[slot];
                if (!weapon.IsEmpty && weapon.IsAnyAmmo() && weapon.Amount > 0) return true;
            }

            return false;
        }

        /// <summary>Whether a plan that sends horse archers into the charge should let them go on shooting.</summary>
        internal static bool KeepShooting(Formation formation)
        {
            if (formation == null || !Settings.On(K.TacticsHorseArchers) || Mission.Current == null) return false;
            return Shooting(formation, Mission.Current, States.GetOrCreateValue(formation));
        }
    }
}
