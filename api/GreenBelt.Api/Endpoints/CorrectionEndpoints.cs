using System.Security.Claims;
using GreenBelt.Api.Auth;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Live;
using GreenBelt.Data;
using GreenBelt.Domain.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

/// <summary>
/// Captains' corrections to their own team's results. A correction changes nothing on its own: it waits for an
/// administrator, who approves it (it's copied onto the result and the standings update) or rejects it with a reason.
/// </summary>
public static class CorrectionEndpoints
{
    public static void MapCorrectionEndpoints(this IEndpointRouteBuilder app)
    {
        // The team's captain (or an administrator), checked inside each endpoint with TeamAccess.
        var team = app.MapGroup("/api/teams/{teamId:int}").WithTags("Corrections");
        team.MapGet("/corrections", ListTeamCorrections);
        // PUT: "the correction for this team on this stage". Sending another replaces the one still waiting.
        team.MapPut("/stages/{stageId:int}/correction", SendCorrection);
        team.MapDelete("/stages/{stageId:int}/correction", WithdrawCorrection);

        app.MapGet("/api/events/{eventId:int}/corrections", ListEventCorrections)
            .WithTags("Corrections")
            .RequireAuthorization(Policies.Administrator);
        var review = app.MapGroup("/api/corrections/{correctionId:int}")
            .WithTags("Corrections")
            .RequireAuthorization(Policies.Administrator);
        review.MapPost("/approve", Approve);
        review.MapPost("/reject", Reject);
    }

    static async Task<Results<Ok<List<CorrectionDto>>, NotFound, ForbidHttpResult>> ListTeamCorrections(
        int teamId, ClaimsPrincipal user, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Teams.AnyAsync(t => t.Id == teamId, ct))
        {
            return TypedResults.NotFound();
        }
        if (!await user.CanManageTeamAsync(teamId, db, ct))
        {
            return TypedResults.Forbid();
        }

        return TypedResults.Ok(await ToDtosAsync(db, db.ResultCorrections.Where(c => c.TeamId == teamId), ct));
    }

    /// <param name="status">Pending (the default), Approved or Rejected.</param>
    static async Task<Results<Ok<List<CorrectionDto>>, NotFound>> ListEventCorrections(
        int eventId, GreenBeltDbContext db, CancellationToken ct, CorrectionStatus status = CorrectionStatus.Pending)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        var query = db.ResultCorrections.Where(c => c.Stage!.EventId == eventId && c.Status == status);
        return TypedResults.Ok(await ToDtosAsync(db, query, ct));
    }

    static async Task<Results<Ok<CorrectionDto>, NotFound, ForbidHttpResult, ValidationProblem>> SendCorrection(
        int teamId, int stageId, CorrectionRequest request, ClaimsPrincipal user, GreenBeltDbContext db, CancellationToken ct)
    {
        var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == teamId, ct);
        var stage = await db.Stages.FirstOrDefaultAsync(s => s.Id == stageId, ct);
        if (team is null || stage is null || stage.EventId != team.EventId)
        {
            return TypedResults.NotFound();
        }
        if (!await user.CanManageTeamAsync(teamId, db, ct))
        {
            return TypedResults.Forbid();
        }

        // Only stages that have been run: until then there's nothing to correct, and results come from the import.
        if (!await db.Results.AnyAsync(r => r.StageId == stageId, ct))
        {
            return ApiProblems.Invalid("StageId", "This stage has no results yet, so there's nothing to correct.");
        }
        if (request.Time is { } time && (time <= TimeSpan.Zero || time >= TimeSpan.FromDays(1)))
        {
            return ApiProblems.Invalid("Time", "Enter a time between 0:00:01 and 23:59:59, or leave it blank if you don't know it.");
        }

        var bib = await db.Bibs.FirstOrDefaultAsync(b => b.TeamId == teamId && b.Number == request.BibNumber, ct);
        if (bib is null)
        {
            return ApiProblems.Invalid("BibNumber", $"Bib {request.BibNumber} isn't one of {team.Name}'s numbers.");
        }

        // A runner who didn't finish has no time.
        var recorded = request.DidNotFinish ? null : request.Time;
        var current = await db.Results.FirstOrDefaultAsync(r => r.StageId == stageId && r.TeamId == teamId, ct);
        if (current is not null && current.BibId == bib.Id && current.RecordedTime == recorded && current.DidNotFinish == request.DidNotFinish)
        {
            return ApiProblems.Invalid("Time", "That's what the result already says.");
        }

        var correction = await db.ResultCorrections
            .FirstOrDefaultAsync(c => c.StageId == stageId && c.TeamId == teamId && c.Status == CorrectionStatus.Pending, ct);
        if (correction is null)
        {
            correction = new ResultCorrection { StageId = stageId, TeamId = teamId, RequestedBy = "", Status = CorrectionStatus.Pending };
            db.ResultCorrections.Add(correction);
        }
        correction.BibId = bib.Id;
        correction.RecordedTime = recorded;
        correction.DidNotFinish = request.DidNotFinish;
        correction.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        correction.RequestedBy = user.FindFirstValue(ClaimTypes.Email) ?? user.Identity?.Name ?? "unknown";
        correction.RequestedAt = DateTimeOffset.UtcNow;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Another correction for the same stage arrived at the same moment; the filtered unique index refused this one.
            return ApiProblems.Invalid("StageId", "A correction for this stage was sent at the same moment. Reload the page and check it.");
        }

        return TypedResults.Ok((await ToDtosAsync(db, db.ResultCorrections.Where(c => c.Id == correction.Id), ct)).Single());
    }

    static async Task<Results<NoContent, NotFound, ForbidHttpResult>> WithdrawCorrection(
        int teamId, int stageId, ClaimsPrincipal user, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Teams.AnyAsync(t => t.Id == teamId, ct))
        {
            return TypedResults.NotFound();
        }
        if (!await user.CanManageTeamAsync(teamId, db, ct))
        {
            return TypedResults.Forbid();
        }

        var deleted = await db.ResultCorrections
            .Where(c => c.StageId == stageId && c.TeamId == teamId && c.Status == CorrectionStatus.Pending)
            .ExecuteDeleteAsync(ct);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    static async Task<Results<NoContent, NotFound, ProblemHttpResult>> Approve(
        int correctionId, ClaimsPrincipal user, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        var correction = await db.ResultCorrections.Include(c => c.Stage).FirstOrDefaultAsync(c => c.Id == correctionId, ct);
        if (correction is null)
        {
            return TypedResults.NotFound();
        }
        if (correction.Status != CorrectionStatus.Pending)
        {
            return ApiProblems.Conflict($"This correction was already {correction.Status.ToString().ToLowerInvariant()}.");
        }

        // Replaces the team's entry on the stage, whoever it named: the captain may be saying a different team member
        // ran it. A "no runner" entry becomes a real result.
        var result = await db.Results.FirstOrDefaultAsync(r => r.StageId == correction.StageId && r.TeamId == correction.TeamId, ct);
        if (result is null)
        {
            result = new Result { StageId = correction.StageId, TeamId = correction.TeamId };
            db.Results.Add(result);
        }
        result.BibId = correction.BibId;
        result.RecordedTime = correction.RecordedTime;
        result.DidNotFinish = correction.DidNotFinish;

        MarkReviewed(correction, CorrectionStatus.Approved, user, note: null);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // The team's result was added by someone else between our read and our save.
            return ApiProblems.Conflict("The team's result changed while saving. Try again.");
        }

        await live.ResultsChangedAsync(correction.Stage!.EventId, [correction.StageId]);
        return TypedResults.NoContent();
    }

    static async Task<Results<NoContent, NotFound, ProblemHttpResult>> Reject(
        int correctionId, RejectCorrectionRequest request, ClaimsPrincipal user, GreenBeltDbContext db, CancellationToken ct)
    {
        var correction = await db.ResultCorrections.FirstOrDefaultAsync(c => c.Id == correctionId, ct);
        if (correction is null)
        {
            return TypedResults.NotFound();
        }
        if (correction.Status != CorrectionStatus.Pending)
        {
            return ApiProblems.Conflict($"This correction was already {correction.Status.ToString().ToLowerInvariant()}.");
        }

        MarkReviewed(correction, CorrectionStatus.Rejected, user, string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim());
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    static void MarkReviewed(ResultCorrection correction, CorrectionStatus status, ClaimsPrincipal user, string? note)
    {
        correction.Status = status;
        correction.ReviewedBy = user.FindFirstValue(ClaimTypes.Email) ?? user.Identity?.Name;
        correction.ReviewedAt = DateTimeOffset.UtcNow;
        correction.ReviewNote = note;
    }

    /// <summary>
    /// Corrections with what they propose and, beside it, the team's result on the stage as it stands now: for a
    /// pending one, that's what approving it would replace.
    /// </summary>
    static async Task<List<CorrectionDto>> ToDtosAsync(GreenBeltDbContext db, IQueryable<ResultCorrection> query, CancellationToken ct)
    {
        var rows = await query
            .OrderByDescending(c => c.RequestedAt)
            .Take(500)
            .Select(c => new
            {
                c.Id,
                c.StageId,
                StageNumber = c.Stage!.Number,
                StageName = c.Stage.Name,
                c.TeamId,
                Team = c.Team!.Name,
                c.Status,
                c.BibId,
                BibNumber = c.Bib!.Number,
                c.RecordedTime,
                c.DidNotFinish,
                c.Note,
                c.RequestedBy,
                c.RequestedAt,
                c.ReviewedBy,
                c.ReviewedAt,
                c.ReviewNote,
                Current = db.Results
                    .Where(r => r.StageId == c.StageId && r.TeamId == c.TeamId)
                    .Select(r => new { r.BibId, BibNumber = (int?)r.Bib!.Number, r.RecordedTime, r.DidNotFinish })
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

        // Runners' names by bib, for both sides.
        var bibIds = rows.Select(r => r.BibId).Concat(rows.Where(r => r.Current?.BibId is not null).Select(r => r.Current!.BibId!.Value)).Distinct().ToList();
        var names = await db.Runners
            .Where(r => r.BibId != null && bibIds.Contains(r.BibId.Value))
            .Select(r => new { BibId = r.BibId!.Value, Name = r.FirstName + " " + r.LastName })
            .ToDictionaryAsync(r => r.BibId, r => r.Name, ct);

        return rows.Select(r => new CorrectionDto(
                r.Id,
                r.StageId,
                r.StageNumber,
                r.StageName,
                r.TeamId,
                r.Team,
                r.Status,
                r.Current is null
                    ? null
                    : new CorrectionResultDto(r.Current.BibNumber, r.Current.BibId is { } b ? names.GetValueOrDefault(b) : null, r.Current.RecordedTime, r.Current.DidNotFinish),
                new CorrectionResultDto(r.BibNumber, names.GetValueOrDefault(r.BibId), r.RecordedTime, r.DidNotFinish),
                r.Note,
                r.RequestedBy,
                r.RequestedAt,
                r.ReviewedBy,
                r.ReviewedAt,
                r.ReviewNote))
            .ToList();
    }
}
