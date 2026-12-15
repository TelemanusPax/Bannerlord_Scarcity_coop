using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>Discovers features and Harmony patch classes and dispatches lifecycle hooks safely.</summary>
    public static class FeatureHost
    {
        public const string HarmonyId = "mod.scarcityandsteel";

        private static readonly List<Feature> FeatureList = new List<Feature>();
        private static readonly List<string> PatchResults = new List<string>();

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

            Log.Info("Harmony " + typeof(Harmony).Assembly.GetName().Version + " (" + typeof(Harmony).Assembly.Location +
                     "): " + PatchClassesApplied + " patch classes applied, " + PatchClassesFailed + " failed.");

            ForEach("OnLoad", f => f.OnLoad(Harmony));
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
