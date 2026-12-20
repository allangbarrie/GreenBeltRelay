using GreenBelt.Domain.Entities;

namespace GreenBelt.Domain;

/// <summary>One of a team's stage entries, as the eligibility rule sees it.</summary>
/// <param name="BibNumber">Null for a "no runner" entry.</param>
/// <param name="Runner">The runner's name, if one is listed for the bib.</param>
public record EligibilityEntry(int StageNumber, RaceDay Day, int? BibNumber, string? Runner, bool DidNotFinish);

/// <summary>
/// To be eligible for the team results, every one of a team's runners must complete one stage on Saturday and one on
/// Sunday. A team that breaks the rule can carry on running, and keeps its place, but is shown as no longer eligible.
/// <list type="bullet">
/// <item>Didn't start ("no runner") or didn't finish: not eligible. Anyone who finishes counts, whether over the
/// cutoff, an early starter, or with no time taken.</item>
/// <item>A runner on two stages the same day: not eligible.</item>
/// <item>A Sunday runner who didn't run a Saturday stage: not eligible. Checked once the team has a result on every
/// Saturday stage, so a result not yet imported doesn't count against it.</item>
/// </list>
/// </summary>
public static class TeamEligibility
{
    /// <summary>Why the team is no longer eligible (the first reason, in stage order), or null if it still is.</summary>
    public static string? Check(IEnumerable<EligibilityEntry> entries, IReadOnlyCollection<int> saturdayStages)
    {
        var ordered = entries.OrderBy(e => e.StageNumber).ToList();
        var reasons = new List<(int Stage, string Reason)>();

        foreach (var e in ordered)
        {
            if (e.BibNumber is null)
            {
                reasons.Add((e.StageNumber, $"No runner on stage {e.StageNumber}"));
            }
            else if (e.DidNotFinish)
            {
                reasons.Add((e.StageNumber, $"{Who(e)} didn't finish stage {e.StageNumber}"));
            }
        }

        foreach (var day in ordered.Where(e => e.BibNumber is not null).GroupBy(e => e.Day))
        {
            foreach (var twice in day.GroupBy(e => e.BibNumber).Where(g => g.Count() > 1))
            {
                var stages = twice.Select(e => e.StageNumber).ToList();
                reasons.Add((stages[1], $"{Who(twice.First())} ran stages {stages[0]} and {stages[1]} on {day.Key}"));
            }
        }

        var saturday = ordered.Where(e => e.Day == RaceDay.Saturday).ToList();
        if (saturdayStages.Count > 0 && saturdayStages.All(n => saturday.Any(e => e.StageNumber == n)))
        {
            var saturdayBibs = saturday.Select(e => e.BibNumber).Where(b => b is not null).ToHashSet();
            foreach (var e in ordered.Where(e => e.Day == RaceDay.Sunday && e.BibNumber is not null && !saturdayBibs.Contains(e.BibNumber)))
            {
                reasons.Add((e.StageNumber, $"{Who(e)} ran stage {e.StageNumber} without running a Saturday stage"));
            }
        }

        return reasons.Count == 0 ? null : reasons.MinBy(r => r.Stage).Reason;
    }

    static string Who(EligibilityEntry e) => e.Runner is { } name ? $"{name} (bib {e.BibNumber})" : $"Bib {e.BibNumber}";
}
