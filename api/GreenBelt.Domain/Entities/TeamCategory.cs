namespace GreenBelt.Domain.Entities;

/// <summary>
/// Team competition category, e.g. "Mixed". Shared across events. Its rules say who may run in it; they're shown as
/// a warning on the team (<see cref="TeamRules"/>), never enforced, because a team may still be sorting out runners.
/// </summary>
public class TeamCategory
{
    public int Id { get; set; }
    public required string Name { get; set; }

    /// <summary>Every runner must be a woman.</summary>
    public bool WomenOnly { get; set; }

    /// <summary>At least this many runners must be women (0 for no rule).</summary>
    public int MinimumWomen { get; set; }

    /// <summary>Every runner must be in a category for this age or older, e.g. 55 for V55 (0 for no rule).</summary>
    public int MinimumAge { get; set; }
}
