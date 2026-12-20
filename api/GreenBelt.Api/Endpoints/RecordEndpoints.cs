using GreenBelt.Api.Auth;
using GreenBelt.Api.Contracts;
using GreenBelt.Data;
using GreenBelt.Domain.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

/// <summary>
/// Course records per stage and runner category. They span every year, so a record is identified by
/// (stage number, category) rather than by one event's stage.
/// </summary>
public static class RecordEndpoints
{
    public static void MapRecordEndpoints(this IEndpointRouteBuilder app)
    {
        // Course records are for the organisers only.
        var records = app.MapGroup("/api/records").WithTags("Records").RequireAuthorization(Policies.Administrator);
        records.MapGet("/", ListRecords);

        // Same upsert shape as results: PUT sets "the record for stage N in category C", creating or replacing it.
        var single = records.MapGroup("/{stageNumber:int}/{categoryId:int}");
        single.MapPut("/", SetRecord);
        single.MapDelete("/", DeleteRecord);

        app.MapGet("/api/events/{eventId:int}/record-breakers", RecordBreakers)
            .WithTags("Records")
            .RequireAuthorization(Policies.Administrator);
    }

    static async Task<Ok<List<RecordDto>>> ListRecords(GreenBeltDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await db.StageRecords
            .OrderBy(r => r.StageNumber).ThenBy(r => r.CategoryId)
            .Select(r => new RecordDto(r.StageNumber, r.CategoryId, r.Category!.Name, r.Category.Sex, r.Time, r.Holder, r.Year))
            .ToListAsync(ct));

    static async Task<Results<NoContent, ValidationProblem>> SetRecord(
        int stageNumber, int categoryId, RecordRequest request, GreenBeltDbContext db, CancellationToken ct)
    {
        if (stageNumber is < 1 or > 50)
        {
            return ApiProblems.Invalid("StageNumber", "Stage numbers run from 1 to 50.");
        }
        if (!await db.Categories.AnyAsync(c => c.Id == categoryId, ct))
        {
            return ApiProblems.Invalid("CategoryId", "Choose a runner category.");
        }
        if (request.Time <= TimeSpan.Zero || request.Time >= TimeSpan.FromDays(1))
        {
            return ApiProblems.Invalid("Time", "Enter a time between 0:00:01 and 23:59:59.");
        }

        var record = await db.StageRecords.FirstOrDefaultAsync(r => r.StageNumber == stageNumber && r.CategoryId == categoryId, ct);
        if (record is null)
        {
            record = new StageRecord { StageNumber = stageNumber, CategoryId = categoryId };
            db.StageRecords.Add(record);
        }

        record.Time = request.Time;
        record.Holder = string.IsNullOrWhiteSpace(request.Holder) ? null : request.Holder.Trim();
        record.Year = request.Year;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    static async Task<Results<NoContent, NotFound>> DeleteRecord(int stageNumber, int categoryId, GreenBeltDbContext db, CancellationToken ct)
    {
        var deleted = await db.StageRecords.Where(r => r.StageNumber == stageNumber && r.CategoryId == categoryId).ExecuteDeleteAsync(ct);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    /// <summary>
    /// This year's results that beat a course record, for an administrator to check and accept.
    /// Only the fastest per stage and category is listed: that's the one that would become the record.
    /// Early starters are left out, because they time themselves, and so are runners who didn't finish.
    /// </summary>
    static async Task<Results<Ok<List<RecordBreakerDto>>, NotFound>> RecordBreakers(int eventId, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        var categories = await db.Categories.ToDictionaryAsync(c => c.Id, ct);
        var records = await db.StageRecords.ToDictionaryAsync(r => (r.StageNumber, r.CategoryId), ct);
        var stageNames = await db.Stages.Where(s => s.EventId == eventId).ToDictionaryAsync(s => s.Number, s => s.Name, ct);
        var teamNames = await db.Teams.Where(t => t.EventId == eventId).ToDictionaryAsync(t => t.Id, t => t.Name, ct);

        // The overall record for a stage is the fastest record in any category of the same sex. The old app used the
        // Senior Men and Senior Women records, and worked out sex from the category id, which misfiled V55 and V65 men.
        var overall = records.Values
            .GroupBy(r => (r.StageNumber, categories[r.CategoryId].Sex))
            .ToDictionary(g => g.Key, g => g.Min(r => r.Time));

        var results = await RaceQueries.CountedResultsAsync(db, eventId, ct);
        var breakers = results
            .Where(r => r.CategoryId is not null && r.BibNumber is not null && r.Recorded is not null && !r.EarlyStart && !r.DidNotFinish)
            .Where(r => records.TryGetValue((r.StageNumber, r.CategoryId!.Value), out var record) && r.Recorded < record.Time)
            .GroupBy(r => (r.StageNumber, r.CategoryId!.Value))
            .Select(g => g.MinBy(r => r.Recorded)!)
            .OrderBy(r => r.StageNumber).ThenBy(r => r.CategoryId)
            .Select(r =>
            {
                var category = categories[r.CategoryId!.Value];
                var record = records[(r.StageNumber, category.Id)];
                return new RecordBreakerDto(
                    r.StageNumber,
                    stageNames.GetValueOrDefault(r.StageNumber, ""),
                    r.BibNumber!.Value,
                    r.Runner!,
                    teamNames.GetValueOrDefault(r.TeamId, ""),
                    category.Id,
                    category.Name,
                    r.Recorded!.Value,
                    record.Time,
                    record.Holder,
                    record.Year,
                    r.Recorded < overall[(r.StageNumber, category.Sex)]);
            })
            .ToList();

        return TypedResults.Ok(breakers);
    }
}
