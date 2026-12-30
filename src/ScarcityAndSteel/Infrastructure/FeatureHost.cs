using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>Discovers features and Harmony patch classes and dispatches lifecycle hooks safely.</summary>
    public static class FeatureHost
    {
        public const string HarmonyId = "mod.scarcityandsteel";

        private static readonly List<Feature> FeatureList = new List<Feature>();
        private static readonly List<string> PatchResults = new List<string>();
        private static readonly List<Type> WaitingPatches = new List<Type>();
        private static readonly List<Type> MissionPatches = new List<Type>();

        public static Harmony Harmony { get; private set; }

        public static IReadOnlyList<Feature> Features => FeatureList;

        public static int PatchClassesApplied { get; private set; }

        public static int PatchClassesFailed { get; private set; }

        public static IReadOnlyList<string> PatchFailures => PatchResults;

        public static void Load()
        {
            var types = LoadableTypes(typeof(FeatureHost).Assembly);
            if (DevFlags.Vanilla)
            {
                // Autotest baseline (DECISIONS PF1): only the harness and the performance diagnostics load.
                types = types.Where(KeptInVanilla).ToList();
                Log.Warn("Autotest baseline (/sns_autotest_vanilla): every feature and patch of the mod is off except the test harness and the performance diagnostics.");
            }

            foreach (var type in types.Where(t => !t.IsAbstract && typeof(Feature).IsAssignableFrom(t)))
            {
                try
                {
                    if (type.GetConstructor(Type.EmptyTypes) == null) continue;
                    FeatureList.Add((Feature)Activator.CreateInstance(type));
                }
                catch (Exception ex)
                {
                    Log.Error(type.Name, ex, "creating feature");
                }
            }

            FeatureList.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Id, b.Id));
            Log.Info("Features: " + string.Join(", ", FeatureList.Select(f => f.Id)));

            Harmony = new Harmony(HarmonyId);
            foreach (var type in types.Where(IsPatchClass).OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                if (PatchesAgent(type)) WaitingPatches.Add(type);
                else if (PatchesFormationBehavior(type)) MissionPatches.Add(type);
                else Apply(type);
            }

            Log.Info("Harmony " + typeof(Harmony).Assembly.GetName().Version + " (" + typeof(Harmony).Assembly.Location +
                     "): " + PatchClassesApplied + " patch classes applied, " + PatchClassesFailed + " failed" +
                     (WaitingPatches.Count > 0 ? ", " + WaitingPatches.Count + " to come at game start" : "") +
                     (MissionPatches.Count > 0 ? ", " + MissionPatches.Count + " with the first battle or scene." : "."));

            ForEach("OnLoad", f => f.OnLoad(Harmony));
        }

        /// <summary>
        /// The patches on the game's Agent class, which wait for the first game to start (DECISIONS CO48). Patching Agent makes
        /// .NET run its static constructor, and that looks up the number of every animation the game's code knows by name. At
        /// module load the engine has no animations yet: every number becomes -1 for good, and characters lie flat in the
        /// party and inventory screens (1.12.1).
        /// </summary>
        public static void ApplyWaitingPatches()
        {
            if (WaitingPatches.Count == 0) return;
            foreach (var type in WaitingPatches) Apply(type);
            Log.Info("Harmony: " + WaitingPatches.Count + " patch class(es) on Agent applied at game start; " + PatchClassesApplied +
                     " applied in all, " + PatchClassesFailed + " failed.");
            WaitingPatches.Clear();
            if (ActionIndexCache.act_inventory_idle_start.Index < 0)
                Log.Warn("The game's animations were looked up before they were loaded: characters will lie flat in the party and inventory screens.");
        }

        /// <summary>
        /// The patches on the behaviours of formations, which wait for the first mission (DECISIONS AT39). Patching a method that
        /// gives a movement order makes .NET run the static constructor of MovementOrder, and that asks the current mission for
        /// the time. Without a mission it fails for good, and the first battle ends in a crash.
        /// </summary>
        public static void ApplyMissionPatches()
        {
            if (MissionPatches.Count == 0 || Mission.Current == null) return;
            foreach (var type in MissionPatches) Apply(type);
            Log.Info("Harmony: " + MissionPatches.Count + " patch class(es) on formations' behaviours applied with the first mission; " + PatchClassesApplied +
                     " applied in all, " + PatchClassesFailed + " failed.");
            MissionPatches.Clear();
        }

        public static void ForEach(string hook, Action<Feature> action)
        {
            for (var i = 0; i < FeatureList.Count; i++)
            {
                var feature = FeatureList[i];
                try
                {
                    action(feature);
                }
                catch (Exception ex)
                {
                    Log.Error(feature.Id, ex, hook);
                }
            }
        }

        /// <summary>
        /// Every feature's <see cref="Feature.OnApplicationTick"/>, each in its own try/catch as in <see cref="ForEach"/>, without
        /// the closure a lambda would allocate every frame (DECISIONS PF4).
        /// </summary>
        public static void TickAll(float dt)
        {
            for (var i = 0; i < FeatureList.Count; i++)
            {
                var feature = FeatureList[i];
                try
                {
                    feature.OnApplicationTick(dt);
                }
                catch (Exception ex)
                {
                    Log.Error(feature.Id, ex, "OnApplicationTick");
                }
            }
        }

        private static void Apply(Type type)
        {
            try
            {
                Harmony.CreateClassProcessor(type).Patch();
                PatchClassesApplied++;
            }
            catch (Exception ex)
            {
                PatchClassesFailed++;
                PatchResults.Add(type.FullName + ": " + ex.Message);
                Log.Error("harmony", ex, "patch class " + type.FullName);
            }
        }

        private static bool PatchesAgent(Type type) => HarmonyMethodExtensions.GetFromType(type).Any(m => m.declaringType == typeof(Agent));

        private static bool PatchesFormationBehavior(Type type)
            => HarmonyMethodExtensions.GetFromType(type).Any(m => m.declaringType != null && typeof(BehaviorComponent).IsAssignableFrom(m.declaringType));

        private static bool KeptInVanilla(Type type)
        {
            var ns = type.Namespace ?? string.Empty;
            return ns.StartsWith("ScarcityAndSteel.Features.DevAutotest", StringComparison.Ordinal) ||
                   ns.StartsWith("ScarcityAndSteel.Features.Diagnostics", StringComparison.Ordinal);
        }

        private static bool IsPatchClass(Type type)
        {
            try
            {
                return type.IsClass && !type.ContainsGenericParameters && type.IsDefined(typeof(HarmonyPatch), false);
            }
            catch
            {
                return false;
            }
        }

        private static List<Type> LoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes().ToList();
            }
            catch (ReflectionTypeLoadException ex)
            {
                foreach (var le in ex.LoaderExceptions.Where(e => e != null).Take(5))
                    Log.Warn("Type load problem: " + le.Message);
                return ex.Types.Where(t => t != null).ToList();
            }
        }
    }
}
