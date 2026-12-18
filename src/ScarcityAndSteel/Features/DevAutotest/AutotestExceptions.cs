using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Security;
using ScarcityAndSteel.Infrastructure;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Test runs only: a crash ends the process before anything can be logged, so exceptions are written down as they are
    /// thrown, before anyone catches them. Each place (type and stack) once, at most <see cref="MaxLogged"/> per run; an
    /// exception that nothing catches is logged as an error. The handlers also take the exceptions .NET gives only to code
    /// that asks for them (a fault in the engine's own memory, AccessViolationException): such a fault ends the game
    /// without a word in any log, and the stack at the fault is the only trace of where it came from.
    /// </summary>
    internal static class AutotestExceptions
    {
        private const int MaxLogged = 60;
        private const int MaxLength = 900;
        private const int MaxFaultLength = 6000;

        /// <summary>Thrown and handled at every start: Coop's optional log service, and serializers .NET builds itself.</summary>
        private static readonly string[] Expected = { "Serilog.Sinks.Seq", ".XmlSerializers", "System.Net." };

        private static readonly HashSet<string> Seen = new HashSet<string>(StringComparer.Ordinal);
        private static bool _watching;
        [ThreadStatic] private static bool _inside;

        internal static void Watch()
        {
            if (_watching) return;
            _watching = true;
            AppDomain.CurrentDomain.FirstChanceException += OnThrown;
            AppDomain.CurrentDomain.UnhandledException += OnUncaught;
        }

        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        private static void OnThrown(object sender, FirstChanceExceptionEventArgs args) => Note(args.Exception);

        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        private static void OnUncaught(object sender, UnhandledExceptionEventArgs args) => Log.Error("dev.autotest", "nothing caught: " + args.ExceptionObject);

        private static void Note(Exception exception)
        {
            if (_inside || exception == null) return;
            _inside = true;
            try
            {
                var fault = exception is AccessViolationException;
                var stack = exception.GetType().FullName + ": " + exception.Message + " at " + new StackTrace(2, false).ToString().Replace("\r\n", " < ");
                foreach (var known in Expected)
                    if (!fault && stack.IndexOf(known, StringComparison.Ordinal) >= 0) return;
                var most = fault ? MaxFaultLength : MaxLength;
                if (stack.Length > most) stack = stack.Substring(0, most) + "...";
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
