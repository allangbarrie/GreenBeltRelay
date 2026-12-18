using GreenBelt.Api.Auth;
using GreenBelt.Api.Contracts;
using GreenBelt.Data;
using GreenBelt.Domain;
using GreenBelt.Domain.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

public static class StageEndpoints
{
    // REST shape used throughout the API: a collection lives under its parent
    // (/api/events/{eventId}/stages) because that's how you list and create items,
    // while a single item has its own short URL (/api/stages/{stageId}) because its id is enough to find it.
    public static void MapStageEndpoints(this IEndpointRouteBuilder app)
    {
        var byEvent = app.MapGroup("/api/events/{eventId:int}/stages").WithTags("Stages");
        byEvent.MapGet("/", ListStages).AllowAnonymous();
        byEvent.MapPost("/", CreateStage).RequireAuthorization(Policies.Administrator);

        var single = app.MapGroup("/api/stages/{stageId:int}").WithTags("Stages");
        single.MapGet("/", GetStage).WithName(nameof(GetStage)).AllowAnonymous();
        single.MapPut("/", UpdateStage).RequireAuthorization(Policies.Administrator);
        single.MapDelete("/", DeleteStage).RequireAuthorization(Policies.Administrator);
        single.MapGet("/results", GetStageResults).WithTags("Results").AllowAnonymous();
    }

    static async Task<Results<Ok<List<StageDto>>, NotFound>> ListStages(int eventId, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(await db.Stages
            .Where(s => s.EventId == eventId)
            .OrderBy(s => s.Number)
            .Select(s => new StageDto(s.Id, s.Number, s.Name, s.Cutoff, s.IsMountainStage))
            .ToListAsync(ct));
    }

    static async Task<Results<Ok<StageDto>, NotFound>> GetStage(int stageId, GreenBeltDbContext db, CancellationToken ct) =>
        await db.Stages
            .Where(s => s.Id == stageId)
            .Select(s => new StageDto(s.Id, s.Number, s.Name, s.Cutoff, s.IsMountainStage))
            .FirstOrDefaultAsync(ct) is { } dto
            ? TypedResults.Ok(dto)
            : TypedResults.NotFound();

    static async Task<Results<CreatedAtRoute<StageDto>, NotFound, ProblemHttpResult>> CreateStage(int eventId, StageRequest request, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        if (await db.Stages.AnyAsync(s => s.EventId == eventId && s.Number == request.Number, ct))
        {
            return ApiProblems.Conflict($"Stage {request.Number} already exists for this event.");
        }

        var entity = new Stage
        {
            EventId = eventId,
            Number = request.Number,
            Name = request.Name,
            Cutoff = request.Cutoff,
            IsMountainStage = request.IsMountainStage,
        };
        db.Stages.Add(entity);
        await db.SaveChangesAsync(ct);

        return TypedResults.CreatedAtRoute(
            new StageDto(entity.Id, entity.Number, entity.Name, entity.Cutoff, entity.IsMountainStage),
            nameof(GetStage),
            new { stageId = entity.Id });
    }

    static async Task<Results<NoContent, NotFound, ProblemHttpResult>> UpdateStage(int stageId, StageRequest request, GreenBeltDbContext db, CancellationToken ct)
    {
        var entity = await db.Stages.FindAsync([stageId], ct);
        if (entity is null)
        {
            return TypedResults.NotFound();
        }

        if (await db.Stages.AnyAsync(s => s.EventId == entity.EventId && s.Number == request.Number && s.Id != stageId, ct))
        {
            return ApiProblems.Conflict($"Stage {request.Number} already exists for this event.");
        }

        entity.Number = request.Number;
        entity.Name = request.Name;
        entity.Cutoff = request.Cutoff;
        entity.IsMountainStage = request.IsMountainStage;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    static async Task<Results<NoContent, NotFound>> DeleteStage(int stageId, GreenBeltDbContext db, CancellationToken ct)
    {
        var deleted = await db.Stages.Where(s => s.Id == stageId).ExecuteDeleteAsync(ct);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    /// <summary>
    /// Public stage results. One database query fetches every row (the old app ran one query per result),
    /// then the shared Ranking rules work out positions in memory.
    /// </summary>
    static async Task<Results<Ok<StageResultsDto>, NotFound>> GetStageResults(int stageId, GreenBeltDbContext db, CancellationToken ct)
    {
        var stage = await db.Stages.AsNoTracking().FirstOrDefaultAsync(s => s.Id == stageId, ct);
        if (stage is null)
        {
            return TypedResults.NotFound();
        }

        var rows = await db.Results
            .Where(r => r.StageId == stageId)
            .Select(r => new
            {
                r.RecordedTime,
                BibNumber = r.Bib!.Number,
                Team = r.Bib.Team!.Name,
                Runner = db.Runners
                    .Where(x => x.BibId == r.BibId)
                    .Select(x => new { x.FirstName, x.LastName, x.CategoryId, Category = x.Category!.Name })
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

        var ranked = Ranking.Rank(
            rows,
            r => RaceTime.ApplyCutoff(r.RecordedTime, stage.Cutoff),
            r => r.Runner?.CategoryId);

        var dto = new StageResultsDto(
            stage.Id,
            stage.Number,
            stage.Name,
            ranked.Select(x =>
            {
                var counted = RaceTime.ApplyCutoff(x.Item.RecordedTime, stage.Cutoff);
                return new StageResultRowDto(
                    x.Position,
                    x.Item.BibNumber,
                    x.Item.Runner is { } r ? $"{r.FirstName} {r.LastName}" : "Unknown runner",
                    x.Item.Team,
                    x.Item.Runner?.Category,
                    x.CategoryPosition,
                    x.Item.RecordedTime,
                    counted,
                    counted != x.Item.RecordedTime,
                    x.BehindLeader,
                    x.BehindCategoryLeader);
            }).ToList());

        return TypedResults.Ok(dto);
    }
}
