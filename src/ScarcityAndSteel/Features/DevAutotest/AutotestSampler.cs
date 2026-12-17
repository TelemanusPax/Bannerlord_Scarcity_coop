using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_sample: whose code the campaign map's time goes to, in sns_samples_ROLE.txt beside the log. While the
    /// campaign runs at fast-forward, a thread of its own looks every few milliseconds at what the game's main thread is
    /// doing, and at the worker on which the parties think, and counts. Nothing is measured from the inside, so the game's,
    /// Coop's, TAOM's and this mod's parts compare fairly. Test runs only: each look holds a thread for a moment.
    /// </summary>
    internal static class AutotestSampler
    {
        internal static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_sample");

        private const int MillisecondsBetween = 10;

        /// <summary>Lines of the report below this share of all looks are left out.</summary>
        private const double SmallestShare = 0.01;

        private static readonly Subject Main = new Subject("the main thread");
        private static readonly Subject Thinking = new Subject("the parties' thinking, on a worker thread while the main thread goes on");
        private static readonly Dictionary<MethodBase, KeyValuePair<string, string>> Names = new Dictionary<MethodBase, KeyValuePair<string, string>>();

        private static volatile bool _running;
        private static volatile bool _over;
        private static int _rounds;
        private static int _failed;
        private static int _released;
        private static long _lastFrame;
        private static int _frames;
        private static double _seconds;
        private static double _longest;
        private static double _days;
        private static double _lastDay;
        private static int[] _collections;

        /// <summary>Once a frame, on the main thread.</summary>
        internal static void Frame()
        {
            if (!Requested || _over) return;
            if (Main.Thread == null)
            {
                Main.Thread = Thread.CurrentThread;
                _collections = Collections();
                new Thread(Look) { IsBackground = true, Name = "sns sampler", Priority = ThreadPriority.Highest }.Start();
                new Thread(Watch) { IsBackground = true, Name = "sns sampler watch", Priority = ThreadPriority.Highest }.Start();
            }

            var now = Stopwatch.GetTimestamp();
            var fast = IsFast();
            var day = fast ? CampaignTime.Now.ToDays : 0;
            if (fast && _running)
            {
                var seconds = (now - _lastFrame) / (double)Stopwatch.Frequency;
                _frames++;
                _seconds += seconds;
                _longest = Math.Max(_longest, seconds);
                _days += day - _lastDay;
            }

            _lastDay = day;
            _lastFrame = now;
            _running = fast;
        }

        private static bool IsFast()
        {
            var campaign = Campaign.Current;
            if (campaign == null || Mission.Current != null || !(GameStateManager.Current?.ActiveState is MapState)) return false;
            var mode = campaign.TimeControlMode;
            return mode == CampaignTimeControlMode.StoppableFastForward || mode == CampaignTimeControlMode.UnstoppableFastForward ||
                   mode == CampaignTimeControlMode.UnstoppableFastForwardForPartyWaitTime;
        }

        private static int[] Collections() => new[] { GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2) };

        private static void Look()
        {
            while (!_over)
            {
                Thread.Sleep(MillisecondsBetween);
                if (!_running) continue;
                _rounds++;
                Main.Look();
                Thinking.Look();
            }
        }

        /// <summary>Looking at another thread can lock up when that thread holds something the look needs; then it is let go.</summary>
        private static void Watch()
        {
            while (!_over)
            {
                Thread.Sleep(100);
                Main.LetGoIfStuck();
                Thinking.LetGoIfStuck();
            }
        }

        /// <summary>The worker that lets the parties think, from the first party to the last.</summary>
        [HarmonyPatch(typeof(Campaign), "LateAITickAux")]
        private static class ThinkingPatch
        {
            private static bool Prepare() => Requested;

            private static void Prefix() => Thinking.Thread = Thread.CurrentThread;

            private static void Finalizer() => Thinking.Thread = null;
        }

        private sealed class Node
        {
            public readonly Dictionary<string, Node> Inner = new Dictionary<string, Node>(StringComparer.Ordinal);
            public int Count;
        }

        /// <summary>One thread and what was seen there.</summary>
        private sealed class Subject
        {
            private readonly string _title;
            private readonly Node _root = new Node();
            private readonly Dictionary<string, int> _methods = new Dictionary<string, int>(StringComparer.Ordinal);
            private readonly Dictionary<string, int> _partsAt = new Dictionary<string, int>(StringComparer.Ordinal);
            private readonly Dictionary<string, int> _partsWithin = new Dictionary<string, int>(StringComparer.Ordinal);
            private volatile Thread _thread;
            private Thread _held;
            private long _heldSince;
            private int _looks;

            public Subject(string title) => _title = title;

            public Thread Thread
            {
                get => _thread;
                set => _thread = value;
            }

#pragma warning disable 618 // Obsolete because it can lock up: see Watch.
            public void Look()
            {
                var thread = _thread;
                if (thread == null) return;
                StackTrace trace = null;
                _held = thread;
                Interlocked.Exchange(ref _heldSince, Stopwatch.GetTimestamp());
                try
                {
                    thread.Suspend();
                    trace = new StackTrace(thread, false);
                }
                catch (Exception)
                {
                    _failed++;
                }
                finally
                {
                    Interlocked.Exchange(ref _heldSince, 0);
                    LetGo(thread);
                }

                if (trace != null) Count(trace);
            }

            public void LetGoIfStuck()
            {
                var since = Interlocked.Read(ref _heldSince);
                if (since == 0 || Stopwatch.GetTimestamp() - since < Stopwatch.Frequency) return;
                _released++;
                LetGo(_held);
            }

            private static void LetGo(Thread thread)
            {
                try
                {
                    thread.Resume();
                }
                catch (ThreadStateException)
                {
                    // It wasn't held, or has been let go.
                }
            }
#pragma warning restore 618

            private void Count(StackTrace trace)
            {
                var frames = trace.GetFrames();
                if (frames == null || frames.Length == 0) return;
                _looks++;
                var node = _root;
                node.Count++;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var parts = new HashSet<string>(StringComparer.Ordinal);
                string last = null;
                for (int i = frames.Length - 1; i >= 0; i--)
                {
                    var named = NameOf(frames[i].GetMethod());
                    if (!node.Inner.TryGetValue(named.Key, out var next)) node.Inner[named.Key] = next = new Node();
                    node = next;
                    node.Count++;
                    if (seen.Add(named.Key)) Add(_methods, named.Key);
                    if (named.Value == null) continue;
                    last = named.Value;
                    if (parts.Add(last)) Add(_partsWithin, last);
                }

                Add(_partsAt, last ?? "?");
            }

            public void Write(StringBuilder text)
            {
                text.AppendLine().Append("==== ").Append(_title).Append(": ").Append(_looks).Append(" looks in ").Append(_rounds).AppendLine(" rounds");
                text.AppendLine().AppendLine("== whose code it was in, the system's own aside");
                Lines(text, _partsAt, 0);
                text.AppendLine().AppendLine("== whose code was anywhere on the way there");
                Lines(text, _partsWithin, 0);
                text.AppendLine().AppendLine("== methods, with everything they call");
                Lines(text, _methods, SmallestShare);
                text.AppendLine().AppendLine("== the way there");
                Tree(text, _root, 0);
            }

            private void Lines(StringBuilder text, Dictionary<string, int> counts, double smallest)
            {
                foreach (var pair in counts.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal))
                {
                    if (pair.Value < smallest * _looks) break;
                    text.Append(Share(pair.Value)).Append("  ").AppendLine(pair.Key);
                }
            }

            private void Tree(StringBuilder text, Node node, int depth)
            {
                foreach (var pair in node.Inner.OrderByDescending(p => p.Value.Count))
                {
                    if (pair.Value.Count < SmallestShare * _looks) break;
                    var name = new StringBuilder(pair.Key);
                    var inner = pair.Value;
                    // A method that only calls another one shares its line.
                    while (inner.Inner.Count > 0)
                    {
                        var most = inner.Inner.OrderByDescending(p => p.Value.Count).First();
                        if (most.Value.Count < 0.97 * pair.Value.Count) break;
                        name.Append(" > ").Append(most.Key);
                        inner = most.Value;
                    }

                    text.Append(Share(pair.Value.Count)).Append(' ').Append(' ', depth * 2).AppendLine(name.ToString());
                    Tree(text, inner, depth + 1);
                }
            }

            private string Share(int count) => (100.0 * count / Math.Max(1, _looks)).ToString("0.0", CultureInfo.InvariantCulture).PadLeft(5) + " %";
        }

        private static void Add(Dictionary<string, int> counts, string key)
        {
            counts.TryGetValue(key, out int n);
            counts[key] = n + 1;
        }

        /// <summary>The method's short name and whose it is (null for the system's and for methods made at run time).</summary>
        private static KeyValuePair<string, string> NameOf(MethodBase method)
        {
            if (method == null) return new KeyValuePair<string, string>("?", null);
            if (Names.TryGetValue(method, out var known)) return known;
            var type = method.DeclaringType;
            var name = type == null ? method.Name : type.Name + "." + method.Name;
            var value = new KeyValuePair<string, string>(name, type == null ? null : PartOf(type.Assembly.GetName().Name));
            Names[method] = value;
            return value;
        }

        private static string PartOf(string assembly)
        {
            if (assembly.StartsWith("System", StringComparison.Ordinal) || assembly == "mscorlib" || assembly.Contains("Harmony") || assembly.StartsWith("MonoMod", StringComparison.Ordinal)) return null;
            if (assembly.StartsWith("TaleWorlds", StringComparison.Ordinal) || assembly.StartsWith("SandBox", StringComparison.Ordinal) || assembly.StartsWith("StoryMode", StringComparison.Ordinal)) return "game";
            return assembly;
        }

        /// <summary>The run is over: writes the report. On the main thread.</summary>
        internal static void Finish()
        {
            if (!Requested || _over) return;
            _running = false;
            _over = true;
            Thread.Sleep(200);
            var path = Path.Combine(Path.GetDirectoryName(Log.FilePath) ?? ".", "sns_samples_" + NetworkRole.LogName + ".txt");
            var text = new StringBuilder();
            text.Append("fast-forward on the map: ").Append(_days.ToString("0.00", CultureInfo.InvariantCulture)).Append(" days in ").Append(Number(_seconds)).Append(" s (")
                .Append(Number(_seconds / Math.Max(0.001, _days))).Append(" s a day), ").Append(_frames).Append(" frames of ").Append(Number(_seconds * 1000 / Math.Max(1, _frames)))
                .Append(" ms, the longest ").Append(Number(_longest * 1000)).Append(" ms; ").Append(_failed).Append(" looks failed, ").Append(_released)
                .Append(" let go by the watch; garbage collections in the whole run ")
                .AppendLine(string.Join("/", Collections().Select((n, i) => (n - (_collections?[i] ?? 0)).ToString(CultureInfo.InvariantCulture))));
            Main.Write(text);
            Thinking.Write(text);
            File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
            Log.Info("[autotest] sampler: " + path + ".");
        }

        private static string Number(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
