using System.Globalization;
using System.Text.RegularExpressions;

namespace GreenBelt.Domain;

/// <summary>Small, pure rules about race times and stage identifiers. No database, so they are easy to unit test.</summary>
public static partial class RaceTime
{
    /// <summary>
    /// A time slower than the stage cutoff counts as the cutoff. No time (the runner finished after the timekeepers
    /// left) counts as the cutoff too.
    /// </summary>
    public static TimeSpan ApplyCutoff(TimeSpan? recorded, TimeSpan cutoff) =>
        recorded is { } t && t <= cutoff ? t : cutoff;

    // Beyond the cutoff, each kind of entry gets one more second than the last, so they always rank in this order:
    // finished within the cutoff (their time), finished over it (the cutoff), early starter, didn't finish, no runner.

    /// <summary>An early starter counts as the cutoff + 1 second, whatever they recorded.</summary>
    public static readonly TimeSpan EarlyStartPenalty = TimeSpan.FromSeconds(1);

    /// <summary>A runner who started but didn't finish counts as the cutoff + 2 seconds.</summary>
    public static readonly TimeSpan DidNotFinishPenalty = TimeSpan.FromSeconds(2);

    /// <summary>A team with no runner on the stage counts as the cutoff + 3 seconds.</summary>
    public static readonly TimeSpan NoRunnerPenalty = TimeSpan.FromSeconds(3);

    /// <summary>The time that counts for a runner who started (see the full overload below).</summary>
    public static TimeSpan CountedTime(TimeSpan? recorded, TimeSpan cutoff, bool startedEarly) =>
        CountedTime(recorded, cutoff, startedEarly, noRunner: false);

    /// <summary>
    /// The time that counts for positions and team totals, for a team's entry on a stage:
    /// <list type="bullet">
    /// <item>finished within the cutoff: the time they ran;</item>
    /// <item>finished over the cutoff, or with no time taken: the cutoff (a real time is kept and shown, but doesn't count);</item>
    /// <item>early starter: the cutoff + 1 second, whatever they recorded;</item>
    /// <item>started but didn't finish: the cutoff + 2 seconds (early starter or not);</item>
    /// <item>no runner on the stage: the cutoff + 3 seconds.</item>
    /// </list>
    /// </summary>
    public static TimeSpan CountedTime(TimeSpan? recorded, TimeSpan cutoff, bool startedEarly, bool noRunner, bool didNotFinish = false) =>
        noRunner ? cutoff + NoRunnerPenalty
        : didNotFinish ? cutoff + DidNotFinishPenalty
        : startedEarly ? cutoff + EarlyStartPenalty
        : ApplyCutoff(recorded, cutoff);

    /// <summary>Stages 1-11 are run on Saturday and 12-22 on Sunday.</summary>
    public static Entities.RaceDay DayForStage(int stageNumber, int lastSaturdayStage = 11) =>
        stageNumber <= lastSaturdayStage ? Entities.RaceDay.Saturday : Entities.RaceDay.Sunday;

    /// <summary>
    /// Formats a duration as h:mm:ss, keeping hours above 24 (e.g. "27:41:05").
    /// The old app converted totals via DateTime.TimeOfDay, which wrapped back to 0 after 24 hours.
    /// </summary>
    public static string Format(TimeSpan time) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}");

    /// <summary>
    /// Parses a stage identifier as it appears in timing sheets: "Stage 2", "stage 2" or "2".
    /// </summary>
    public static bool TryParseStageNumber(string? text, out int number)
    {
        number = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var match = StagePattern().Match(text.Trim());
        return match.Success
            && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out number)
            && number > 0;
    }

    /// <summary>Parses a finishing time such as "01:02:44" or "1:02:44". Requires hours, minutes and seconds.</summary>
    public static bool TryParseFinishTime(string? text, out TimeSpan time)
    {
        time = default;
        return !string.IsNullOrWhiteSpace(text)
            && text.Count(c => c == ':') == 2
            && TimeSpan.TryParseExact(text.Trim(), [@"h\:mm\:ss", @"hh\:mm\:ss"], CultureInfo.InvariantCulture, out time)
            && time > TimeSpan.Zero;
    }

    [GeneratedRegex(@"^(?:stage\s*)?(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex StagePattern();
}
