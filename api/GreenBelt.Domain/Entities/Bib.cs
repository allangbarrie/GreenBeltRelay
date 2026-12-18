namespace GreenBelt.Domain.Entities;

/// <summary>A race number issued to a team. Each team gets a block of numbers (15 in previous years).</summary>
public class Bib
{
    public int Id { get; set; }

    /// <summary>
    /// Copied from the team so the database can enforce "a bib number is unique within an event"
    /// with a simple unique index on (EventId, Number).
    /// </summary>
    public int EventId { get; set; }

    public int Number { get; set; }

    public int TeamId { get; set; }
    public Team? Team { get; set; }
}
