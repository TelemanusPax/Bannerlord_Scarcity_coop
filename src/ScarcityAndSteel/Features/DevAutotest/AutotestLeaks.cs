using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_leaks (single-player): after the days the campaign is left for the main menu, as a player does, and
    /// nothing of it may stay in the mod's memory (DECISIONS PF5). Every static field of the mod's assemblies is followed
    /// through the mod's own objects, collections and delegates; one that still leads to the campaign, one of its objects or
    /// a battle is an error, which fails the run. The log also has the memory in the menu before and after the campaign.
    /// </summary>
    internal static class AutotestLeaks
    {
        internal static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_leaks");

        private const string Feature = "dev.autotest";
        private const int MostElements = 5000;
        private const int MostObjects = 200000;

        private static string _menuBefore;
        private static WeakReference _campaign;

        private sealed class ByReference : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object x, object y) => ReferenceEquals(x, y);

            int IEqualityComparer<object>.GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }

        /// <summary>In the main menu, before a campaign.</summary>
        internal static void AtMenu()
        {
            if (Requested) _menuBefore = Memory();
        }

        internal static void Leave()
        {
            _campaign = new WeakReference(Campaign.Current);
            Log.Info("[autotest] leak check: leaving the campaign for the main menu. Memory in the menu before it: " + _menuBefore + "; now: " + Memory() + ".");
            MBGameManager.EndGame();
        }

        /// <summary>Back in the main menu.</summary>
        internal static void Check()
        {
            var after = Memory();
            var found = new List<string>();
            var fields = 0;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies().Where(IsOurs))
            {
                foreach (var type in Types(assembly).Where(t => !t.ContainsGenericParameters))
                {
                    foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (field.IsLiteral || field.FieldType.IsPrimitive || field.FieldType == typeof(string)) continue;
                        fields++;
                        var path = Follow(field);
                        if (path != null) found.Add(path);
                    }
                }
            }

            Log.Info("[autotest] leak check: back in the main menu, memory " + after + "; the campaign itself is " +
                     (_campaign.IsAlive ? "still in memory (held by the game, Coop or a field below)" : "gone") + "; " + fields + " static fields of the mod looked through.");
            if (found.Count == 0) Log.Info("[autotest] leak check: nothing of the mod holds on to the campaign. As it should be.");
            else Log.Error(Feature, "leak check: " + found.Count + " field(s) of the mod still hold a part of the campaign: " + string.Join("; ", found));
        }

        private static string Follow(FieldInfo field)
        {
            object start;
            try
            {
                start = field.GetValue(null);
            }
            catch (Exception)
            {
                return null; // a type that can't be set up outside a battle holds nothing
            }

            var name = field.DeclaringType?.FullName + "." + field.Name;
            var seen = new HashSet<object>(new ByReference());
            var open = new Queue<KeyValuePair<object, string>>();
            open.Enqueue(new KeyValuePair<object, string>(start, name));
            while (open.Count > 0 && seen.Count < MostObjects)
            {
                var item = open.Dequeue();
                var value = item.Key;
                if (value == null || value is string || value is Type || value is MemberInfo || value is WeakReference || value.GetType().IsPrimitive || value.GetType().IsEnum) continue;
                if (!value.GetType().IsValueType && !seen.Add(value)) continue;
                if (IsOfTheGame(value)) return item.Value + " -> " + value.GetType().Name;
                foreach (var next in Next(value, item.Value)) open.Enqueue(next);
            }

            return null;
        }

        /// <summary>
        /// A part of the campaign or a battle. Not a SkillEffect: it is a definition (a text, a skill, a number) with no way
        /// into the campaign, and RTS Camera keeps its two until the next campaign replaces them.
        /// </summary>
        private static bool IsOfTheGame(object value)
            => value is Campaign || value is CampaignBehaviorBase || value is MBObjectBase && !(value is SkillEffect) || value is IFaction || value is Mission || value is Agent || value is Team ||
               value is Formation || value is MissionBehavior;

        private static IEnumerable<KeyValuePair<object, string>> Next(object value, string path)
        {
            var type = value.GetType();
            if (value is Delegate call)
            {
                foreach (var part in call.GetInvocationList())
                    if (part.Target != null) yield return new KeyValuePair<object, string>(part.Target, path + " (delegate)");
                yield break;
            }

            if (type.IsArray && type.GetElementType()?.IsPrimitive == true) yield break;
            if (value is IEnumerable list && !IsOurs(type.Assembly))
            {
                var elements = new List<object>();
                try
                {
                    foreach (var element in list)
                    {
                        if (elements.Count >= MostElements) break;
                        elements.Add(element);
                    }
                }
                catch (Exception)
                {
                    // changed by another thread meanwhile; what was read is enough
                }

                foreach (var element in elements) yield return new KeyValuePair<object, string>(element, path + "[]");
                yield break;
            }

            var pair = type.IsGenericType && (type.Namespace == "System" || type.Namespace == "System.Collections.Generic") && type.IsValueType || type.FullName?.StartsWith("System.Tuple", StringComparison.Ordinal) == true;
            if (!pair && !IsOurs(type.Assembly)) yield break;
            for (var level = type; level != null && level != typeof(object) && level != typeof(ValueType); level = level.BaseType)
            {
                foreach (var field in level.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.FieldType.IsPrimitive || field.FieldType == typeof(string) || field.FieldType.IsPointer) continue;
                    yield return new KeyValuePair<object, string>(field.GetValue(value), path + "." + field.Name);
                }
            }
        }

        private static bool IsOurs(Assembly assembly) => assembly?.GetName().Name.StartsWith("ScarcityAndSteel", StringComparison.Ordinal) == true;

        private static IEnumerable<Type> Types(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                return ex.Types.Where(t => t != null);
            }
        }

        private static string Memory()
        {
            for (var i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            using (var process = Process.GetCurrentProcess())
                return GC.GetTotalMemory(true) / (1 << 20) + " MB in .NET, " + process.PrivateMemorySize64 / (1 << 20) + " MB in all";
        }
    }
}
