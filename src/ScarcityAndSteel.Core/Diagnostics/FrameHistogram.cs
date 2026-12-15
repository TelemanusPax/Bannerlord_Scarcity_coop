using System;
using System.Globalization;

namespace ScarcityAndSteel.Core.Diagnostics
{
    /// <summary>
    /// The frame times of one battle in constant memory, for the battle performance log (DECISIONS PF1, LAG.md): a
    /// histogram of 0.5 ms bins up to 500 ms plus one bin for anything slower, with the exact total, the worst frame and
    /// exact counts of frames slower than 30 and 10 frames a second. Adding a frame allocates nothing, since it runs every
    /// frame; percentiles are read from the bins, to the bin's upper edge (never above the worst frame).
    /// </summary>
    public sealed class FrameHistogram
    {
        public const double BinMs = 0.5;
        public const int Bins = 1000;

        /// <summary>A frame slower than this is under 30 frames a second.</summary>
        public const double Slow30Ms = 1000.0 / 30.0;

        /// <summary>A frame slower than this is under 10 frames a second: a slideshow.</summary>
        public const double Slow10Ms = 100.0;

        private readonly int[] _counts = new int[Bins + 1];

        public int Frames { get; private set; }

        public double TotalMs { get; private set; }

        public double WorstMs { get; private set; }

        public int SlowerThan30Fps { get; private set; }

        public int SlowerThan10Fps { get; private set; }

        public double AverageMs => Frames == 0 ? 0 : TotalMs / Frames;

        public double AverageFps => TotalMs <= 0 ? 0 : Frames * 1000.0 / TotalMs;

        public void Add(double ms)
        {
            if (double.IsNaN(ms) || double.IsInfinity(ms) || ms < 0) return;
            var bin = ms >= Bins * BinMs ? Bins : (int)(ms / BinMs);
            _counts[bin]++;
            Frames++;
            TotalMs += ms;
            if (ms > WorstMs) WorstMs = ms;
            if (ms > Slow30Ms) SlowerThan30Fps++;
            if (ms > Slow10Ms) SlowerThan10Fps++;
        }

        public void Clear()
        {
            Array.Clear(_counts, 0, _counts.Length);
            Frames = 0;
            TotalMs = 0;
            WorstMs = 0;
            SlowerThan30Fps = 0;
            SlowerThan10Fps = 0;
        }

        /// <summary>The frame time that the given share of frames (0.5 = the median) do not exceed.</summary>
        public double Percentile(double share)
        {
            if (Frames == 0) return 0;
            if (share <= 0) share = 0;
            if (share >= 1) return WorstMs;
            var target = Math.Max(1, (int)Math.Ceiling(share * Frames));
            var seen = 0;
            for (var i = 0; i <= Bins; i++)
            {
                seen += _counts[i];
                if (seen < target) continue;
                return i == Bins ? WorstMs : Math.Min((i + 1) * BinMs, WorstMs);
            }

            return WorstMs;
        }

        /// <summary>Share of frames, in percent, that were slower than 30 (or 10) frames a second.</summary>
        public double PercentSlowerThan30Fps => Frames == 0 ? 0 : SlowerThan30Fps * 100.0 / Frames;

        public double PercentSlowerThan10Fps => Frames == 0 ? 0 : SlowerThan10Fps * 100.0 / Frames;

        /// <summary>"5230 frames in 90.1 s: 58.0 fps on average; frame time median 16.5 ms, 95% 24.0 ms, ..."</summary>
        public string Describe()
        {
            if (Frames == 0) return "no frames measured";
            return Frames.ToString(CultureInfo.InvariantCulture) + " frames in " + F1(TotalMs / 1000.0) + " s: " + F1(AverageFps) +
                   " fps on average; frame time median " + F1(Percentile(0.5)) + " ms, 95% " + F1(Percentile(0.95)) + " ms, 99% " +
                   F1(Percentile(0.99)) + " ms, worst " + F1(WorstMs) + " ms; " + F1(PercentSlowerThan30Fps) + "% of frames slower than 30 fps, " +
                   F1(PercentSlowerThan10Fps) + "% slower than 10 fps";
        }

        public static string F1(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
