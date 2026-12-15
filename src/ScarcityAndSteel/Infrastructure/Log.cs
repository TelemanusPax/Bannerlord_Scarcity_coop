using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using ScarcityAndSteel.Core.Settings;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Thread-safe log. Writes to ScarcityAndSteel_&lt;role&gt;.log in the game's log folder
    /// (C:\ProgramData\Mount and Blade II Bannerlord\logs) or, if that isn't writable, Documents\...\Logs.
    /// Errors also go to the game's rgl log via Debug.Print and, once per feature per session, to the screen.
    /// Never throws.
    /// </summary>
    public static class Log
    {
        private static readonly object Gate = new object();
        private static readonly ConcurrentQueue<string> ScreenQueue = new ConcurrentQueue<string>();
        private static readonly HashSet<string> ReportedFeatures = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Repeat> Repeats = new Dictionary<string, Repeat>(StringComparer.Ordinal);
        private static string _path;

        /// <summary>
        /// The same error (feature, place and exception type) is written out in full this many times a session; after that
        /// it is only counted, with a line every <see cref="RepeatSummarySeconds"/> (DECISIONS PF4). An error repeating every
        /// frame in a battle would otherwise build and write a stack trace each time.
        /// </summary>
        private const int FullRepeats = 3;

        private const double RepeatSummarySeconds = 30;
        private static int _errorCount;

        public static string FilePath => _path;

        /// <summary>Errors logged this session (used by the automated soak test).</summary>
        public static int ErrorCount => _errorCount;

        public static void Init()
        {
            lock (Gate)
            {
                if (_path != null) return;
                // Named once, at module load, before anyone can host or join (see SessionRoles.LogRole).
                var fileName = "ScarcityAndSteel_" + NetworkRole.LogName + ".log";
                foreach (var dir in CandidateDirectories())
                {
                    try
                    {
                        Directory.CreateDirectory(dir);
                        var path = Path.Combine(dir, fileName);
                        if (File.Exists(path))
                        {
                            var previous = Path.Combine(dir, Path.GetFileNameWithoutExtension(fileName) + ".prev.log");
                            File.Copy(path, previous, true);
                        }

                        File.WriteAllText(path, string.Empty);
                        _path = path;
                        break;
                    }
                    catch
                    {
                        // try the next directory
                    }
                }
            }

            Info("Scarcity & Steel " + typeof(Log).Assembly.GetName().Version + " starting; role " + NetworkRole.Name +
                 ", " + NetworkRole.CoopState + ".");
        }

        private static IEnumerable<string> CandidateDirectories()
        {
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Mount and Blade II Bannerlord", "logs");
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Mount and Blade II Bannerlord", "Logs");
            yield return Path.Combine(Path.GetTempPath(), "ScarcityAndSteel");
        }

        public static void Info(string message) => Write("INFO ", message);

        public static void Warn(string message) => Write("WARN ", message);

        /// <summary>Only written when the "Verbose logging" setting is on.</summary>
        public static void Debug(string message)
        {
            if (Settings.On(K.GeneralDebugLog)) Write("DEBUG", message);
        }

        /// <summary>
        /// Logs an exception from a feature. The feature keeps running (features are never switched off
        /// automatically, because that would make co-op machines diverge); the player is told once per session so
        /// they can turn the feature off in the settings.
        /// </summary>
        public static void Error(string feature, Exception ex, string where = null)
        {
            System.Threading.Interlocked.Increment(ref _errorCount);
            var place = "[" + feature + "]" + (where != null ? " " + where : string.Empty);
            var key = place + "|" + (ex == null ? "?" : ex.GetType().FullName);
            int count, summary = 0;
            lock (Gate)
            {
                if (!Repeats.TryGetValue(key, out var repeat))
                {
                    repeat = new Repeat();
                    Repeats[key] = repeat;
                }

                count = ++repeat.Count;
                if (count > FullRepeats)
                {
                    repeat.Suppressed++;
                    var now = DateTime.UtcNow;
                    if ((now - repeat.LastSummary).TotalSeconds >= RepeatSummarySeconds)
                    {
                        summary = repeat.Suppressed;
                        repeat.Suppressed = 0;
                        repeat.LastSummary = now;
                    }
                }
            }

            if (count > FullRepeats)
            {
                if (summary > 0)
                {
                    Write("ERROR", place + ": the same " + (ex == null ? "error" : ex.GetType().Name) + " again, " + summary +
                                   " more time(s); repeats are counted, not written out (" + count + " so far): " + ex?.Message);
                }

                return;
            }

            var text = place + ": " + ex + (count == FullRepeats ? Environment.NewLine + "(further repeats of this error are counted, not written out)" : string.Empty);
            Write("ERROR", text);
            try
            {
                TaleWorlds.Library.Debug.Print("[ScarcityAndSteel] ERROR " + feature + (where != null ? " " + where : string.Empty) +
                                               ": " + ex.GetType().Name + ": " + ex.Message);
            }
            catch
            {
                // ignored
            }

            bool first;
            lock (Gate) first = ReportedFeatures.Add(feature);
            if (first)
            {
                ScreenQueue.Enqueue("Scarcity & Steel: '" + feature +
                                    "' hit an error (details in the ScarcityAndSteel log). You can turn it off in the mod settings.");
            }
        }

        public static void Error(string feature, string message)
        {
            System.Threading.Interlocked.Increment(ref _errorCount);
            Write("ERROR", "[" + feature + "] " + message);
        }

        private sealed class Repeat
        {
            public int Count;
            public int Suppressed;
            public DateTime LastSummary;
        }

        /// <summary>Called every frame on the main thread to show queued error messages.</summary>
        public static void FlushToScreen()
        {
            if (ScreenQueue.IsEmpty) return;
            while (ScreenQueue.TryDequeue(out var text))
            {
                if (!NetworkRole.HasLocalPlayer || !Settings.On(K.GeneralErrorPopups)) continue;
                try
                {
                    InformationManager.DisplayMessage(new InformationMessage(text, Colors.Red));
                }
                catch
                {
                    // UI not ready; drop
                }
            }
        }

        private static void Write(string level, string message)
        {
            var line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + level + "] " + message + Environment.NewLine;
            lock (Gate)
            {
                if (_path == null) return;
                try
                {
                    File.AppendAllText(_path, line);
                }
                catch
                {
                    // never let logging break the game
                }
            }
        }
    }
}
