namespace GreenBelt.Domain.Entities;

public class Runner
{
    public int Id { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }

    public int TeamId { get; set; }
    public Team? Team { get; set; }

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    /// <summary>The bib this runner wears. A bib can be assigned to at most one runner.</summary>
    public int? BibId { get; set; }
    public Bib? Bib { get; set; }

    /// <summary>
    /// Slower runners may start their stage early and time themselves. Their counted time is then the stage cutoff
    /// plus the event's early-start penalty (see <see cref="RaceTime.CountedTime"/>). Each runner runs one stage a
    /// day, so the declaration names the stage for each day: the timekeepers there then know not to wait for them at
    /// the start, because they've already gone. Null means a normal start that day.
    /// </summary>
    public int? EarlyStartSaturdayStage { get; set; }

    /// <inheritdoc cref="EarlyStartSaturdayStage"/>
    public int? EarlyStartSundayStage { get; set; }

    /// <summary>Whether this runner declared an early start on the stage with this number.</summary>
    public bool StartsEarlyOn(int stageNumber) => EarlyStartSaturdayStage == stageNumber || EarlyStartSundayStage == stageNumber;
}
