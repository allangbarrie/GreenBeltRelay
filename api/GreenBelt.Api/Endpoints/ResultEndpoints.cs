using GreenBelt.Api.Auth;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Import;
using GreenBelt.Api.Live;
using GreenBelt.Data;
using GreenBelt.Domain;
using GreenBelt.Domain.Entities;
using GreenBelt.Domain.Import;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

/// <summary>Entering results: importing a whole sheet, and adding, correcting or removing single results. Administrators only.</summary>
public static class ResultEndpoints
{
    public static void MapResultEndpoints(this IEndpointRouteBuilder app)
    {
        var byEvent = app.MapGroup("/api/events/{eventId:int}")
            .WithTags("Results import")
            .RequireAuthorization(Policies.Administrator);
        byEvent.MapPost("/results/import/csv", PreviewCsv);
        byEvent.MapPost("/results/import/sheet", PreviewSheet);
        byEvent.MapPost("/results", SaveResults);
        byEvent.MapGet("/results/missing", MissingResults);
        byEvent.MapGet("/results-sheet", GetResultsSheet);
        byEvent.MapPut("/results-sheet", SetResultsSheet);

        // PUT, not POST: it sets "the result of bib N on this stage", creating or replacing it. Sending the same
        // request twice leaves the same state (PUT is idempotent), which is what makes it safe to retry.
        var single = app.MapGroup("/api/stages/{stageId:int}/results/{bibNumber:int}")
            .WithTags("Results")
            .RequireAuthorization(Policies.Administrator);
        single.MapPut("/", SetResult);

        // A team's entry on a stage, whoever (if anyone) ran it.
        var stage = app.MapGroup("/api/stages/{stageId:int}")
            .WithTags("Results")
            .RequireAuthorization(Policies.Administrator);
        stage.MapPost("/no-runner", AddNoRunner);
        stage.MapDelete("/teams/{teamId:int}/result", DeleteTeamResult);
        single.MapDelete("/", DeleteResult);
    }

    static async Task<Results<Ok<ImportPreviewDto>, NotFound>> PreviewCsv(int eventId, CsvImportRequest request, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        var lines = ResultSheet.Read(Csv.Parse(request.Text));
        return TypedResults.Ok(ResultChecker.Preview(await ResultChecker.CheckAsync(db, eventId, lines, ct)));
    }

    static async Task<Results<Ok<ImportPreviewDto>, NotFound, ProblemHttpResult>> PreviewSheet(
        int eventId, GreenBeltDbContext db, IResultsSheetReader sheets, CancellationToken ct)
    {
        var url = await db.Events.Where(e => e.Id == eventId).Select(e => new { e.ResultsSheetUrl }).FirstOrDefaultAsync(ct);
        if (url is null)
        {
            return TypedResults.NotFound();
        }
        if (url.ResultsSheetUrl is null)
        {
            return SheetProblem("This event has no results sheet. Add its link first.");
        }

        IReadOnlyList<IReadOnlyList<string>> rows;
        try
        {
            rows = await sheets.ReadAsync(url.ResultsSheetUrl, ct);
        }
        catch (SheetReadException e)
        {
            return SheetProblem(e.Message);
        }

        var lines = ResultSheet.Read(rows);
        return TypedResults.Ok(ResultChecker.Preview(await ResultChecker.CheckAsync(db, eventId, lines, ct)));
    }

    static ProblemHttpResult SheetProblem(string detail) =>
        TypedResults.Problem(title: "Couldn't read the results sheet", detail: detail, statusCode: StatusCodes.Status400BadRequest);

    /// <summary>
    /// Saves the rows the admin accepted from a preview. They are checked again here: the preview may be out of
    /// date (someone else saved results since) and the API can't trust what a client sends.
    /// </summary>
    static async Task<Results<Ok<SaveResultsDto>, NotFound, ValidationProblem, ProblemHttpResult>> SaveResults(
        int eventId, SaveResultsRequest request, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        // Turned back into text and read by the same parser as a sheet, so every rule applies the same way.
        var lines = request.Results
            .Select((r, i) => ResultSheet.ReadLine(i + 1, r.StageNumber.ToString(), r.BibNumber.ToString(), r.DidNotFinish ? "DNF" : FormatForSheet(r.Time)))
            .ToList();
        var rows = (await ResultChecker.CheckAsync(db, eventId, lines, ct)).Rows;

        var errors = rows
            .Select((r, i) => (Index: i, r.Dto.Error))
            .Where(x => x.Error is not null)
            .ToDictionary(x => $"Results[{x.Index}]", x => new[] { x.Error! });
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors, detail: "Some results can't be saved. Preview the import again.");
        }

        SaveResultsDto saved;
        try
        {
            saved = await ResultChecker.SaveAsync(db, rows, ct);
        }
        catch (DbUpdateException)
        {
            // Someone saved a result for the same stage and bib between our check and our save.
            return ApiProblems.Conflict("Results were changed while saving. Preview the import again.");
        }

        var changed = rows.Where(r => r.Dto.Status is ImportStatus.New or ImportStatus.Update).Select(r => r.StageId!.Value).ToList();
        if (changed.Count > 0)
        {
            await live.ResultsChangedAsync(eventId, changed);
        }
        return TypedResults.Ok(saved);
    }

    /// <summary>
    /// Every team should have a result on every stage. For each stage that has any results so far, the teams that
    /// don't. Stages with no results at all aren't listed: they simply haven't been run or imported yet.
    /// </summary>
    static async Task<Results<Ok<List<MissingResultsDto>>, NotFound>> MissingResults(int eventId, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        var covered = (await db.Results
                .Where(r => r.Stage!.EventId == eventId)
                .Select(r => new { r.TeamId, r.StageId })
                .Distinct()
                .ToListAsync(ct))
            .Select(r => (r.TeamId, r.StageId))
            .ToHashSet();
        var stageIds = covered.Select(c => c.StageId).ToHashSet();
        var stages = await db.Stages.AsNoTracking().Where(s => s.EventId == eventId && stageIds.Contains(s.Id)).ToListAsync(ct);
        var teams = await db.Teams.Where(t => t.EventId == eventId).Select(t => new ResultChecker.TeamRef(t.Id, t.Name)).ToListAsync(ct);

        return TypedResults.Ok(ResultChecker.MissingResults(stages, teams, covered));
    }

    static string FormatForSheet(TimeSpan? time) => time is not { } t ? "" : t > TimeSpan.Zero ? RaceTime.Format(t) : t.ToString();

    static async Task<Results<Ok<ResultsSheetDto>, NotFound>> GetResultsSheet(int eventId, GreenBeltDbContext db, IResultsSheetReader sheets, CancellationToken ct)
    {
        var ev = await db.Events.Where(e => e.Id == eventId).Select(e => new { e.ResultsSheetUrl }).FirstOrDefaultAsync(ct);
        return ev is null ? TypedResults.NotFound() : TypedResults.Ok(new ResultsSheetDto(ev.ResultsSheetUrl, sheets.ServiceAccountEmail));
    }

    static async Task<Results<NoContent, NotFound, ValidationProblem>> SetResultsSheet(int eventId, ResultsSheetRequest request, GreenBeltDbContext db, CancellationToken ct)
    {
        var ev = await db.Events.FindAsync([eventId], ct);
        if (ev is null)
        {
            return TypedResults.NotFound();
        }

        var url = string.IsNullOrWhiteSpace(request.Url) ? null : request.Url.Trim();
        if (url is not null && !GoogleSheetUrl.TryParse(url, out _, out _))
        {
            return ApiProblems.Invalid("Url", "Paste the link from the browser's address bar while the sheet is open: https://docs.google.com/spreadsheets/d/...");
        }

        ev.ResultsSheetUrl = url;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    static async Task<Results<NoContent, NotFound, ValidationProblem>> SetResult(
        int stageId, int bibNumber, SetResultRequest request, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        var stage = await db.Stages.FindAsync([stageId], ct);
        if (stage is null)
        {
            return TypedResults.NotFound();
        }
        if (request.Time is { } time && (time <= TimeSpan.Zero || time >= TimeSpan.FromDays(1)))
        {
            return ApiProblems.Invalid("Time", "Enter a time between 0:00:01 and 23:59:59, or leave it blank if no time was taken.");
        }

        // No time (null) is allowed: the runner finished after the timekeepers left, and counts as the cutoff until a
        // time turns up. A runner who didn't finish has no time at all.
        var recorded = request.DidNotFinish ? null : request.Time;

        var bib = await db.Bibs.FirstOrDefaultAsync(b => b.EventId == stage.EventId && b.Number == bibNumber, ct);
        if (bib is null)
        {
            return ApiProblems.Invalid("BibNumber", $"Bib {bibNumber} isn't issued to any team.");
        }

        // The team's entry on this stage, if it has one. One runner per team per stage, as the import checks:
        // a teammate's result has to be removed first, but a "no runner" entry is simply replaced by the real time.
        var result = await db.Results
            .Include(r => r.Bib)
            .Include(r => r.Team)
            .FirstOrDefaultAsync(r => r.StageId == stageId && r.TeamId == bib.TeamId, ct);
        if (result?.Bib is { } other && other.Id != bib.Id)
        {
            return ApiProblems.Invalid("BibNumber", $"{result.Team!.Name} already has a result on this stage from bib {other.Number}. If this one is right, remove that result first.");
        }

        if (result is null)
        {
            db.Results.Add(new Result { StageId = stageId, TeamId = bib.TeamId, BibId = bib.Id, RecordedTime = recorded, DidNotFinish = request.DidNotFinish });
        }
        else
        {
            result.BibId = bib.Id;
            result.RecordedTime = recorded;
            result.DidNotFinish = request.DidNotFinish;
        }

        await db.SaveChangesAsync(ct);
        await live.ResultsChangedAsync(stage.EventId, [stageId]);
        return TypedResults.NoContent();
    }

    static async Task<Results<NoContent, NotFound>> DeleteResult(int stageId, int bibNumber, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        var deleted = await db.Results
            .Where(r => r.StageId == stageId && r.Bib!.Number == bibNumber)
            .ExecuteDeleteAsync(ct);
        if (deleted == 0)
        {
            return TypedResults.NotFound();
        }

        await live.ResultsChangedAsync(await db.Stages.Where(s => s.Id == stageId).Select(s => s.EventId).FirstAsync(ct), [stageId]);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Gives teams that had no runner on a stage an entry counted as the stage cutoff + 3 seconds, so they're placed in the
    /// standings rather than left out. Teams that already have an entry are left alone, so it's safe to repeat.
    /// </summary>
    static async Task<Results<Ok<NoRunnerResultDto>, NotFound, ValidationProblem>> AddNoRunner(
        int stageId, NoRunnerRequest request, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        var stage = await db.Stages.FindAsync([stageId], ct);
        if (stage is null)
        {
            return TypedResults.NotFound();
        }

        var teamIds = await db.Teams.Where(t => t.EventId == stage.EventId).Select(t => t.Id).ToListAsync(ct);
        var requested = request.TeamIds is { Count: > 0 } ids ? ids : teamIds;
        if (requested.Except(teamIds).Any())
        {
            return ApiProblems.Invalid("TeamIds", "Some of those teams aren't in this event.");
        }

        var withEntry = await db.Results.Where(r => r.StageId == stageId).Select(r => r.TeamId).ToListAsync(ct);
        var toAdd = requested.Except(withEntry).ToList();
        db.Results.AddRange(toAdd.Select(teamId => new Result { StageId = stageId, TeamId = teamId, BibId = null, RecordedTime = null }));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A result arrived for one of the teams meanwhile; the unique (stage, team) index refused the duplicate.
            return ApiProblems.Invalid("TeamIds", "Results changed while saving. Try again.");
        }

        if (toAdd.Count > 0)
        {
            await live.ResultsChangedAsync(stage.EventId, [stageId]);
        }
        return TypedResults.Ok(new NoRunnerResultDto(toAdd.Count));
    }

    /// <summary>Removes a team's entry on a stage, a runner's time or a "no runner" entry.</summary>
    static async Task<Results<NoContent, NotFound>> DeleteTeamResult(int stageId, int teamId, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        var deleted = await db.Results.Where(r => r.StageId == stageId && r.TeamId == teamId).ExecuteDeleteAsync(ct);
        if (deleted == 0)
        {
            return TypedResults.NotFound();
        }

        await live.ResultsChangedAsync(await db.Stages.Where(s => s.Id == stageId).Select(s => s.EventId).FirstAsync(ct), [stageId]);
        return TypedResults.NoContent();
    }
}
