namespace GreenBelt.Domain.Entities;

public class Stage
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public Event? Event { get; set; }

    /// <summary>Position in the relay, 1-22. Stored as a number rather than the old "Stage 2" text.</summary>
    public int Number { get; set; }

    /// <summary>Finish location, e.g. "Staines".</summary>
    public required string Name { get; set; }

    /// <summary>Maximum time counted for this stage. Slower times are capped to this.</summary>
    public TimeSpan Cutoff { get; set; }

    /// <summary>Counts towards the King/Queen of the Mountains competition (previously hard-coded as stages 4, 5, 16, 18).</summary>
    public bool IsMountainStage { get; set; }
}
