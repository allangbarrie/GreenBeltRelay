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
    /// Slower runners may start their stage early and time themselves. Their counted time is then the
    /// stage cutoff + 1 second (see <see cref="RaceTime.CountedTime"/>). Flagged separately for each day.
    /// Replaces the old app's Saturday/Sunday columns, which were stored but never applied to results.
    /// </summary>
    public bool EarlyStartSaturday { get; set; }

    public bool EarlyStartSunday { get; set; }

    public bool StartedEarlyOn(RaceDay day) => day == RaceDay.Saturday ? EarlyStartSaturday : EarlyStartSunday;
}
