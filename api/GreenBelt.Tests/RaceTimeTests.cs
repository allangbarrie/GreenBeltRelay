using GreenBelt.Domain;

namespace GreenBelt.Tests;

public class RaceTimeTests
{
    [Theory]
    [InlineData("01:30:00", "02:00:00", "01:30:00")] // under cutoff: unchanged
    [InlineData("02:00:00", "02:00:00", "02:00:00")] // exactly the cutoff
    [InlineData("02:10:00", "02:00:00", "02:00:00")] // over cutoff: capped
    public void ApplyCutoff_caps_slow_times(string recorded, string cutoff, string expected) =>
        Assert.Equal(TimeSpan.Parse(expected), RaceTime.ApplyCutoff(TimeSpan.Parse(recorded), TimeSpan.Parse(cutoff)));

    [Theory]
    [InlineData("01:30:00", false, "01:30:00")] // normal finish
    [InlineData("02:10:00", false, "02:00:00")] // slow finish: capped at cutoff
    [InlineData("01:30:00", true, "02:00:01")]  // early starter: cutoff + 1s even with a fast recorded time
    [InlineData("02:10:00", true, "02:00:01")]  // early starter over the cutoff: still cutoff + 1s
    public void CountedTime_applies_cutoff_and_early_start_rules(string recorded, bool early, string expected) =>
        Assert.Equal(
            TimeSpan.Parse(expected),
            RaceTime.CountedTime(TimeSpan.Parse(recorded), TimeSpan.Parse("02:00:00"), early));

    [Theory]
    [InlineData("00:50:00", false, false, true, "02:00:02")]  // didn't finish: cutoff + 2s, whatever was recorded
    [InlineData("00:50:00", false, true, true, "02:00:02")]   // early starter who didn't finish: still cutoff + 2s
    [InlineData("02:00:00", true, false, false, "02:00:03")]  // no runner: cutoff + 3s
    public void Did_not_finish_and_no_runner_count_beyond_the_cutoff(string recorded, bool noRunner, bool early, bool dnf, string expected) =>
        Assert.Equal(
            TimeSpan.Parse(expected),
            RaceTime.CountedTime(TimeSpan.Parse(recorded), TimeSpan.Parse("02:00:00"), early, noRunner, dnf));

    [Fact]
    public void Penalties_can_be_set_per_event()
    {
        var cutoff = TimeSpan.Parse("02:00:00");
        var penalties = Penalties.FromSeconds(30, 60, 90);
        Assert.Equal(TimeSpan.Parse("02:00:30"), RaceTime.CountedTime(null, cutoff, startedEarly: true, penalties));
        Assert.Equal(TimeSpan.Parse("02:01:00"), RaceTime.CountedTime(null, cutoff, false, noRunner: false, didNotFinish: true, penalties));
        Assert.Equal(TimeSpan.Parse("02:01:30"), RaceTime.CountedTime(null, cutoff, false, noRunner: true, didNotFinish: false, penalties));
        Assert.Equal(TimeSpan.Parse("01:10:00"), RaceTime.CountedTime(TimeSpan.Parse("01:10:00"), cutoff, false, penalties)); // no effect within the cutoff
    }

    [Fact]
    public void No_time_counts_as_the_cutoff()
    {
        var cutoff = TimeSpan.Parse("02:00:00");
        Assert.Equal(cutoff, RaceTime.CountedTime(null, cutoff, startedEarly: false));
        Assert.Equal(cutoff + TimeSpan.FromSeconds(1), RaceTime.CountedTime(null, cutoff, startedEarly: true));
    }

    [Fact]
    public void Entries_beyond_the_cutoff_rank_in_a_fixed_order()
    {
        var cutoff = TimeSpan.Parse("02:00:00");
        TimeSpan Counted(string recorded, bool early = false, bool dnf = false, bool none = false) =>
            RaceTime.CountedTime(TimeSpan.Parse(recorded), cutoff, early, none, dnf);

        Assert.Equal(
            [
                TimeSpan.Parse("01:59:59"), // finished just inside the cutoff
                TimeSpan.Parse("02:00:00"), // finished over the cutoff: capped
                TimeSpan.Parse("02:00:01"), // early starter (however fast)
                TimeSpan.Parse("02:00:02"), // didn't finish
                TimeSpan.Parse("02:00:03"), // no runner
            ],
            [Counted("01:59:59"), Counted("02:30:00"), Counted("00:40:00", early: true), Counted("01:00:00", dnf: true), Counted("02:00:00", none: true)]);
    }

    [Fact]
    public void Early_starters_rank_behind_anyone_who_made_the_cutoff()
    {
        var cutoff = TimeSpan.Parse("02:00:00");
        var slowestWithinCutoff = RaceTime.CountedTime(cutoff, cutoff, startedEarly: false);
        var earlyStarter = RaceTime.CountedTime(TimeSpan.Parse("00:50:00"), cutoff, startedEarly: true);
        Assert.True(earlyStarter > slowestWithinCutoff);
    }

    [Theory]
    [InlineData(1, "Saturday")]
    [InlineData(11, "Saturday")]
    [InlineData(12, "Sunday")]
    [InlineData(22, "Sunday")]
    public void DayForStage_splits_the_weekend(int stage, string day) =>
        Assert.Equal(day, RaceTime.DayForStage(stage).ToString());

    [Fact]
    public void Format_keeps_hours_beyond_24()
    {
        // The old app showed this as 03:41:05 because it went through DateTime.TimeOfDay.
        var total = new TimeSpan(1, 3, 41, 5);
        Assert.Equal("27:41:05", RaceTime.Format(total));
    }

    [Fact]
    public void Format_pads_minutes_and_seconds() =>
        Assert.Equal("1:02:04", RaceTime.Format(new TimeSpan(1, 2, 4)));

    [Theory]
    [InlineData("Stage 2", 2)]
    [InlineData("stage 12", 12)]
    [InlineData("Stage12", 12)]
    [InlineData(" 7 ", 7)]
    public void TryParseStageNumber_accepts_sheet_formats(string text, int expected)
    {
        Assert.True(RaceTime.TryParseStageNumber(text, out var number));
        Assert.Equal(expected, number);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Stage")]
    [InlineData("Stage 0")]
    [InlineData("Leg 2")]
    [InlineData("-3")]
    public void TryParseStageNumber_rejects_bad_input(string? text) =>
        Assert.False(RaceTime.TryParseStageNumber(text, out _));

    [Theory]
    [InlineData("00:57:02", 0, 57, 2)]
    [InlineData("1:02:44", 1, 2, 44)]
    public void TryParseFinishTime_accepts_h_mm_ss(string text, int h, int m, int s)
    {
        Assert.True(RaceTime.TryParseFinishTime(text, out var time));
        Assert.Equal(new TimeSpan(h, m, s), time);
    }

    [Theory]
    [InlineData("57:02")]      // ambiguous: TimeSpan.Parse would read this as 57 hours
    [InlineData("1:62:00")]    // invalid minutes
    [InlineData("abc")]
    [InlineData("00:00:00")]   // zero isn't a real finish
    [InlineData("")]
    public void TryParseFinishTime_rejects_bad_input(string text) =>
        Assert.False(RaceTime.TryParseFinishTime(text, out _));
}
