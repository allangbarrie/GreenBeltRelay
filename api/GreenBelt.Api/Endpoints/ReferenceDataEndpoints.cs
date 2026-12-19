using GreenBelt.Api.Contracts;
using GreenBelt.Data;
using GreenBelt.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

/// <summary>Lookup lists used to fill drop-downs. Read-only: the values are seeded by a migration.</summary>
public static class ReferenceDataEndpoints
{
    public static void MapReferenceDataEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").WithTags("Reference data").AllowAnonymous();

        group.MapGet("/categories", async Task<Ok<List<CategoryDto>>> (GreenBeltDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await db.Categories
                .OrderBy(c => c.Id)
                .Select(c => new CategoryDto(c.Id, c.Name, c.Sex.ToString()))
                .ToListAsync(ct)));

        group.MapGet("/team-categories", async Task<Ok<List<TeamCategoryDto>>> (GreenBeltDbContext db, CancellationToken ct) =>
            TypedResults.Ok((await db.TeamCategories
                .OrderBy(c => c.Id)
                .ToListAsync(ct))
                .Select(c => new TeamCategoryDto(c.Id, c.Name, TeamRules.Describe(c)))
                .ToList()));
    }
}
