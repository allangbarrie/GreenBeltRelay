using GreenBelt.Data;
using GreenBelt.Domain;
using GreenBelt.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

/// <summary>One result with everything the standings and record checks need, its counted time already worked out.</summary>
public record CountedResult(
    int StageId,
    int StageNumber,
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
                    .Select(x => new { Name = x.FirstName + " " + x.LastName, x.CategoryId, x.EarlyStartSaturday, x.EarlyStartSunday })
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

        return rows.Select(r =>
        {
            var early = r.Runner is { } x && (r.Day == RaceDay.Saturday ? x.EarlyStartSaturday : x.EarlyStartSunday);
            return new CountedResult(
                r.StageId,
                r.StageNumber,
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

    /// <summary>The event's penalties (the defaults if there's no such event).</summary>
    public static async Task<Penalties> PenaltiesAsync(GreenBeltDbContext db, int eventId, CancellationToken ct) =>
        await db.Events
            .Where(e => e.Id == eventId)
            .Select(e => new { e.EarlyStartPenaltySeconds, e.DidNotFinishPenaltySeconds, e.NoRunnerPenaltySeconds })
            .FirstOrDefaultAsync(ct) is { } p
            ? Penalties.FromSeconds(p.EarlyStartPenaltySeconds, p.DidNotFinishPenaltySeconds, p.NoRunnerPenaltySeconds)
            : Penalties.Default;
}
