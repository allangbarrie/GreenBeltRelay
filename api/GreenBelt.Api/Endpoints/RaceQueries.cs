using GreenBelt.Data;
using GreenBelt.Domain;
using GreenBelt.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

/// <summary>One result with everything the standings and record checks need, its counted time already worked out.</summary>
public record CountedResult(
    int StageId,
    int StageNumber,
    RaceDay Day,
    int? BibNumber,
    int TeamId,
    string? Runner,
    int? CategoryId,
    TimeSpan? Recorded,
    TimeSpan Counted,
    bool EarlyStart,
    bool DidNotFinish);

public static class RaceQueries
{
    /// <summary>
    /// Every result in an event, in one query, with the cutoff and early-start rules applied
    /// (<see cref="RaceTime.CountedTime"/>), so every page that totals or ranks applies them the same way.
    /// </summary>
    public static async Task<List<CountedResult>> CountedResultsAsync(GreenBeltDbContext db, int eventId, CancellationToken ct)
    {
        var penalties = await PenaltiesAsync(db, eventId, ct);
        var rows = await db.Results
            .Where(r => r.Stage!.EventId == eventId)
            .Select(r => new
            {
                r.StageId,
                StageNumber = r.Stage!.Number,
                r.Stage.Day,
                r.Stage.Cutoff,
                BibNumber = (int?)r.Bib!.Number, // null for a "no runner" entry
                r.TeamId,
                r.BibId,
                r.RecordedTime,
                r.DidNotFinish,
                Runner = db.Runners
                    .Where(x => r.BibId != null && x.BibId == r.BibId)
                    .Select(x => new { Name = x.FirstName + " " + x.LastName, x.CategoryId, EarlyStart = x.EarlyStartSaturdayStage == r.Stage.Number || x.EarlyStartSundayStage == r.Stage.Number })
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

        return rows.Select(r =>
        {
            var early = r.Runner?.EarlyStart ?? false;
            return new CountedResult(
                r.StageId,
                r.StageNumber,
                r.Day,
                r.BibNumber,
                r.TeamId,
                r.Runner?.Name,
                r.Runner?.CategoryId,
                r.RecordedTime,
                RaceTime.CountedTime(r.RecordedTime, r.Cutoff, early, noRunner: r.BibId is null, r.DidNotFinish, penalties),
                early,
                r.DidNotFinish);
        }).ToList();
    }

    /// <summary>
    /// What the eligibility rule finds in each team's results (see <see cref="TeamEligibility"/>), from results on
    /// stages up to and including <paramref name="afterStage"/>. Teams with nothing to report aren't listed.
    /// </summary>
    public static async Task<Dictionary<int, EligibilityCheck>> EligibilityChecksAsync(
        GreenBeltDbContext db, int eventId, IEnumerable<CountedResult> results, int afterStage, CancellationToken ct)
    {
        var saturdayStages = await db.Stages
            .Where(s => s.EventId == eventId && s.Day == RaceDay.Saturday && s.Number <= afterStage)
            .Select(s => s.Number)
            .ToListAsync(ct);

        return results
            .Where(r => r.StageNumber <= afterStage)
            .GroupBy(r => r.TeamId)
            .Select(g => (TeamId: g.Key, Check: TeamEligibility.Check(
                g.Select(r => new EligibilityEntry(r.StageNumber, r.Day, r.BibNumber, r.Runner, r.DidNotFinish)), saturdayStages)))
            .Where(x => x.Check.Out is not null || x.Check.ToDecide.Count > 0)
            .ToDictionary(x => x.TeamId, x => x.Check);
    }

    /// <summary>
    /// Why each team that is shown as no longer eligible for the team results isn't: the rule's findings up to
    /// <paramref name="afterStage"/>, with the organisers' decisions applied. Teams still eligible aren't listed.
    /// </summary>
    public static async Task<Dictionary<int, string>> IneligibleTeamsAsync(
        GreenBeltDbContext db, int eventId, IEnumerable<CountedResult> results, int afterStage, CancellationToken ct)
    {
        var checks = await EligibilityChecksAsync(db, eventId, results, afterStage, ct);
        var decisions = await db.Teams
            .Where(t => t.EventId == eventId && t.EligibilityDecision != EligibilityDecision.None)
            .Select(t => new { t.Id, t.EligibilityDecision, t.EligibilityNote })
            .ToDictionaryAsync(t => t.Id, ct);

        return checks.Keys.Union(decisions.Keys)
            .Select(id => (TeamId: id, Reason: decisions.TryGetValue(id, out var d)
                ? TeamEligibility.NotEligibleReason(checks.GetValueOrDefault(id, EligibilityCheck.Clear), d.EligibilityDecision, d.EligibilityNote)
                : checks[id].Out))
            .Where(x => x.Reason is not null)
            .ToDictionary(x => x.TeamId, x => x.Reason!);
    }

    /// <summary>The event's penalties (the defaults if there's no such event).</summary>
    public static async Task<Penalties> PenaltiesAsync(GreenBeltDbContext db, int eventId, CancellationToken ct) =>
        await db.Events
            .Where(e => e.Id == eventId)
            .Select(e => new { e.EarlyStartPenaltySeconds, e.DidNotFinishPenaltySeconds, e.NoRunnerPenaltySeconds })
            .FirstOrDefaultAsync(ct) is { } p
            ? Penalties.FromSeconds(p.EarlyStartPenaltySeconds, p.DidNotFinishPenaltySeconds, p.NoRunnerPenaltySeconds)
            : Penalties.Default;
}
