using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ScarcityAndSteel.Core.Diagnostics
{
    /// <summary>One timed method over a measured window: an entry point of the mod, or a game model method it wraps.</summary>
    public sealed class ProfileEntry
    {
        public ProfileEntry(string area, string name, long calls, double inclusiveMs, double ownMs, bool isMod = true)
        {
            Area = area ?? "other";
            Name = name ?? "?";
            Calls = calls;
            InclusiveMs = inclusiveMs;
            OwnMs = ownMs;
            IsMod = isMod;
        }

        /// <summary>The feature folder, e.g. "Cavalry".</summary>
        public string Area { get; }

        /// <summary>"Type.Method".</summary>
        public string Name { get; }

        public long Calls { get; }

        /// <summary>Time inside the method, including other timed methods it called.</summary>
        public double InclusiveMs { get; }

        /// <summary>Time inside the method less the timed methods it called (sums without double counting).</summary>
        public double OwnMs { get; }

        /// <summary>False for the game's own model code that a decorator of the mod calls (timed so it can be left out).</summary>
        public bool IsMod { get; }
    }

    /// <summary>
    /// Text for the battle performance profile (DECISIONS PF1): the mod's own time per frame, by area, and its most
    /// expensive methods. Pure, so it is unit-tested.
    /// </summary>
    public static class ProfileReport
    {
        private const double Shown = 0.005;

        /// <summary>
        /// "mod 3.20 ms a frame (Tactics 1.40, Cavalry 1.00); most expensive: Tactics/BattlePlanLogic.OnMissionTick 1.40 ms a
        /// frame (1.0 calls a frame, 1.400 ms each), ...; the game's own model code inside the mod's decorators 0.50 ms a
        /// frame (not counted)". Areas and methods under 0.005 ms a frame are left out.
        /// </summary>
        public static string Describe(IReadOnlyList<ProfileEntry> entries, int frames, int topEntries)
        {
            if (entries == null || frames <= 0) return "mod time not measured";
            var mod = entries.Where(e => e.IsMod).ToList();
            var sb = new StringBuilder();
            sb.Append("mod ").Append(F2(mod.Sum(e => e.OwnMs) / frames)).Append(" ms a frame");
            var areas = mod.GroupBy(e => e.Area, StringComparer.Ordinal)
                .Select(g => new KeyValuePair<string, double>(g.Key, g.Sum(e => e.OwnMs) / frames))
                .Where(a => a.Value >= Shown)
                .OrderByDescending(a => a.Value)
                .ThenBy(a => a.Key, StringComparer.Ordinal)
                .ToList();
            if (areas.Count > 0)
                sb.Append(" (").Append(string.Join(", ", areas.Select(a => a.Key + " " + F2(a.Value)))).Append(')');

            var top = mod.Where(e => e.Calls > 0 && e.OwnMs / frames >= Shown)
                .OrderByDescending(e => e.OwnMs)
                .ThenBy(e => e.Name, StringComparer.Ordinal)
                .Take(Math.Max(0, topEntries))
                .ToList();
            if (top.Count > 0)
            {
                sb.Append("; most expensive: ");
                sb.Append(string.Join(", ", top.Select(e =>
                    e.Area + "/" + e.Name + " " + F2(e.OwnMs / frames) + " ms a frame (" + F1((double)e.Calls / frames) + " calls a frame, " +
                    F3(e.OwnMs / e.Calls) + " ms each)")));
            }

            var game = entries.Where(e => !e.IsMod).Sum(e => e.OwnMs) / frames;
            if (game >= Shown) sb.Append("; the game's own model code inside the mod's decorators ").Append(F2(game)).Append(" ms a frame (not counted)");
            return sb.ToString();
        }

        private static string F1(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

        private static string F2(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);

        private static string F3(double value) => value.ToString("0.000", CultureInfo.InvariantCulture);
    }
}
