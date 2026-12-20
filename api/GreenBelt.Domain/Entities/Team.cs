namespace GreenBelt.Domain.Entities;

public class Team
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public Event? Event { get; set; }

    public required string Name { get; set; }

    public int TeamCategoryId { get; set; }
    public TeamCategory? TeamCategory { get; set; }

    /// <summary>
    /// The user account of the team captain. Replaces the old Captain table, which only held an email
    /// address that was matched against the logged-in user's name. Null until a captain is assigned.
    /// </summary>
    public string? CaptainUserId { get; set; }

    /// <summary>
    /// The organisers' decision on the team's eligibility for the team results, for what the rule can't decide on
    /// its own: a substitution is allowed if a runner was injured, and a team can be ruled out for another reason.
    /// </summary>
    public EligibilityDecision EligibilityDecision { get; set; }

    /// <summary>The organisers' reason. Shown publicly when they decide the team is not eligible.</summary>
    public string? EligibilityNote { get; set; }

    public List<Bib> Bibs { get; set; } = [];
    public List<Runner> Runners { get; set; } = [];
}

public enum EligibilityDecision
{
    /// <summary>No decision: the rule alone decides.</summary>
    None,

    /// <summary>The team's substitutions are allowed (a runner was injured). A did-not-finish still counts.</summary>
    Allowed,

    /// <summary>Not eligible, for the reason in the note.</summary>
    NotEligible,
}
