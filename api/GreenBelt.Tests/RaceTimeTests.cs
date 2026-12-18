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
