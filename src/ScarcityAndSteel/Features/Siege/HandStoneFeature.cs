using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.Siege
{
    /// <summary>
    /// Stones thrown by hand hurt one or two men (DECISIONS SG8, <see cref="HandStones"/>). Battle only, on the machine
    /// that works out the splash (Coop: the thrower's); nothing is saved.
    /// </summary>
    public sealed class HandStoneFeature : Feature
    {
        internal const string FeatureId = "siege.hand_stones";

        public override string Id => FeatureId;

        public override string ToggleKey => K.SiegeHandStones;

        public override void OnMissionBehaviorInitialize(Mission mission) => mission.AddMissionBehavior(new HandStoneLogic());

        public override string Describe()
            => (HandStoneSplashPatch.Installed ? "" : "splash hook NOT installed; ") + "at most " +
               Settings.Int(K.SiegeHandStonesMaxHurt).ToString(CultureInfo.InvariantCulture) + " men per stone; " +
               (HandStoneLogic.LastSummary ?? "no stones thrown yet");
    }

    /// <summary>
    /// Knows the battle's hand-thrown stones: the items the stone piles on the walls hand out, fire pots left out (the
    /// game marks them as burning). Counts the stones and logs a line per battle.
    /// </summary>
    internal sealed class HandStoneLogic : MissionLogic
    {
        internal static HandStoneLogic Current;
        internal static string LastSummary;

        private const float LookAgainSeconds = 10f;

        private HashSet<string> _stoneIds;
        private float _lookAgainAt;

        internal int Splashes;
        internal int Trimmed;
        internal int Spared;

        public override void AfterStart()
        {
            Current = this;
        }

        public override void OnRemoveBehavior()
        {
            try
            {
                if (Splashes > 0)
                {
                    var text = "Hand-thrown stones: " + Splashes + " landed among men, " + Trimmed + " of them would have hurt more than " +
                               Settings.Int(K.SiegeHandStonesMaxHurt) + "; " + Spared + " men spared";
                    LastSummary = text;
                    Log.Info(text + ".");
                }
            }
            catch (Exception ex)
            {
                Log.Error(HandStoneFeature.FeatureId, ex, "remove");
            }
            finally
            {
                if (Current == this) Current = null;
            }

            base.OnRemoveBehavior();
        }

        internal bool IsHandStone(ItemObject item)
        {
            if (item == null) return false;
            var now = Mission?.CurrentTime ?? 0f;
            if (_stoneIds == null || (_stoneIds.Count == 0 && now >= _lookAgainAt))
            {
                _stoneIds = CollectStoneIds();
                _lookAgainAt = now + LookAgainSeconds;
            }

            return _stoneIds.Contains(item.StringId);
        }

        private HashSet<string> CollectStoneIds()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var mission = Mission;
            var objects = MBObjectManager.Instance;
            if (mission == null || objects == null) return ids;
            foreach (var missionObject in mission.MissionObjects)
            {
                if (!(missionObject is StonePile pile) || string.IsNullOrEmpty(pile.GivenItemID)) continue;
                var given = objects.GetObject<ItemObject>(pile.GivenItemID);
                var weapon = given?.PrimaryWeapon;
                if (weapon != null && (weapon.WeaponFlags & WeaponFlags.Burning) == 0) ids.Add(given.StringId);
            }

            return ids;
        }
    }

    /// <summary>
    /// The game's splash damage (Mission.MissileAreaDamageCallback) first lists every man within reach of where a missile
    /// with an area effect landed (the one it hit directly, the thrower and the dead left out), then hurts each of them.
    /// This inserts <see cref="Trim"/> between the two: for a hand-thrown stone the list keeps only the men closest to
    /// where it landed, so the stone hurts at most siege.hand_stones.max_hurt men, the one hit directly included. Every
    /// other missile (catapult stones, fire pots thrown or launched) passes unchanged. Coop's own prefix on the method
    /// lets it run only on the thrower's machine; this works inside it.
    /// </summary>
    [HarmonyPatch(typeof(Mission), "MissileAreaDamageCallback")]
    internal static class HandStoneSplashPatch
    {
        private static readonly AccessTools.FieldRef<Mission, Dictionary<int, Mission.Missile>> Missiles =
            AccessTools.FieldRefAccess<Mission, Dictionary<int, Mission.Missile>>("_missilesDictionary");

        private static bool _errorLogged;

        internal static bool Installed { get; private set; }

        /// <summary>The mission's missiles in flight, by index (read by the autotest).</summary>
        internal static Dictionary<int, Mission.Missile> MissilesOf(Mission mission) => mission == null ? null : Missiles(mission);

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            var getEnumerator = AccessTools.Method(typeof(List<Agent>), nameof(List<Agent>.GetEnumerator));
            var trim = AccessTools.Method(typeof(HandStoneSplashPatch), nameof(Trim));
            var inserted = false;
            for (var i = 1; i < list.Count && !inserted; i++)
            {
                if (getEnumerator == null || !list[i].Calls(getEnumerator) || !list[i - 1].IsLdloc()) continue;
                var load = list[i - 1];
                // Trim(list, this, ref collisionData, ref blow, alreadyDamagedAgent), then the game's own load of the list.
                var call = new List<CodeInstruction>
                {
                    new CodeInstruction(load.opcode, load.operand),
                    new CodeInstruction(OpCodes.Ldarg_0),
                    new CodeInstruction(OpCodes.Ldarg_1),
                    new CodeInstruction(OpCodes.Ldarg_2),
                    new CodeInstruction(OpCodes.Ldarg_3),
                    new CodeInstruction(OpCodes.Call, trim)
                };
                call[0].labels.AddRange(load.labels);
                load.labels.Clear();
                call[0].blocks.AddRange(load.blocks);
                load.blocks.Clear();
                list.InsertRange(i - 1, call);
                inserted = true;
            }

            Installed = inserted;
            if (!inserted)
                Log.Warn("[" + HandStoneFeature.FeatureId + "] the game's splash damage no longer lists its victims first; " +
                         "hand-thrown stones hurt everyone in reach as in the base game.");
            return list;
        }

        /// <summary>Called by the game's splash damage with its list of men in reach, before it hurts them.</summary>
        internal static void Trim(List<Agent> victims, Mission mission, ref AttackCollisionData collision, ref Blow blow, Agent alreadyDamaged)
        {
            try
            {
                if (victims == null || victims.Count == 0 || mission == null || !collision.IsMissile) return;
                var logic = HandStoneLogic.Current;
                if (logic == null || logic.Mission != mission || !Settings.On(K.SiegeHandStones)) return;
                var missiles = Missiles(mission);
                if (missiles == null || !missiles.TryGetValue(collision.AffectorWeaponSlotOrMissileIndex, out var missile) || missile == null) return;
                if (!logic.IsHandStone(missile.Weapon.Item)) return;

                logic.Splashes++;
                var keep = HandStones.SplashVictims(Settings.Int(K.SiegeHandStonesMaxHurt), alreadyDamaged != null);
                var centre = blow.GlobalPosition;
                var removed = HandStones.KeepClosest(victims, agent => DistanceSquared(agent, centre), keep);
                if (removed <= 0) return;
                logic.Trimmed++;
                logic.Spared += removed;
            }
            catch (Exception ex)
            {
                if (_errorLogged) return;
                _errorLogged = true;
                Log.Error(HandStoneFeature.FeatureId, ex, "splash");
            }
        }

        /// <summary>From where the stone landed to the man's middle (feet plus about a metre).</summary>
        private static float DistanceSquared(Agent agent, Vec3 centre)
        {
            if (agent == null) return float.MaxValue;
            var position = agent.Position;
            position.z += 1f;
            return position.DistanceSquared(centre);
        }
    }
}
