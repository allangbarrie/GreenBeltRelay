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

    public List<Bib> Bibs { get; set; } = [];
    public List<Runner> Runners { get; set; } = [];
}
