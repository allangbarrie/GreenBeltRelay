using GreenBelt.Api.Auth;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Live;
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
        byEvent.MapPost("/copy", CopyStages).RequireAuthorization(Policies.Administrator);
        // Runners' names aren't public (only captains and administrators see a team's runners), so neither is this.
        byEvent.MapGet("/early-starters", ListEarlyStarters).RequireAuthorization(Policies.Administrator);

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
            .Select(s => new StageDto(s.Id, s.Number, s.Name, s.Day, s.Cutoff, s.IsMountainStage))
            .ToListAsync(ct));
    }

    /// <summary>Every stage of the event, each with the runners who declared an early start on it, by bib.</summary>
    static async Task<Results<Ok<List<StageEarlyStartersDto>>, NotFound>> ListEarlyStarters(int eventId, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        var stages = await db.Stages.Where(s => s.EventId == eventId).OrderBy(s => s.Number).ToListAsync(ct);
        var starters = await db.Runners
            .Where(r => r.Team!.EventId == eventId && (r.EarlyStartSaturdayStage != null || r.EarlyStartSundayStage != null))
            .Select(r => new
            {
                r.EarlyStartSaturdayStage,
                r.EarlyStartSundayStage,
                Starter = new EarlyStarterDto(r.Bib != null ? r.Bib.Number : null, r.FirstName + " " + r.LastName, r.Team!.Name),
            })
            .ToListAsync(ct);

        return TypedResults.Ok(stages
            .Select(s => new StageEarlyStartersDto(
                s.Id,
                s.Number,
                s.Name,
                s.Day,
                starters
                    .Where(x => x.EarlyStartSaturdayStage == s.Number || x.EarlyStartSundayStage == s.Number)
                    .Select(x => x.Starter)
                    .OrderBy(x => x.BibNumber ?? int.MaxValue)
                    .ToList()))
            .ToList());
    }

    static async Task<Results<Ok<StageDto>, NotFound>> GetStage(int stageId, GreenBeltDbContext db, CancellationToken ct) =>
        await db.Stages
            .Where(s => s.Id == stageId)
            .Select(s => new StageDto(s.Id, s.Number, s.Name, s.Day, s.Cutoff, s.IsMountainStage))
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
            Day = request.Day,
            Cutoff = request.Cutoff,
            IsMountainStage = request.IsMountainStage,
        };
        db.Stages.Add(entity);
        await db.SaveChangesAsync(ct);

        return TypedResults.CreatedAtRoute(
            new StageDto(entity.Id, entity.Number, entity.Name, entity.Day, entity.Cutoff, entity.IsMountainStage),
            nameof(GetStage),
            new { stageId = entity.Id });
    }

    /// <summary>
    /// Sets up a new year's stages from an earlier event: the route rarely changes, so this saves typing 22 stages.
    /// Only into an event with no stages yet, so it can't overwrite anything; edit any changes afterwards.
    /// </summary>
    static async Task<Results<Ok<List<StageDto>>, NotFound, ValidationProblem, ProblemHttpResult>> CopyStages(
        int eventId, CopyStagesRequest request, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }
        if (request.SourceEventId == eventId)
        {
            return ApiProblems.Invalid("SourceEventId", "Choose a different event to copy from.");
        }
        if (await db.Stages.AnyAsync(s => s.EventId == eventId, ct))
        {
            return ApiProblems.Conflict("This event already has stages. Edit them instead.");
        }

        var source = await db.Stages.AsNoTracking().Where(s => s.EventId == request.SourceEventId).OrderBy(s => s.Number).ToListAsync(ct);
        if (source.Count == 0)
        {
            return ApiProblems.Invalid("SourceEventId", "That event has no stages to copy.");
        }

        var copies = source.Select(s => new Stage
        {
            EventId = eventId,
            Number = s.Number,
            Name = s.Name,
            Day = s.Day,
            Cutoff = s.Cutoff,
            IsMountainStage = s.IsMountainStage,
        }).ToList();
        db.Stages.AddRange(copies);
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(copies.Select(s => new StageDto(s.Id, s.Number, s.Name, s.Day, s.Cutoff, s.IsMountainStage)).ToList());
    }

    static async Task<Results<NoContent, NotFound, ProblemHttpResult>> UpdateStage(
        int stageId, StageRequest request, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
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
        entity.Day = request.Day;
        entity.Cutoff = request.Cutoff;
        entity.IsMountainStage = request.IsMountainStage;
        await db.SaveChangesAsync(ct);
        await live.ResultsChangedAsync(entity.EventId, [stageId]); // a new cutoff changes counted times
        return TypedResults.NoContent();
    }

    static async Task<Results<NoContent, NotFound>> DeleteStage(int stageId, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        var eventId = await db.Stages.Where(s => s.Id == stageId).Select(s => (int?)s.EventId).FirstOrDefaultAsync(ct);
        if (eventId is null)
        {
            return TypedResults.NotFound();
        }

        await db.Stages.Where(s => s.Id == stageId).ExecuteDeleteAsync(ct);
        await live.ResultsChangedAsync(eventId.Value, [stageId]);
        return TypedResults.NoContent();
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
                r.TeamId,
                r.RecordedTime,
                r.DidNotFinish,
                NoRunner = r.BibId == null,
                BibNumber = (int?)r.Bib!.Number,
                Team = r.Team!.Name,
                Runner = db.Runners
                    .Where(x => r.BibId != null && x.BibId == r.BibId)
                    .Select(x => new { x.FirstName, x.LastName, x.CategoryId, Category = x.Category!.Name, EarlyStart = x.EarlyStartSaturdayStage == stage.Number || x.EarlyStartSundayStage == stage.Number })
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

        var penalties = await RaceQueries.PenaltiesAsync(db, stage.EventId, ct);

        // One entry per team, so the team identifies a row. A "no runner" entry counts as the cutoff + the event's penalty.
        var counted = rows.ToDictionary(
            r => r.TeamId,
            r =>
            {
                var early = r.Runner?.EarlyStart ?? false; // declared an early start on this stage
                return (Time: RaceTime.CountedTime(r.RecordedTime, stage.Cutoff, early, r.NoRunner, r.DidNotFinish, penalties), Early: early);
            });

        // Runners counting the same time (the cutoff, or the cutoff plus a penalty) are placed by the time they ran.
        var ranked = Ranking.Rank(rows, r => counted[r.TeamId].Time, r => r.Runner?.CategoryId, r => r.RecordedTime);

        var dto = new StageResultsDto(
            stage.Id,
            stage.Number,
            stage.Name,
            ranked.Select(x =>
            {
                var (time, early) = counted[x.Item.TeamId];
                return new StageResultRowDto(
                    x.Position,
                    x.Item.TeamId,
                    x.Item.BibNumber,
                    x.Item.NoRunner ? "No runner" : x.Item.Runner is { } r ? $"{r.FirstName} {r.LastName}" : "Unknown runner",
                    x.Item.Team,
                    x.Item.Runner?.Category,
                    x.CategoryPosition,
                    x.Item.RecordedTime,
                    time,
                    !early && !x.Item.NoRunner && !x.Item.DidNotFinish && time != x.Item.RecordedTime, // over the cutoff, or no time
                    early,
                    x.Item.NoRunner,
                    x.Item.DidNotFinish,
                    x.BehindLeader,
                    x.BehindCategoryLeader);
            }).ToList());

        return TypedResults.Ok(dto);
    }
}
