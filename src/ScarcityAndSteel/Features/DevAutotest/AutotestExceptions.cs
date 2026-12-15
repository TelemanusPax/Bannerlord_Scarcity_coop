using System;
using System.Collections.Generic;
using System.Diagnostics;
using ScarcityAndSteel.Infrastructure;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Test runs only: a crash ends the process before anything can be logged, so exceptions are written down as they are
    /// thrown, before anyone catches them. Each place (type and stack) once, at most <see cref="MaxLogged"/> per run; an
    /// exception that nothing catches is logged as an error.
    /// </summary>
    internal static class AutotestExceptions
    {
        private const int MaxLogged = 60;
        private const int MaxLength = 900;

        /// <summary>Thrown and handled at every start: Coop's optional log service, and serializers .NET builds itself.</summary>
        private static readonly string[] Expected = { "Serilog.Sinks.Seq", ".XmlSerializers", "System.Net." };

        private static readonly HashSet<string> Seen = new HashSet<string>(StringComparer.Ordinal);
        private static bool _watching;
        [ThreadStatic] private static bool _inside;

        internal static void Watch()
        {
            if (_watching) return;
            _watching = true;
            AppDomain.CurrentDomain.FirstChanceException += (sender, args) => Note(args.Exception);
            AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
                Log.Error("dev.autotest", "nothing caught: " + args.ExceptionObject);
        }

        private static void Note(Exception exception)
        {
            if (_inside || exception == null) return;
            _inside = true;
            try
            {
                var stack = exception.GetType().FullName + ": " + exception.Message + " at " + new StackTrace(2, false).ToString().Replace("\r\n", " < ");
                foreach (var known in Expected)
                    if (stack.IndexOf(known, StringComparison.Ordinal) >= 0) return;
                if (stack.Length > MaxLength) stack = stack.Substring(0, MaxLength) + "...";
                lock (Seen)
                {
                    if (Seen.Count >= MaxLogged || !Seen.Add(stack)) return;
                }

                Log.Info("[autotest] thrown: " + stack);
            }
            catch
            {
                // the log must never make things worse
            }
            finally
            {
                _inside = false;
            }
        }
    }
}
