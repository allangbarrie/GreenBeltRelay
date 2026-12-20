namespace GreenBelt.Domain.Entities;

/// <summary>
/// A captain's correction to their team's result on one stage: who ran it and their time. It changes nothing until an
/// administrator approves it; then it's copied onto the team's <see cref="Result"/> and the standings update.
/// A team has at most one pending correction per stage: sending another replaces it.
/// </summary>
public class ResultCorrection
{
    public int Id { get; set; }

    public int StageId { get; set; }
    public Stage? Stage { get; set; }

    public int TeamId { get; set; }
    public Team? Team { get; set; }

    /// <summary>The bib of the team member who ran the stage, as the captain says.</summary>
    public int BibId { get; set; }
    public Bib? Bib { get; set; }

    /// <summary>The time the runner ran, or null when no time was taken (and always for a DNF).</summary>
    public TimeSpan? RecordedTime { get; set; }

    public bool DidNotFinish { get; set; }

    /// <summary>The captain's explanation for the organisers, e.g. "Sam's watch says 41:12".</summary>
    public string? Note { get; set; }

    public CorrectionStatus Status { get; set; }

    /// <summary>Who sent it. An email, not a user id, so it still reads sensibly if the account is later removed.</summary>
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAt { get; set; }

    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }

    /// <summary>The organiser's reason when they reject it, shown to the captain.</summary>
    public string? ReviewNote { get; set; }
}

public enum CorrectionStatus
{
    Pending,
    Approved,
    Rejected,
}
