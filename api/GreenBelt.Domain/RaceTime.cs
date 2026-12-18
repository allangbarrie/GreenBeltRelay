using System.Globalization;
using System.Text.RegularExpressions;

namespace GreenBelt.Domain;

/// <summary>Small, pure rules about race times and stage identifiers. No database, so they are easy to unit test.</summary>
public static partial class RaceTime
{
    /// <summary>A time slower than the stage cutoff counts as the cutoff.</summary>
    public static TimeSpan ApplyCutoff(TimeSpan recorded, TimeSpan cutoff) =>
        recorded > cutoff ? cutoff : recorded;

    /// <summary>How long an early starter's time counts as beyond the cutoff.</summary>
    public static readonly TimeSpan EarlyStartPenalty = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The time that counts for positions and team totals:
    /// an early starter gets the cutoff + 1 second, whatever they recorded, so they always place behind
    /// everyone who finished within the cutoff; anyone else gets their recorded time, capped at the cutoff.
    /// </summary>
    public static TimeSpan CountedTime(TimeSpan recorded, TimeSpan cutoff, bool startedEarly) =>
        startedEarly ? cutoff + EarlyStartPenalty : ApplyCutoff(recorded, cutoff);

    /// <summary>
    /// The full rule, for a team's entry on a stage:
    /// a team with no runner, or a runner who didn't finish, counts as the cutoff, like a runner who took longer;
    /// an early starter still counts as the cutoff + 1 second (finished or not), so they always place behind everyone
    /// who started with the field; anyone else counts as their time, capped at the cutoff.
    /// </summary>
    public static TimeSpan CountedTime(TimeSpan recorded, TimeSpan cutoff, bool startedEarly, bool noRunner, bool didNotFinish = false) =>
        noRunner ? cutoff
        : startedEarly ? cutoff + EarlyStartPenalty
        : didNotFinish ? cutoff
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
