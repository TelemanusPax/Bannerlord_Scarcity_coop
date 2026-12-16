using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class RefillWindowTests
    {
        [Fact]
        public void Default_window_is_one_year_to_a_year_and_a_half()
        {
            // Playtest 1.1 / Imp: "minimum 1 year up to 1/2 years" (an in-game year is 84 days).
            RefillWindow.Bounds(RefillWindow.DefaultMinDays, RefillWindow.DefaultMaxDays, 1.0, out var low, out var high);
            Assert.Equal(84, low);
            Assert.Equal(126, high);
        }

        [Fact]
        public void Window_settings_are_sanitised()
        {
            RefillWindow.Bounds(84, 50, 1.0, out var low, out var high); // a maximum below the minimum: the minimum
            Assert.Equal(84, low);
            Assert.Equal(84, high);

            RefillWindow.Bounds(0, 0, 1.0, out low, out high); // never below one day
            Assert.Equal(1, low);
            Assert.Equal(1, high);

            RefillWindow.Bounds(1000, 1000, 1.0, out low, out high);
            Assert.Equal(1000, low);
            Assert.Equal(1000, high);
        }

        [Fact]
        public void The_games_own_modifiers_scale_the_window()
        {
            // +20% chance (for example a policy): the window is 1.2 times shorter.
            RefillWindow.Bounds(84, 126, 1.2, out var low, out var high);
            Assert.Equal(70, low);
            Assert.Equal(105, high);

            // The campaign's "recruit shortage" option (-90%): ten times longer.
            RefillWindow.Bounds(84, 126, 0.1, out low, out high);
            Assert.Equal(840, low);
            Assert.Equal(1260, high);

            // Float noise around 1 doesn't move the window.
            RefillWindow.Bounds(84, 126, 1.0000001, out low, out high);
            Assert.Equal(84, low);
            Assert.Equal(126, high);
            RefillWindow.Bounds(84, 126, 0.9999999, out low, out high);
            Assert.Equal(84, low);
            Assert.Equal(126, high);

            // Out-of-range factors are clamped; nonsense counts as no modifier.
            RefillWindow.Bounds(84, 126, 1000, out low, out high);
            Assert.Equal(4, low); // 84 / 20
            Assert.Equal(6, high); // 126 / 20 = 6.3
            RefillWindow.Bounds(84, 126, double.NaN, out low, out high);
            Assert.Equal(84, low);
            Assert.Equal(126, high);
            RefillWindow.Bounds(84, 126, -3, out low, out high);
            Assert.Equal(84, low);
            Assert.Equal(126, high);
        }

        [Fact]
        public void Modifier_factor_is_the_games_chance_over_the_plain_vanilla_chance()
        {
            var plain = VolunteerRefill.VanillaSlotProbability(0.7, 0);
            Assert.Equal(1.0, RefillWindow.ModifierFactor(plain, plain), 9);
            Assert.Equal(1.2, RefillWindow.ModifierFactor(plain * 1.2, plain), 9);
            Assert.Equal(0.1, RefillWindow.ModifierFactor(plain * 0.1, plain), 9);

            // Clamped to 0.05..20.
            Assert.Equal(RefillWindow.MaxFactor, RefillWindow.ModifierFactor(100, 1), 9);
            Assert.Equal(RefillWindow.MinFactor, RefillWindow.ModifierFactor(0.0001, 1), 9);

            // No usable chance: no modifier.
            Assert.Equal(1.0, RefillWindow.ModifierFactor(0, plain), 9);
            Assert.Equal(1.0, RefillWindow.ModifierFactor(plain, 0), 9);
            Assert.Equal(1.0, RefillWindow.ModifierFactor(-1, plain), 9);
            Assert.Equal(1.0, RefillWindow.ModifierFactor(double.NaN, plain), 9);
            Assert.Equal(1.0, RefillWindow.ModifierFactor(plain, double.PositiveInfinity), 9);
            Assert.Equal(1.0, RefillWindow.ModifierFactor(double.PositiveInfinity, plain), 9);
        }

        [Fact]
        public void Delay_covers_every_day_of_the_window_equally()
        {
            Assert.Equal(84, RefillWindow.DrawDelay(84, 126, 0));
            Assert.Equal(126, RefillWindow.DrawDelay(84, 126, 0.9999999));
            Assert.Equal(126, RefillWindow.DrawDelay(84, 126, 1.0)); // a random number of exactly 1 stays in the window
            Assert.Equal(84, RefillWindow.DrawDelay(84, 126, -0.5));
            Assert.Equal(84, RefillWindow.DrawDelay(84, 126, double.NaN));
            Assert.Equal(105, RefillWindow.DrawDelay(84, 126, 0.5));
            Assert.Equal(84, RefillWindow.DrawDelay(84, 84, 0.7)); // a one-day window
            Assert.Equal(84, RefillWindow.DrawDelay(84, 50, 0.7)); // high below low: low

            const int days = 126 - 84 + 1;
            const int perDay = 100;
            var counts = new Dictionary<int, int>();
            for (var i = 0; i < days * perDay; i++)
            {
                var day = RefillWindow.DrawDelay(84, 126, (i + 0.5) / (days * perDay));
                counts.TryGetValue(day, out var n);
                counts[day] = n + 1;
            }

            Assert.Equal(days, counts.Count);
            Assert.All(counts, pair =>
            {
                Assert.InRange(pair.Key, 84, 126);
                Assert.Equal(perDay, pair.Value);
            });
        }

        [Fact]
        public void Middle_of_the_window_for_the_fallback()
        {
            Assert.Equal(105, RefillWindow.MiddleDays(84, 126), 9);
            Assert.Equal(84, RefillWindow.MiddleDays(84, 10), 9);
            Assert.Equal(1, RefillWindow.MiddleDays(-5, 0), 9);
        }
    }

    public class RefillScheduleTests
    {
        private static Func<int> Delays(params int[] delays)
        {
            var queue = new Queue<int>(delays);
            return () => queue.Dequeue();
        }

        [Fact]
        public void A_newly_empty_slot_gets_a_due_day_in_the_window_from_today()
        {
            var schedule = new RefillSchedule();
            Assert.Equal(0, schedule.Reconcile("notable_1", 3, 1000, Delays(90, 85, 120)));
            Assert.Equal(new[] { 1085, 1090, 1120 }, schedule.DueDays("notable_1"));
            Assert.Equal(1, schedule.Count);
            Assert.Equal(3, schedule.TotalDue);
        }

        [Fact]
        public void An_unchanged_notable_draws_nothing()
        {
            var schedule = new RefillSchedule();
            schedule.Reconcile("n", 2, 1000, Delays(90, 100));
            var draws = 0;
            Assert.Equal(0, schedule.Reconcile("n", 2, 1001, () => { draws++; return 84; }));
            Assert.Equal(0, draws);
            Assert.Equal(new[] { 1090, 1100 }, schedule.DueDays("n"));
        }

        [Fact]
        public void Another_empty_slot_adds_a_due_day_and_keeps_the_others()
        {
            var schedule = new RefillSchedule();
            schedule.Reconcile("n", 1, 1000, Delays(100));
            schedule.Reconcile("n", 2, 1050, Delays(84));
            Assert.Equal(new[] { 1100, 1134 }, schedule.DueDays("n"));
        }

        [Fact]
        public void Fewer_empty_slots_drop_the_earliest_due_days()
        {
            var schedule = new RefillSchedule();
            schedule.Reconcile("n", 3, 1000, Delays(90, 85, 120));
            Assert.Equal(0, schedule.Reconcile("n", 1, 1001, Delays()));
            Assert.Equal(new[] { 1120 }, schedule.DueDays("n"));

            Assert.Equal(0, schedule.Reconcile("n", 0, 1002, Delays()));
            Assert.Empty(schedule.DueDays("n"));
            Assert.Equal(0, schedule.Count);
        }

        [Fact]
        public void Slots_due_today_or_earlier_may_fill()
        {
            var schedule = new RefillSchedule();
            schedule.Reconcile("n", 3, 1000, Delays(85, 90, 120));
            Assert.Equal(0, schedule.Reconcile("n", 3, 1084, Delays()));
            Assert.Equal(1, schedule.Reconcile("n", 3, 1085, Delays()));
            Assert.Equal(2, schedule.Reconcile("n", 3, 1095, Delays())); // a day missed (rebellion, ...) fills later
            Assert.Equal(2, schedule.DueCount("n", 1095));
            Assert.Equal(0, schedule.DueCount("someone_else", 1095));
        }

        [Fact]
        public void Consuming_uses_the_earliest_due_day_and_never_a_future_one()
        {
            var schedule = new RefillSchedule();
            schedule.Reconcile("n", 3, 1000, Delays(85, 90, 120));
            Assert.True(schedule.TryConsume("n", 1090));
            Assert.Equal(new[] { 1090, 1120 }, schedule.DueDays("n"));
            Assert.True(schedule.TryConsume("n", 1090));
            Assert.False(schedule.TryConsume("n", 1090));
            Assert.Equal(new[] { 1120 }, schedule.DueDays("n"));
            Assert.False(schedule.TryConsume("unknown", 5000));
            Assert.False(schedule.TryConsume(null, 5000));

            Assert.True(schedule.TryConsume("n", 1120));
            Assert.Equal(0, schedule.Count);
        }

        [Fact]
        public void A_due_day_used_without_a_fill_is_put_back_for_tomorrow()
        {
            var schedule = new RefillSchedule();
            schedule.Reconcile("n", 2, 1000, Delays(85, 120));
            Assert.True(schedule.TryConsume("n", 1085));
            schedule.Refund("n", 1, 1085);
            Assert.Equal(new[] { 1085, 1120 }, schedule.DueDays("n"));
            Assert.Equal(1, schedule.Reconcile("n", 2, 1086, Delays()));

            schedule.Refund("n", 0, 1086);
            schedule.Refund(null, 1, 1086);
            Assert.Equal(2, schedule.TotalDue);
        }

        [Fact]
        public void A_notable_is_known_while_one_of_his_slots_is_timed()
        {
            var schedule = new RefillSchedule();
            Assert.False(schedule.Has("a"));
            schedule.Reconcile("a", 2, 10, () => 5);
            Assert.True(schedule.Has("a"));
            Assert.False(schedule.Has("b"));
            Assert.False(schedule.Has(null));
            schedule.Reconcile("a", 0, 11, () => 5);
            Assert.False(schedule.Has("a"));
        }

        [Fact]
        public void Days_until_due_follow_the_order_the_game_fills_empty_slots()
        {
            var schedule = new RefillSchedule();
            schedule.Reconcile("n", 2, 1000, Delays(100, 90));
            Assert.Equal(40, schedule.DaysUntilDue("n", 0, 1050));
            Assert.Equal(50, schedule.DaysUntilDue("n", 1, 1050));
            Assert.Null(schedule.DaysUntilDue("n", 2, 1050)); // emptied since the last daily update: not timed yet
            Assert.Null(schedule.DaysUntilDue("n", -1, 1050));
            Assert.Null(schedule.DaysUntilDue("unknown", 0, 1050));
            Assert.Equal(-5, schedule.DaysUntilDue("n", 0, 1095));
        }

        [Fact]
        public void Unusable_ids_are_ignored()
        {
            var schedule = new RefillSchedule();
            Assert.Equal(0, schedule.Reconcile(null, 3, 1000, Delays(1, 2, 3)));
            Assert.Equal(0, schedule.Reconcile("", 3, 1000, Delays(1, 2, 3)));
            Assert.Equal(0, schedule.Reconcile("bad\nid", 3, 1000, Delays(1, 2, 3)));
            Assert.Equal(0, schedule.Reconcile(new string('x', 201), 3, 1000, Delays(1, 2, 3)));
            Assert.Equal(0, schedule.Count);
        }

        [Fact]
        public void Every_slot_refills_within_its_window_over_a_simulated_campaign()
        {
            // One notable, 30 slots, recruited empty now and then; each day the game may fill as many empty slots as
            // the schedule allows. Every refill must happen between 84 and 126 days after a slot emptied (slots are
            // interchangeable: the k-th oldest empty slot takes the k-th earliest due day).
            var random = new Random(1234);
            var schedule = new RefillSchedule();
            var emptiedOn = new List<int>(); // the day each currently empty slot emptied, oldest first
            const int slots = 30;
            var filled = slots;
            for (var day = 1; day <= 2000; day++)
            {
                if (day % 37 == 0 && filled > 0)
                {
                    var bought = Math.Min(filled, 1 + random.Next(10));
                    filled -= bought;
                    for (var i = 0; i < bought; i++) emptiedOn.Add(day);
                }

                var allowed = schedule.Reconcile("n", slots - filled, day,
                    () => RefillWindow.DrawDelay(84, 126, random.NextDouble()));
                for (var i = 0; i < allowed; i++)
                {
                    Assert.True(schedule.TryConsume("n", day));
                    var waited = day - emptiedOn[0];
                    emptiedOn.RemoveAt(0);
                    filled++;
                    Assert.InRange(waited, 84, 126);
                }
            }

            Assert.True(emptiedOn.All(d => 2000 - d <= 126));
        }

        [Fact]
        public void Serialised_text_round_trips_and_is_deterministic()
        {
            var schedule = new RefillSchedule();
            schedule.Reconcile("notable_b", 2, 1000, Delays(100, 90));
            schedule.Reconcile("weird|id;with,separators%", 1, 1000, Delays(84));
            schedule.Reconcile("notable_a", 1, 1000, Delays(126));

            var text = schedule.Serialize();
            Assert.Equal("v1;notable_a|1126;notable_b|1090,1100;weird%7Cid%3Bwith%2Cseparators%25|1084", text);

            var copy = RefillSchedule.Parse(text, out var problem);
            Assert.Null(problem);
            Assert.Equal(text, copy.Serialize());
            Assert.Equal(new[] { 1084 }, copy.DueDays("weird|id;with,separators%"));

            var target = new RefillSchedule();
            target.Reconcile("old", 1, 5, Delays(1));
            target.ReplaceWith(copy);
            Assert.Equal(text, target.Serialize());
        }

        [Fact]
        public void Dead_notables_are_left_out_of_the_save()
        {
            var schedule = new RefillSchedule();
            schedule.Reconcile("alive", 1, 1000, Delays(100));
            schedule.Reconcile("dead", 1, 1000, Delays(100));
            Assert.Equal("v1;alive|1100", schedule.Serialize(id => id == "alive"));
            Assert.Equal("v1", new RefillSchedule().Serialize());
        }

        [Fact]
        public void Missing_or_garbled_saved_data_starts_fresh_with_a_reason()
        {
            Assert.Equal(0, RefillSchedule.Parse(null, out var problem).Count);
            Assert.Null(problem);
            Assert.Equal(0, RefillSchedule.Parse("  ", out problem).Count);
            Assert.Null(problem);

            Assert.Equal(0, RefillSchedule.Parse("v9;n|100", out problem).Count);
            Assert.Contains("unknown format", problem);

            var partly = RefillSchedule.Parse("v1;good|200,100;no_days|;|100;bad|1x;dup|5;dup|6;%ZZ|5;;", out problem);
            Assert.Equal(new[] { 100, 200 }, partly.DueDays("good")); // read back in order
            Assert.Equal(new[] { 5 }, partly.DueDays("dup")); // the first entry counts
            Assert.Equal(2, partly.Count);
            Assert.Equal("5 unreadable entries skipped", problem);

            Assert.Equal(1, RefillSchedule.Parse("v1;n|1;x", out problem).Count);
            Assert.Equal("1 unreadable entry skipped", problem);
        }
    }
}
