using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;
using ScarcityAndSteel.Core.Diagnostics;
using ScarcityAndSteel.Infrastructure;
using ScarcityAndSteel.Rts;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Diagnostics
{
    /// <summary>
    /// The battle performance profile (setting general.perf_profile, DECISIONS PF1): while a battle runs, every part of
    /// the mod the game calls is timed. That is every method of the mod that overrides a game method (mission logics,
    /// game models, agent components, campaign behaviours) or a <see cref="Feature"/> hook, and every patch body the mod's
    /// Harmony instance applied. The built-in RTS camera and command system (1.7.4) count as the mod: when they run, their
    /// mission logics, views, agent components and patches are timed too, under the areas RtsCamera, RtsCommand,
    /// RtsLibrary and RtsAgent. The game's own model code that the mod's decorators call is timed too, so it can be
    /// subtracted. The timers are Harmony patches of their own (a prefix and a finalizer that only read the clock, no
    /// skipping), applied when a profiled battle starts and removed when it ends. A patch body the JIT inlined into its
    /// game method can't be timed and is missed (they are tiny).
    /// </summary>
    internal static class PerfProfiler
    {
        public const string HarmonyId = "mod.scarcityandsteel.profiler";
        private static readonly double MsPerTick = 1000.0 / Stopwatch.Frequency;
        private static readonly Dictionary<MethodBase, Slot> Slots = new Dictionary<MethodBase, Slot>(new MethodKey());
        private static Harmony _harmony;
        private static bool _started;
        private static bool _failureLogged;

        [ThreadStatic] private static long[] _childTicks;
        [ThreadStatic] private static int _depth;

        /// <summary>Set by the battle's performance logic each frame: only battle frames at normal speed count.</summary>
        public static volatile bool Measuring;

        public static void Start()
        {
            if (_started)
            {
                ResetCounters();
                return;
            }

            _started = true;
            var watch = Stopwatch.StartNew();
            var failed = 0;
            try
            {
                _harmony = _harmony ?? new Harmony(HarmonyId);
                var begin = new HarmonyMethod(AccessTools.Method(typeof(PerfProfiler), nameof(Begin))) { priority = Priority.First };
                var end = new HarmonyMethod(AccessTools.Method(typeof(PerfProfiler), nameof(End))) { priority = Priority.Last };
                foreach (var target in Targets())
                {
                    if (Slots.ContainsKey(target.Method)) continue;
                    try
                    {
                        Slots[target.Method] = target;
                        _harmony.Patch(target.Method, prefix: begin, finalizer: end);
                    }
                    catch (Exception ex)
                    {
                        Slots.Remove(target.Method);
                        failed++;
                        if (!_failureLogged)
                        {
                            _failureLogged = true;
                            Log.Warn("[perf] profiler could not time " + target.Area + "/" + target.Name + ": " + ex.Message);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("general.perf", ex, "starting the profiler");
            }

            Log.Info("[perf] profiler on: " + Slots.Values.Count(s => s.IsMod) + " methods of the mod and " + Slots.Values.Count(s => !s.IsMod) +
                     " game model methods they call are timed (" + failed + " could not be) - set up in " + watch.ElapsedMilliseconds + " ms.");
        }

        public static void Stop()
        {
            Measuring = false;
            if (!_started) return;
            _started = false;
            try
            {
                _harmony?.UnpatchAll(HarmonyId);
            }
            catch (Exception ex)
            {
                Log.Error("general.perf", ex, "removing the profiler's timers");
            }

            Slots.Clear();
        }

        public static List<ProfileEntry> Snapshot() =>
            Slots.Values.Where(s => s.Calls > 0)
                .Select(s => new ProfileEntry(s.Area, s.Name, s.Calls, s.Ticks * MsPerTick, s.OwnTicks * MsPerTick, s.IsMod))
                .ToList();

        public static void ResetCounters()
        {
            foreach (var slot in Slots.Values) slot.Calls = slot.Ticks = slot.OwnTicks = 0;
        }

        private static void Begin(out long __state)
        {
            var child = _childTicks ?? (_childTicks = new long[64]);
            if (_depth < child.Length) child[_depth] = 0;
            _depth++;
            __state = Stopwatch.GetTimestamp();
        }

        private static void End(long __state, MethodBase __originalMethod)
        {
            var elapsed = Stopwatch.GetTimestamp() - __state;
            var depth = --_depth;
            if (depth < 0)
            {
                _depth = 0;
                return;
            }

            var child = _childTicks;
            var inner = child != null && depth < child.Length ? child[depth] : 0;
            if (depth > 0 && child != null && depth - 1 < child.Length) child[depth - 1] += elapsed;
            if (!Measuring || __originalMethod == null || !Slots.TryGetValue(__originalMethod, out var slot)) return;
            Interlocked.Increment(ref slot.Calls);
            Interlocked.Add(ref slot.Ticks, elapsed);
            Interlocked.Add(ref slot.OwnTicks, elapsed - inner);
        }

        // ------------------------------------------------------------------ what is timed

        private static IEnumerable<Slot> Targets()
        {
            var assemblies = new List<Assembly> { typeof(PerfProfiler).Assembly };
            if (RtsHost.Started) assemblies.AddRange(AppDomain.CurrentDomain.GetAssemblies().Where(IsRtsAssembly));
            var gameModelBases = new HashSet<MethodInfo>();
            foreach (var type in assemblies.SelectMany(SafeTypes))
            {
                if (!Profiled(type)) continue;
                foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!Timeable(method) || !method.IsVirtual) continue;
                    var baseDefinition = method.GetBaseDefinition();
                    if (baseDefinition == null || baseDefinition.DeclaringType == type) continue;
                    if (baseDefinition.DeclaringType == typeof(Feature))
                    {
                        if (method.Name == nameof(Feature.OnApplicationTick) || method.Name == nameof(Feature.OnMissionBehaviorInitialize))
                            yield return new Slot(method, true);
                        continue;
                    }

                    if (!IsGameAssembly(baseDefinition.DeclaringType?.Assembly)) continue;
                    yield return new Slot(method, true);
                    if (typeof(GameModel).IsAssignableFrom(type)) gameModelBases.Add(baseDefinition);
                }
            }

            foreach (var original in SafePatchedMethods())
            {
                Patches info;
                try
                {
                    info = Harmony.GetPatchInfo(original);
                }
                catch
                {
                    continue;
                }

                if (info == null) continue;
                foreach (var patch in info.Prefixes.Concat(info.Postfixes).Concat(info.Finalizers))
                {
                    if (patch.PatchMethod == null) continue;
                    var type = patch.PatchMethod.DeclaringType;
                    if (patch.owner != FeatureHost.HarmonyId && !(RtsHost.Started && IsRtsAssembly(type?.Assembly))) continue;
                    if (type == null || !Profiled(type) || !Timeable(patch.PatchMethod)) continue;
                    yield return new Slot(patch.PatchMethod, true);
                }
            }

            // The game's own implementations of the models the mod decorates: a decorator's time includes the base model
            // it calls, which is the game's cost, not the mod's.
            if (gameModelBases.Count == 0) yield break;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies().Where(a => IsGameAssembly(a)))
            {
                foreach (var type in SafeTypes(assembly))
                {
                    if (type.IsAbstract || type.ContainsGenericParameters || !typeof(GameModel).IsAssignableFrom(type)) continue;
                    foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (!Timeable(method) || !method.IsVirtual) continue;
                        var baseDefinition = method.GetBaseDefinition();
                        if (baseDefinition != null && gameModelBases.Contains(baseDefinition)) yield return new Slot(method, false);
                    }
                }
            }
        }

        private static bool Profiled(Type type)
        {
            if (type.IsDefined(typeof(CompilerGeneratedAttribute), false) || type.Name.IndexOf('<') >= 0) return false;
            var ns = type.Namespace ?? string.Empty;
            if (ns.StartsWith("ScarcityAndSteel.Features.Diagnostics", StringComparison.Ordinal) ||
                ns.StartsWith("ScarcityAndSteel.Features.DevAutotest", StringComparison.Ordinal)) return false;
            // The module class dispatches the features' hooks (each of which is timed itself); view models are interface.
            return !typeof(MBSubModuleBase).IsAssignableFrom(type) && !typeof(ViewModel).IsAssignableFrom(type);
        }

        private static bool Timeable(MethodInfo method)
        {
            if (method.IsAbstract || method.IsSpecialName || method.ContainsGenericParameters || method.GetMethodBody() == null) return false;
            switch (method.Name)
            {
                case "ToString":
                case "Equals":
                case "GetHashCode":
                case "Finalize":
                    return false;
            }

            return true;
        }

        private static bool IsGameAssembly(Assembly assembly)
        {
            var name = assembly?.GetName().Name;
            return name != null && (name.StartsWith("TaleWorlds.", StringComparison.Ordinal) || name.StartsWith("SandBox", StringComparison.Ordinal) ||
                                    name.StartsWith("StoryMode", StringComparison.Ordinal) || name.StartsWith("NavalDLC", StringComparison.Ordinal));
        }

        /// <summary>The built-in RTS camera and command system's assemblies (ScarcityAndSteel.RtsCamera and the others).</summary>
        private static bool IsRtsAssembly(Assembly assembly)
        {
            var name = assembly?.GetName().Name;
            return name != null && name.StartsWith(RtsAssemblyPrefix, StringComparison.Ordinal);
        }

        private const string RtsAssemblyPrefix = "ScarcityAndSteel.Rts";

        private static IEnumerable<Type> SafeTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                return ex.Types.Where(t => t != null);
            }
            catch
            {
                return Enumerable.Empty<Type>();
            }
        }

        private static IEnumerable<MethodBase> SafePatchedMethods()
        {
            try
            {
                return Harmony.GetAllPatchedMethods().ToList();
            }
            catch
            {
                return Enumerable.Empty<MethodBase>();
            }
        }

        private static string AreaOf(Type type, bool isMod)
        {
            if (!isMod) return "game";
            if (IsRtsAssembly(type?.Assembly)) return type.Assembly.GetName().Name.Substring("ScarcityAndSteel.".Length);
            var ns = type?.Namespace ?? string.Empty;
            const string features = "ScarcityAndSteel.Features.";
            if (ns.StartsWith(features, StringComparison.Ordinal))
            {
                var rest = ns.Substring(features.Length);
                var dot = rest.IndexOf('.');
                return dot < 0 ? rest : rest.Substring(0, dot);
            }

            var last = ns.LastIndexOf('.');
            return last < 0 ? ns : ns.Substring(last + 1);
        }

        private static string NameOf(MethodBase method)
        {
            var type = method.DeclaringType;
            var typeName = type?.Name ?? "?";
            for (var outer = type?.DeclaringType; outer != null; outer = outer.DeclaringType) typeName = outer.Name + "." + typeName;
            return typeName + "." + method.Name;
        }

        /// <summary>Methods compared by module and metadata token, whichever reflected type the MethodBase came from.</summary>
        private sealed class MethodKey : IEqualityComparer<MethodBase>
        {
            public bool Equals(MethodBase x, MethodBase y) =>
                ReferenceEquals(x, y) || (x != null && y != null && x.MetadataToken == y.MetadataToken && x.Module == y.Module);

            public int GetHashCode(MethodBase method) => method == null ? 0 : method.MetadataToken ^ method.Module.GetHashCode();
        }

        private sealed class Slot
        {
            public Slot(MethodInfo method, bool isMod)
            {
                Method = method;
                IsMod = isMod;
                Area = AreaOf(method.DeclaringType, isMod);
                Name = NameOf(method);
            }

            public readonly MethodInfo Method;
            public readonly bool IsMod;
            public readonly string Area;
            public readonly string Name;
            public long Calls;
            public long Ticks;
            public long OwnTicks;
        }
    }
}
