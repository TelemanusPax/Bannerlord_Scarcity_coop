using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Coop;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// The window in which Tales from the Age of Men opens its story pages, by name: reading a page that TAOM made, and
    /// opening one that came from another game. TAOM's own queue shows waiting pages one after the other.
    /// </summary>
    internal static class TaomPages
    {
        private const string Page = "TAOM.Adapters.EventWindow";
        private const string Effects = "TAOM.Adapters.EventWindowEffects";
        private const string Row = "TAOM.Adapters.EventWindowEffectRow";
        private const string Windows = "TAOM.Client.Features.EventWindow.EventWindows";
        private const string Popups = "TAOM.Client.Features.Realms.Popups.RealmsPopups";
        private const string Without = "its story pages open only in single-player";

        private static MethodInfo _open;
        private static MethodInfo _isOpen;
        private static bool _searched;

        /// <summary>TAOM's method that a page is opened with (EventWindows.Enqueue), or null in a version without it.</summary>
        internal static MethodInfo OpenMethod
        {
            get
            {
                Search();
                return _open;
            }
        }

        /// <summary>One of TAOM's pages is open or waits for the one before it.</summary>
        internal static bool IsOpen
        {
            get
            {
                Search();
                return _isOpen != null && (bool)_isOpen.Invoke(null, null);
            }
        }

        private static void Search()
        {
            if (_searched) return;
            _searched = true;
            if (!GameWorld.MiddleEarth) return;
            _open = TaomMethods.Find(Windows, "Enqueue", Without) as MethodInfo;
            _isOpen = AccessTools.PropertyGetter(AccessTools.TypeByName(Windows), "IsOpen");
        }

        /// <summary>What stands on a page that TAOM made.</summary>
        internal static StoryPage Read(object window)
        {
            if (window == null) throw new ArgumentNullException(nameof(window));
            var page = new StoryPage
            {
                Category = Text(window, "Category"),
                Heading = Text(window, "Heading"),
                Text = Text(window, "Text"),
                Image = Text(window, "Image"),
                Button = Text(window, "Button"),
                Banner = Text(window, "BannerCode"),
                Lines = (Get(window, "Lines") as IEnumerable<string>)?.ToList(),
            };
            var effects = Get(window, "Effects");
            if (effects == null) return page;
            page.EffectsLast = Text(effects, "Duration");
            page.EffectsNote = Text(effects, "Note");
            page.Effects = new List<StoryPageEffect>();
            foreach (var row in Get(effects, "Rows") as IEnumerable ?? Array.Empty<object>())
            {
                page.Effects.Add(new StoryPageEffect
                {
                    Target = Text(row, "Target"),
                    Label = Text(row, "Label"),
                    Value = Text(row, "Value"),
                    Lasts = Text(row, "Duration"),
                });
            }

            return page;
        }

        /// <summary>Opens a page in TAOM's window. False when this version of TAOM has no such window.</summary>
        internal static bool Open(StoryPage page)
        {
            if (OpenMethod == null) return false;
            object effects = null;
            if (page.Effects != null)
            {
                var rows = Array.CreateInstance(AccessTools.TypeByName(Row), page.Effects.Count);
                for (var i = 0; i < page.Effects.Count; i++)
                {
                    var effect = page.Effects[i];
                    rows.SetValue(Make(Row, ("target", effect.Target), ("label", effect.Label), ("value", effect.Value), ("duration", effect.Lasts)), i);
                }

                effects = Make(Effects, ("rows", rows), ("duration", page.EffectsLast), ("note", page.EffectsNote));
            }

            OpenMethod.Invoke(null, new[]
            {
                Make(Page, ("heading", page.Heading), ("text", page.Text), ("image", page.Image), ("button", page.Button), ("bannerCode", page.Banner),
                    ("lines", page.Lines), ("category", page.Category), ("effects", effects))
            });
            return true;
        }

        /// <summary>Closes the page that is open, as its button does.</summary>
        internal static void Close() => AccessTools.Method(AccessTools.TypeByName(Popups), "Close")?.Invoke(null, null);

        /// <summary>One of TAOM's objects from its constructor with the most parameters; one it doesn't know here stays empty.</summary>
        private static object Make(string type, params (string Name, object Value)[] values)
        {
            var constructor = AccessTools.TypeByName(type).GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
            return constructor.Invoke(constructor.GetParameters().Select(p => Value(p, values)).ToArray());
        }

        private static object Value(ParameterInfo parameter, (string Name, object Value)[] values)
        {
            foreach (var (name, value) in values)
                if (string.Equals(name, parameter.Name, StringComparison.OrdinalIgnoreCase)) return value;
            return parameter.HasDefaultValue ? parameter.DefaultValue : parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null;
        }

        private static object Get(object target, string property) => AccessTools.PropertyGetter(target.GetType(), property)?.Invoke(target, null);

        private static string Text(object target, string property) => Get(target, property) as string;
    }
}
