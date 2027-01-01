namespace GreenBelt.Domain.Entities;

/// <summary>The relay runs over a weekend: stages 1-11 on Saturday, 12-22 on Sunday.</summary>
public enum RaceDay
{
    Saturday,
    Sunday,
}

public class Stage
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public Event? Event { get; set; }

    /// <summary>Position in the relay, 1-22. Stored as a number rather than the old "Stage 2" text.</summary>
    public int Number { get; set; }

    /// <summary>Where the stage starts, e.g. "Staines". It ends where the next one starts, except stage 14 (Davy Down) and the last (Bushy Park).</summary>
    public required string Name { get; set; }

    /// <summary>Which day the stage is run. Each runner runs one stage per day, and early starts are flagged per day.</summary>
    public RaceDay Day { get; set; }

    /// <summary>Maximum time counted for this stage. Slower times are capped to this.</summary>
    public TimeSpan Cutoff { get; set; }

    /// <summary>Counts towards the King/Queen of the Mountains competition (previously hard-coded as stages 4, 5, 16, 18).</summary>
    public bool IsMountainStage { get; set; }
}
