using GreenBelt.Api.Auth;
using GreenBelt.Api.Contracts;
using GreenBelt.Data;
using GreenBelt.Domain.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

public static class EventEndpoints
{
    public static void MapEventEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/events").WithTags("Events");

        // Anyone can read; only administrators can change.
        group.MapGet("/", ListEvents).AllowAnonymous();
        group.MapGet("/{eventId:int}", GetEvent).WithName(nameof(GetEvent)).AllowAnonymous();
        group.MapPost("/", CreateEvent).RequireAuthorization(Policies.Administrator);
        group.MapPut("/{eventId:int}", UpdateEvent).RequireAuthorization(Policies.Administrator);
        group.MapDelete("/{eventId:int}", DeleteEvent).RequireAuthorization(Policies.Administrator);
    }

    // Newest first, so the React app can treat the first event as "this year's".
    static async Task<Ok<List<EventDto>>> ListEvents(GreenBeltDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await db.Events
            .OrderByDescending(e => e.Year)
            .Select(e => new EventDto(e.Id, e.Name, e.Year, e.StartDate))
            .ToListAsync(ct));

    static async Task<Results<Ok<EventDto>, NotFound>> GetEvent(int eventId, GreenBeltDbContext db, CancellationToken ct) =>
        await db.Events
            .Where(e => e.Id == eventId)
            .Select(e => new EventDto(e.Id, e.Name, e.Year, e.StartDate))
            .FirstOrDefaultAsync(ct) is { } dto
            ? TypedResults.Ok(dto)
            : TypedResults.NotFound();

    static async Task<Results<CreatedAtRoute<EventDto>, ProblemHttpResult>> CreateEvent(EventRequest request, GreenBeltDbContext db, CancellationToken ct)
    {
        if (await db.Events.AnyAsync(e => e.Year == request.Year, ct))
        {
            return ApiProblems.Conflict($"An event for {request.Year} already exists.");
        }

        var entity = new Event { Name = request.Name, Year = request.Year, StartDate = request.StartDate };
        db.Events.Add(entity);
        await db.SaveChangesAsync(ct);

        // 201 Created with a Location header pointing at GET /api/events/{id}: the REST convention for creates.
        return TypedResults.CreatedAtRoute(
            new EventDto(entity.Id, entity.Name, entity.Year, entity.StartDate),
            nameof(GetEvent),
            new { eventId = entity.Id });
    }

    static async Task<Results<NoContent, NotFound, ProblemHttpResult>> UpdateEvent(int eventId, EventRequest request, GreenBeltDbContext db, CancellationToken ct)
    {
        var entity = await db.Events.FindAsync([eventId], ct);
        if (entity is null)
        {
            return TypedResults.NotFound();
        }

        if (await db.Events.AnyAsync(e => e.Year == request.Year && e.Id != eventId, ct))
        {
            return ApiProblems.Conflict($"An event for {request.Year} already exists.");
        }

        entity.Name = request.Name;
        entity.Year = request.Year;
        entity.StartDate = request.StartDate;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    static async Task<Results<NoContent, NotFound>> DeleteEvent(int eventId, GreenBeltDbContext db, CancellationToken ct)
    {
        // ExecuteDeleteAsync runs a single DELETE in the database; SQL Server's cascades remove the
        // event's stages, results, teams, bibs and runners in the same statement.
        var deleted = await db.Events.Where(e => e.Id == eventId).ExecuteDeleteAsync(ct);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }
}
