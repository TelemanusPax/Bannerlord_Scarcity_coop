using System;
using System.Reflection;
using HarmonyLib;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>The places in Tales from the Age of Men that the mod hooks, by name: nothing here refers to its files.</summary>
    internal static class TaomMethods
    {
        /// <param name="without">What happens in the game when the method isn't there (another TAOM version), for the log.</param>
        internal static MethodBase Find(string type, string method, string without, params Type[] parameters)
        {
            MethodBase found = null;
            try
            {
                var owner = AccessTools.TypeByName(type);
                found = owner == null ? null : parameters.Length > 0 ? AccessTools.DeclaredMethod(owner, method, parameters) : AccessTools.DeclaredMethod(owner, method);
            }
            catch (Exception ex)
            {
                Log.Error("world", ex, "looking for " + type + "." + method);
            }

            if (found == null) Missing(type, method, without);
            return found;
        }

        /// <summary>A property of one of TAOM's objects as a delegate (null, with a line in the log, when it isn't there).</summary>
        internal static Func<object, T> Property<T>(string type, string property, string without)
        {
            try
            {
                var getter = AccessTools.PropertyGetter(AccessTools.TypeByName(type), property);
                if (getter != null && getter.ReturnType == typeof(T)) return target => (T)getter.Invoke(target, null);
            }
            catch (Exception ex)
            {
                Log.Error("world", ex, "looking for " + type + "." + property);
            }

            Missing(type, property, without);
            return null;
        }

        /// <summary>
        /// A property of TAOM's model under this mod's ones in the game's chain of models; the type's default, with a line
        /// in the log, when the model or the property isn't there.
        /// </summary>
        internal static T OfModel<T>(object top, string type, string property, string without)
        {
            try
            {
                for (var model = top; model != null; model = AccessTools.PropertyGetter(model.GetType(), "BaseModel")?.Invoke(model, null))
                {
                    if (model.GetType().FullName != type) continue;
                    var getter = AccessTools.PropertyGetter(model.GetType(), property);
                    if (getter != null && getter.ReturnType == typeof(T)) return (T)getter.Invoke(model, null);
                    break;
                }
            }
            catch (Exception ex)
            {
                Log.Error("world", ex, "reading " + type + "." + property);
            }

            Missing(type, property, without);
            return default(T);
        }

        private static void Missing(string type, string member, string without)
            => Log.Warn("[world] Tales from the Age of Men's " + type.Substring(type.LastIndexOf('.') + 1) + "." + member +
                        " was not found (another version?): " + without + ".");
    }
}
