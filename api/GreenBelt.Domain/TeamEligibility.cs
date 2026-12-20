using GreenBelt.Domain.Entities;

namespace GreenBelt.Domain;

/// <summary>One of a team's stage entries, as the eligibility rule sees it.</summary>
/// <param name="BibNumber">Null for a "no runner" entry.</param>
/// <param name="Runner">The runner's name, if one is listed for the bib.</param>
public record EligibilityEntry(int StageNumber, RaceDay Day, int? BibNumber, string? Runner, bool DidNotFinish);

/// <summary>What the eligibility rule found in a team's results.</summary>
/// <param name="Out">Why the team is no longer eligible, whatever the organisers decide (the first reason, in
/// stage order), or null.</param>
/// <param name="ToDecide">Substitutions for the organisers to decide on, in stage order: allowed if a runner was
/// injured, otherwise not. Empty if there are none.</param>
public record EligibilityCheck(string? Out, IReadOnlyList<string> ToDecide)
{
    public static readonly EligibilityCheck Clear = new(null, []);
}

/// <summary>
/// To be eligible for the team results, every one of a team's runners must complete one stage on Saturday and one on
/// Sunday. A team that breaks the rule can carry on running, and keeps its place, but is shown as no longer eligible.
/// <list type="bullet">
/// <item>Didn't start ("no runner") or didn't finish: not eligible, automatically. Anyone who finishes counts, whether
/// over the cutoff, an early starter, or with no time taken.</item>
/// <item>A runner on two stages the same day, or a Sunday runner who didn't run a Saturday stage: a substitution.
/// It's allowed if a runner was injured, so the organisers decide (<see cref="EligibilityDecision"/>). Until they
/// decide, the team is shown as eligible. A Sunday runner is only checked once the team has a result on every
/// Saturday stage, so a result not yet imported doesn't count against it.</item>
/// </list>
/// </summary>
public static class TeamEligibility
{
    /// <summary>What the rule finds in a team's results so far.</summary>
    public static EligibilityCheck Check(IEnumerable<EligibilityEntry> entries, IReadOnlyCollection<int> saturdayStages)
    {
        var ordered = entries.OrderBy(e => e.StageNumber).ToList();
        var outReasons = new List<(int Stage, string Reason)>();
        var substitutions = new List<(int Stage, string Reason)>();

        foreach (var e in ordered)
        {
            if (e.BibNumber is null)
            {
                outReasons.Add((e.StageNumber, $"No runner on stage {e.StageNumber}"));
            }
            else if (e.DidNotFinish)
            {
                outReasons.Add((e.StageNumber, $"{Who(e)} didn't finish stage {e.StageNumber}"));
            }
        }

        foreach (var day in ordered.Where(e => e.BibNumber is not null).GroupBy(e => e.Day))
        {
            foreach (var twice in day.GroupBy(e => e.BibNumber).Where(g => g.Count() > 1))
            {
                var stages = twice.Select(e => e.StageNumber).ToList();
                var list = string.Join(", ", stages[..^1]) + " and " + stages[^1];
                substitutions.Add((stages[1], $"{Who(twice.First())} ran stages {list} on {day.Key}"));
            }
        }

        var saturday = ordered.Where(e => e.Day == RaceDay.Saturday).ToList();
        if (saturdayStages.Count > 0 && saturdayStages.All(n => saturday.Any(e => e.StageNumber == n)))
        {
            var saturdayBibs = saturday.Select(e => e.BibNumber).Where(b => b is not null).ToHashSet();
            foreach (var e in ordered.Where(e => e.Day == RaceDay.Sunday && e.BibNumber is not null && !saturdayBibs.Contains(e.BibNumber)))
            {
                substitutions.Add((e.StageNumber, $"{Who(e)} ran stage {e.StageNumber} without running a Saturday stage"));
            }
        }

        return new EligibilityCheck(
            outReasons.Count == 0 ? null : outReasons.MinBy(r => r.Stage).Reason,
            substitutions.OrderBy(r => r.Stage).Select(r => r.Reason).ToList());
    }

    /// <summary>
    /// Why the team is shown as not eligible, or null. The organisers' "not eligible" (with their reason) comes first;
    /// otherwise a did-not-finish or no-runner. Substitutions don't count against the team unless the organisers
    /// decide so.
    /// </summary>
    public static string? NotEligibleReason(EligibilityCheck check, EligibilityDecision decision, string? note) =>
        decision == EligibilityDecision.NotEligible
            ? string.IsNullOrWhiteSpace(note) ? "Not eligible (organisers' decision)" : note.Trim()
            : check.Out;

    static string Who(EligibilityEntry e) => e.Runner is { } name ? $"{name} (bib {e.BibNumber})" : $"Bib {e.BibNumber}";
}
