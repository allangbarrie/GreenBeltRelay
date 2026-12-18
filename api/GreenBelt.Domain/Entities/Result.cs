namespace GreenBelt.Domain.Entities;

/// <summary>
/// A team's entry on one stage: normally the time of the team's runner (the bib), or a "no runner" entry when the
/// team had nobody on the stage, which counts as the stage cutoff + 3 seconds. Exactly one per (stage, team).
/// </summary>
public class Result
{
    public int Id { get; set; }

    public int StageId { get; set; }
    public Stage? Stage { get; set; }

    /// <summary>
    /// The team the entry belongs to. Stored even when there's a bib (whose team it is anyway) so the database can
    /// enforce "one entry per team per stage" with a unique index on (StageId, TeamId).
    /// </summary>
    public int TeamId { get; set; }
    public Team? Team { get; set; }

    /// <summary>The runner's bib, or null for a "no runner" entry.</summary>
    public int? BibId { get; set; }
    public Bib? Bib { get; set; }

    /// <summary>
    /// The time the runner actually ran. The old app overwrote this with the cutoff when it was slower;
    /// keeping the real time means the cutoff can be corrected later without losing data.
    /// Use <see cref="RaceTime.CountedTime"/> for anything that ranks or totals.
    /// <para>
    /// Null when there's no time: timekeepers can't wait at the finish for the slowest runners, so a runner
    /// over the cutoff or an early starter may have no time yet (it doesn't change what counts, and can be added
    /// later, e.g. when a captain texts it in). Always null for a "no runner" entry or a runner who didn't finish.
    /// </para>
    /// </summary>
    public TimeSpan? RecordedTime { get; set; }

    /// <summary>
    /// The runner started but didn't finish (DNF). Counts as the stage cutoff + 2 seconds, and has no
    /// recorded time.
    /// </summary>
    public bool DidNotFinish { get; set; }

    public bool IsNoRunner => BibId is null;
}
