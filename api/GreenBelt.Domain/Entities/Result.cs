namespace GreenBelt.Domain.Entities;

/// <summary>A bib's finishing time on one stage. At most one result per (stage, bib).</summary>
public class Result
{
    public int Id { get; set; }

    public int StageId { get; set; }
    public Stage? Stage { get; set; }

    public int BibId { get; set; }
    public Bib? Bib { get; set; }

    /// <summary>
    /// The time actually recorded. The old app overwrote this with the cutoff when it was slower;
    /// keeping the real time means the cutoff can be corrected later without losing data.
    /// Use <see cref="CountedTime"/> for anything that ranks or totals.
    /// </summary>
    public TimeSpan RecordedTime { get; set; }

    /// <summary>The time that counts for positions and team totals: the recorded time, capped at the stage cutoff.</summary>
    public TimeSpan CountedTime(TimeSpan cutoff) => RaceTime.ApplyCutoff(RecordedTime, cutoff);
}
