using GreenBelt.Domain.Entities;

namespace GreenBelt.Domain;

/// <summary>
/// Who may run in each team category, worked out from the category's rule fields so a new category needs no code.
/// The results never depend on these: they're shown as warnings, because a team's line-up changes up to race day.
/// </summary>
public static class TeamRules
{
    /// <summary>A runner as the rules see them.</summary>
    public record Member(string Name, string Category, Sex Sex, int MinimumAge);

    /// <summary>The rule in words, e.g. "Any sex, every runner V55 or older."</summary>
    public static string Describe(TeamCategory category)
    {
        var who = category.WomenOnly ? "Women only"
            : category.MinimumWomen > 0 ? $"At least {category.MinimumWomen} women"
            : "Any sex";
        var age = category.MinimumAge > 0 ? $"every runner V{category.MinimumAge} or older" : "any age";
        return $"{who}, {age}.";
    }

    /// <summary>What doesn't fit the team's category; empty when everything does.</summary>
    public static List<string> Check(TeamCategory category, IReadOnlyCollection<Member> runners)
    {
        var warnings = new List<string>();
        if (runners.Count == 0)
        {
            return warnings; // nothing to check until runners are added
        }

        if (category.WomenOnly && runners.Where(r => r.Sex != Sex.Female).ToList() is { Count: > 0 } men)
        {
            warnings.Add($"{category.Name} teams are women only: {List(men)} {(men.Count == 1 ? "is" : "are")} not.");
        }

        var women = runners.Count(r => r.Sex == Sex.Female);
        if (women < category.MinimumWomen)
        {
            warnings.Add($"{category.Name} teams need at least {category.MinimumWomen} women: this team has {women}.");
        }

        if (category.MinimumAge > 0 && runners.Where(r => r.MinimumAge < category.MinimumAge).ToList() is { Count: > 0 } younger)
        {
            warnings.Add($"{category.Name} teams need every runner to be V{category.MinimumAge} or older: {List(younger)} {(younger.Count == 1 ? "is" : "are")} not.");
        }

        return warnings;
    }

    static string List(List<Member> runners)
    {
        var names = runners.Select(r => $"{r.Name} ({r.Category})").ToList();
        return names.Count == 1 ? names[0] : $"{string.Join(", ", names[..^1])} and {names[^1]}";
    }
}
