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
