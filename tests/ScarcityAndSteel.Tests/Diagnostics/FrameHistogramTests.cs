using System.Collections.Generic;
using ScarcityAndSteel.Core.Diagnostics;
using Xunit;

namespace ScarcityAndSteel.Tests.Diagnostics
{
    /// <summary>The battle performance log's frame statistics and profile text (DECISIONS PF1).</summary>
    public class FrameHistogramTests
    {
        [Fact]
        public void Empty_histogram_reports_nothing_measured()
        {
            var h = new FrameHistogram();
            Assert.Equal(0, h.Frames);
            Assert.Equal(0, h.Percentile(0.5));
            Assert.Equal(0, h.AverageFps);
            Assert.Equal("no frames measured", h.Describe());
        }

        [Fact]
        public void Steady_sixty_fps_reads_as_sixty_fps_with_no_slow_frames()
        {
            var h = new FrameHistogram();
            for (var i = 0; i < 600; i++) h.Add(1000.0 / 60.0);
            Assert.Equal(600, h.Frames);
            Assert.Equal(60, h.AverageFps, 3);
            Assert.InRange(h.Percentile(0.5), 16.5, 17.0);
            Assert.Equal(0, h.SlowerThan30Fps);
            Assert.Equal(0, h.SlowerThan10Fps);
        }

        [Fact]
        public void Percentiles_come_from_the_bins_and_never_exceed_the_worst_frame()
        {
            var h = new FrameHistogram();
            for (var i = 0; i < 90; i++) h.Add(10);
            for (var i = 0; i < 9; i++) h.Add(40);
            h.Add(250);
            Assert.InRange(h.Percentile(0.5), 10, 10.5);
            Assert.InRange(h.Percentile(0.95), 40, 40.5);
            Assert.InRange(h.Percentile(0.99), 40, 40.5);
            Assert.Equal(250, h.Percentile(1));
            Assert.Equal(250, h.WorstMs);
            Assert.Equal(10, h.SlowerThan30Fps);
            Assert.Equal(1, h.SlowerThan10Fps);
            Assert.Equal(10, h.PercentSlowerThan30Fps, 6);
        }

        [Fact]
        public void Frames_beyond_the_last_bin_count_and_read_as_the_worst_frame()
        {
            var h = new FrameHistogram();
            h.Add(5);
            h.Add(2500);
            Assert.Equal(2, h.Frames);
            Assert.Equal(2500, h.Percentile(0.99));
            Assert.Equal(2505, h.TotalMs, 6);
        }

        [Fact]
        public void Invalid_samples_are_ignored_and_clear_resets_everything()
        {
            var h = new FrameHistogram();
            h.Add(double.NaN);
            h.Add(-1);
            h.Add(double.PositiveInfinity);
            Assert.Equal(0, h.Frames);
            h.Add(200);
            h.Clear();
            Assert.Equal(0, h.Frames);
            Assert.Equal(0, h.WorstMs);
            Assert.Equal(0, h.SlowerThan10Fps);
            Assert.Equal(0, h.Percentile(0.5));
        }

        [Fact]
        public void Description_names_rate_percentiles_and_slow_shares()
        {
            var h = new FrameHistogram();
            for (var i = 0; i < 100; i++) h.Add(20);
            var text = h.Describe();
            Assert.StartsWith("100 frames in 2.0 s: 50.0 fps on average; frame time median 20.0 ms", text);
            Assert.Contains("0.0% of frames slower than 30 fps", text);
        }

        [Fact]
        public void Profile_sums_own_time_by_area_and_ranks_methods_by_own_time()
        {
            var entries = new List<ProfileEntry>
            {
                new ProfileEntry("Cavalry", "ChargeLogic.OnMissionTick", 100, 80, 80),
                new ProfileEntry("Cavalry", "CleavePatch.Postfix", 5000, 20, 20),
                new ProfileEntry("Tactics", "BattlePlanLogic.OnMissionTick", 100, 150, 140),
                new ProfileEntry("Skills", "Rarely.Called", 1, 0.1, 0.1)
            };
            var text = ProfileReport.Describe(entries, 100, 2);
            Assert.StartsWith("mod 2.40 ms a frame (Tactics 1.40, Cavalry 1.00)", text);
            Assert.Contains("most expensive: Tactics/BattlePlanLogic.OnMissionTick 1.40 ms a frame (1.0 calls a frame, 1.400 ms each)", text);
            Assert.Contains("Cavalry/ChargeLogic.OnMissionTick 0.80 ms a frame", text);
            Assert.DoesNotContain("CleavePatch", text);
            Assert.DoesNotContain("Skills", text);
        }

        [Fact]
        public void Game_model_code_inside_the_mods_decorators_is_shown_but_not_counted_as_the_mods()
        {
            var entries = new List<ProfileEntry>
            {
                new ProfileEntry("Skills", "StatModel.UpdateAgentStats", 200, 60, 10),
                new ProfileEntry("game", "SandboxAgentStatCalculateModel.UpdateAgentStats", 200, 50, 50, false)
            };
            var text = ProfileReport.Describe(entries, 100, 5);
            Assert.StartsWith("mod 0.10 ms a frame (Skills 0.10)", text);
            Assert.DoesNotContain("game/", text);
            Assert.EndsWith("the game's own model code inside the mod's decorators 0.50 ms a frame (not counted)", text);
        }

        [Fact]
        public void Profile_without_frames_says_so()
        {
            Assert.Equal("mod time not measured", ProfileReport.Describe(new List<ProfileEntry>(), 0, 5));
        }
    }
}
