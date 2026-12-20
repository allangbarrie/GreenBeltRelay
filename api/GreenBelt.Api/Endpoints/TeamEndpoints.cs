using System.Security.Claims;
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

public static class TeamEndpoints
{
    public static void MapTeamEndpoints(this IEndpointRouteBuilder app)
    {
        var byEvent = app.MapGroup("/api/events/{eventId:int}/teams").WithTags("Teams");
        // Team list is public (team names appear in results). Creating and deleting teams is for administrators.
        // Viewing a team's runners and editing the team or its runners is for that team's captain or an administrator,
        // checked inside each endpoint with TeamAccess because it depends on which team it is.
        byEvent.MapGet("/", ListTeams).AllowAnonymous();
        byEvent.MapPost("/", CreateTeam).RequireAuthorization(Policies.Administrator);
        byEvent.MapPost("/import/preview", PreviewTeamList).RequireAuthorization(Policies.Administrator);
        byEvent.MapPost("/import", ImportTeamList).RequireAuthorization(Policies.Administrator);

        var single = app.MapGroup("/api/teams/{teamId:int}").WithTags("Teams");
        single.MapGet("/", GetTeam).WithName(nameof(GetTeam));
        single.MapPut("/", UpdateTeam);
        single.MapDelete("/", DeleteTeam).RequireAuthorization(Policies.Administrator);
        single.MapPost("/runners", CreateRunner).WithTags("Runners");
        single.MapPost("/bibs", TakeSpareBib).RequireAuthorization(Policies.Administrator);

        var runner = app.MapGroup("/api/runners/{runnerId:int}").WithTags("Runners");
        runner.MapPut("/", UpdateRunner);
        runner.MapDelete("/", DeleteRunner);
    }

    static async Task<Results<Ok<List<TeamSummaryDto>>, NotFound>> ListTeams(int eventId, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        // Projecting straight into the DTO lets EF write one SQL query with the aggregates in it,
        // instead of loading every bib and runner into memory.
        return TypedResults.Ok(await db.Teams
            .Where(t => t.EventId == eventId)
            .OrderBy(t => t.Name)
            .Select(t => new TeamSummaryDto(
                t.Id,
                t.Name,
                t.TeamCategoryId,
                t.TeamCategory!.Name,
                t.Bibs.Min(b => (int?)b.Number),
                t.Bibs.Max(b => (int?)b.Number),
                t.Runners.Count))
            .ToListAsync(ct));
    }

    static async Task<Results<Ok<TeamDetailDto>, NotFound, ForbidHttpResult>> GetTeam(int teamId, ClaimsPrincipal user, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Teams.AnyAsync(t => t.Id == teamId, ct))
        {
            return TypedResults.NotFound();
        }

        if (!await user.CanManageTeamAsync(teamId, db, ct))
        {
            return TypedResults.Forbid();
        }

        var team = await db.Teams
            .Where(t => t.Id == teamId)
            .Select(t => new
            {
                t.Id,
                t.EventId,
                t.Name,
                t.TeamCategoryId,
                TeamCategory = t.TeamCategory!,
                Members = t.Runners.Select(r => new TeamRules.Member(r.FirstName + " " + r.LastName, r.Category!.Name, r.Category.Sex, r.Category.MinimumAge)).ToList(),
                Bibs = t.Bibs.OrderBy(b => b.Number).Select(b => new { b.Id, b.Number }).ToList(),
                Runners = t.Runners
                    .OrderBy(r => r.LastName).ThenBy(r => r.FirstName)
                    .Select(r => new RunnerDto(r.Id, r.FirstName, r.LastName, r.CategoryId, r.Category!.Name, r.BibId, r.Bib != null ? r.Bib.Number : null, r.EarlyStartSaturdayStage, r.EarlyStartSundayStage))
                    .ToList(),
            })
            .AsSplitQuery()
            .FirstOrDefaultAsync(ct);

        if (team is null)
        {
            return TypedResults.NotFound();
        }

        var runnerByBib = team.Runners.Where(r => r.BibId is not null).ToDictionary(r => r.BibId!.Value, r => r.Id);
        var bibs = team.Bibs.Select(b => new BibDto(b.Id, b.Number, runnerByBib.TryGetValue(b.Id, out var rid) ? rid : null)).ToList();

        var warnings = TeamRules.Check(team.TeamCategory, team.Members);
        return TypedResults.Ok(new TeamDetailDto(team.Id, team.EventId, team.Name, team.TeamCategoryId, team.TeamCategory.Name, bibs, team.Runners, warnings));
    }

    /// <summary>Checks a list of teams and captains (CSV) without saving anything.</summary>
    static async Task<Results<Ok<TeamImportPreviewDto>, NotFound, ValidationProblem>> PreviewTeamList(
        int eventId, TeamListRequest request, TeamImporter importer, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        if (TooManyRows(request) is { } tooMany)
        {
            return tooMany;
        }

        return TypedResults.Ok(await importer.PreviewAsync(eventId, request.Text, ct));
    }

    /// <summary>
    /// Adds the new teams in a list, with their race numbers, and creates accounts for captains who don't have one.
    /// Rows with problems, and teams already in the event, are left out. No emails are sent: see POST /api/users/invites.
    /// </summary>
    static async Task<Results<Ok<TeamImportResultDto>, NotFound, ValidationProblem>> ImportTeamList(
        int eventId, TeamListRequest request, TeamImporter importer, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        if (TooManyRows(request) is { } tooMany)
        {
            return tooMany;
        }

        var result = await importer.SaveAsync(eventId, request.Text, ct);
        if (result.TeamsAdded > 0)
        {
            await live.ResultsChangedAsync(eventId); // the leaderboard lists every team
        }

        return TypedResults.Ok(result);
    }

    static ValidationProblem? TooManyRows(TeamListRequest request) =>
        TeamList.Parse(request.Text).Count > TeamImporter.MaxRows
            ? ApiProblems.Invalid(nameof(request.Text), $"That's more than {TeamImporter.MaxRows} teams. Check it's the right file.")
            : null;

    /// <summary>
    /// Moves a spare bib from another team in the event to this one: a club sometimes lends one of its teams a spare
    /// number from another of its teams. Results come from a bib's team, so only a bib nobody wears and nothing has
    /// been recorded under can move.
    /// </summary>
    static async Task<Results<NoContent, NotFound, ValidationProblem, ProblemHttpResult>> TakeSpareBib(
        int teamId, MoveBibRequest request, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == teamId, ct);
        if (team is null)
        {
            return TypedResults.NotFound();
        }

        var bib = await db.Bibs.Include(b => b.Team).FirstOrDefaultAsync(b => b.EventId == team.EventId && b.Number == request.Number, ct);
        if (bib is null)
        {
            return ApiProblems.Invalid(nameof(request.Number), $"Bib {request.Number} isn't issued to any team.");
        }
        if (bib.TeamId == teamId)
        {
            return ApiProblems.Invalid(nameof(request.Number), $"Bib {request.Number} is already {team.Name}'s.");
        }

        var wearer = await db.Runners.Where(r => r.BibId == bib.Id).Select(r => r.FirstName + " " + r.LastName).FirstOrDefaultAsync(ct);
        if (wearer is not null)
        {
            return ApiProblems.Conflict($"Bib {bib.Number} is {wearer}'s, on {bib.Team!.Name}. Take it off them first.");
        }
        if (await db.Results.AnyAsync(r => r.BibId == bib.Id, ct) || await db.ResultCorrections.AnyAsync(c => c.BibId == bib.Id, ct))
        {
            return ApiProblems.Conflict($"Bib {bib.Number} already has results for {bib.Team!.Name}, so it can't move.");
        }

        bib.TeamId = teamId;
        await db.SaveChangesAsync(ct);
        await live.ResultsChangedAsync(team.EventId); // the team list shows each team's numbers
        return TypedResults.NoContent();
    }

    /// <summary>Creates a team and its block of bib numbers together (the old app did this in a seeding script).</summary>
    static async Task<Results<CreatedAtRoute<TeamSummaryDto>, NotFound, ValidationProblem, ProblemHttpResult>> CreateTeam(
        int eventId, CreateTeamRequest request, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        var teamCategory = await db.TeamCategories.FindAsync([request.TeamCategoryId], ct);
        if (teamCategory is null)
        {
            return ApiProblems.Invalid(nameof(request.TeamCategoryId), "Unknown team category.");
        }

        if (await db.Teams.AnyAsync(t => t.EventId == eventId && t.Name == request.Name, ct))
        {
            return ApiProblems.Conflict($"A team called '{request.Name}' already exists.");
        }

        var lastBib = request.FirstBib + request.BibCount - 1;
        var clash = await db.Bibs
            .Where(b => b.EventId == eventId && b.Number >= request.FirstBib && b.Number <= lastBib)
            .OrderBy(b => b.Number)
            .Select(b => (int?)b.Number)
            .FirstOrDefaultAsync(ct);
        if (clash is not null)
        {
            return ApiProblems.Conflict($"Bib {clash} is already issued to another team.");
        }

        var team = new Team
        {
            EventId = eventId,
            Name = request.Name,
            TeamCategoryId = request.TeamCategoryId,
            Bibs = Enumerable.Range(request.FirstBib, request.BibCount)
                .Select(n => new Bib { EventId = eventId, Number = n })
                .ToList(),
        };
        db.Teams.Add(team);
        await db.SaveChangesAsync(ct); // team and bibs are inserted in one transaction

        return TypedResults.CreatedAtRoute(
            new TeamSummaryDto(team.Id, team.Name, team.TeamCategoryId, teamCategory.Name, request.FirstBib, lastBib, 0),
            nameof(GetTeam),
            new { teamId = team.Id });
    }

    static async Task<Results<NoContent, NotFound, ForbidHttpResult, ValidationProblem, ProblemHttpResult>> UpdateTeam(
        int teamId, UpdateTeamRequest request, ClaimsPrincipal user, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        var team = await db.Teams.FindAsync([teamId], ct);
        if (team is null)
        {
            return TypedResults.NotFound();
        }

        if (!await user.CanManageTeamAsync(teamId, db, ct))
        {
            return TypedResults.Forbid();
        }

        if (!await db.TeamCategories.AnyAsync(c => c.Id == request.TeamCategoryId, ct))
        {
            return ApiProblems.Invalid(nameof(request.TeamCategoryId), "Unknown team category.");
        }

        if (await db.Teams.AnyAsync(t => t.EventId == team.EventId && t.Name == request.Name && t.Id != teamId, ct))
        {
            return ApiProblems.Conflict($"A team called '{request.Name}' already exists.");
        }

        team.Name = request.Name;
        team.TeamCategoryId = request.TeamCategoryId;
        await db.SaveChangesAsync(ct);
        await live.ResultsChangedAsync(team.EventId); // team names and categories appear in results and standings
        return TypedResults.NoContent();
    }

    static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteTeam(int teamId, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Teams.AnyAsync(t => t.Id == teamId, ct))
        {
            return TypedResults.NotFound();
        }

        // Results are kept safe on purpose (the Result -> Bib relationship is Restrict).
        if (await db.Results.AnyAsync(r => r.TeamId == teamId, ct))
        {
            return ApiProblems.Conflict("This team has results recorded. Delete its results first.");
        }

        // Corrections the captain sent for stages the team has no result on; nothing else refers to them.
        await db.ResultCorrections.Where(c => c.TeamId == teamId).ExecuteDeleteAsync(ct);
        await db.Teams.Where(t => t.Id == teamId).ExecuteDeleteAsync(ct); // bibs and runners cascade
        return TypedResults.NoContent();
    }

    // ---- Runners ----

    static async Task<Results<Created<RunnerDto>, NotFound, ForbidHttpResult, ValidationProblem>> CreateRunner(
        int teamId, RunnerRequest request, ClaimsPrincipal user, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        if (!await db.Teams.AnyAsync(t => t.Id == teamId, ct))
        {
            return TypedResults.NotFound();
        }

        if (!await user.CanManageTeamAsync(teamId, db, ct))
        {
            return TypedResults.Forbid();
        }

        if (await ValidateRunner(request, teamId, runnerId: null, db, ct) is { } problem)
        {
            return problem;
        }

        var runner = new Runner
        {
            TeamId = teamId,
            FirstName = request.FirstName,
            LastName = request.LastName,
            CategoryId = request.CategoryId,
            BibId = request.BibId,
            EarlyStartSaturdayStage = request.EarlyStartSaturdayStage,
            EarlyStartSundayStage = request.EarlyStartSundayStage,
        };
        db.Runners.Add(runner);
        await db.SaveChangesAsync(ct);
        await NotifyAsync(live, db, teamId, ct); // the bib may already have results, which now show this runner

        var dto = await db.Runners
            .Where(r => r.Id == runner.Id)
            .Select(r => new RunnerDto(r.Id, r.FirstName, r.LastName, r.CategoryId, r.Category!.Name, r.BibId, r.Bib != null ? r.Bib.Number : null, r.EarlyStartSaturdayStage, r.EarlyStartSundayStage))
            .FirstAsync(ct);
        return TypedResults.Created($"/api/teams/{teamId}", dto);
    }

    static async Task<Results<NoContent, NotFound, ForbidHttpResult, ValidationProblem>> UpdateRunner(
        int runnerId, RunnerRequest request, ClaimsPrincipal user, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        var runner = await db.Runners.FindAsync([runnerId], ct);
        if (runner is null)
        {
            return TypedResults.NotFound();
        }

        // The team comes from the database, never from the request, so a captain can't move a runner into
        // (or edit a runner from) someone else's team by sending a different id.
        if (!await user.CanManageTeamAsync(runner.TeamId, db, ct))
        {
            return TypedResults.Forbid();
        }

        if (await ValidateRunner(request, runner.TeamId, runnerId, db, ct) is { } problem)
        {
            return problem;
        }

        runner.FirstName = request.FirstName;
        runner.LastName = request.LastName;
        runner.CategoryId = request.CategoryId;
        runner.BibId = request.BibId;
        runner.EarlyStartSaturdayStage = request.EarlyStartSaturdayStage;
        runner.EarlyStartSundayStage = request.EarlyStartSundayStage;
        await db.SaveChangesAsync(ct);
        await NotifyAsync(live, db, runner.TeamId, ct); // name, category and early starts all affect results
        return TypedResults.NoContent();
    }

    static async Task<Results<NoContent, NotFound, ForbidHttpResult>> DeleteRunner(
        int runnerId, ClaimsPrincipal user, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        var teamId = await db.Runners.Where(r => r.Id == runnerId).Select(r => (int?)r.TeamId).FirstOrDefaultAsync(ct);
        if (teamId is null)
        {
            return TypedResults.NotFound();
        }

        if (!await user.CanManageTeamAsync(teamId.Value, db, ct))
        {
            return TypedResults.Forbid();
        }

        await db.Runners.Where(r => r.Id == runnerId).ExecuteDeleteAsync(ct);
        await NotifyAsync(live, db, teamId.Value, ct);
        return TypedResults.NoContent();
    }

    /// <summary>Tells open results pages that a team's runners changed. Which stages isn't worth working out: all of them.</summary>
    static async Task NotifyAsync(ResultsNotifier live, GreenBeltDbContext db, int teamId, CancellationToken ct)
    {
        var eventId = await db.Teams.Where(t => t.Id == teamId).Select(t => t.EventId).FirstAsync(ct);
        await live.ResultsChangedAsync(eventId);
    }

    /// <summary>Business rules that need the database, so they can't be expressed as attributes on the DTO.</summary>
    static async Task<ValidationProblem?> ValidateRunner(RunnerRequest request, int teamId, int? runnerId, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId, ct))
        {
            return ApiProblems.Invalid(nameof(request.CategoryId), "Unknown category.");
        }

        if (request.BibId is int bibId)
        {
            if (!await db.Bibs.AnyAsync(b => b.Id == bibId && b.TeamId == teamId, ct))
            {
                return ApiProblems.Invalid(nameof(request.BibId), "That bib doesn't belong to this team.");
            }

            if (await db.Runners.AnyAsync(r => r.BibId == bibId && r.Id != runnerId, ct))
            {
                return ApiProblems.Invalid(nameof(request.BibId), "That bib is already assigned to another runner.");
            }
        }

        // An early start names a stage of the event on the right day.
        foreach (var (field, stageNumber, day) in new[]
                 {
                     (nameof(request.EarlyStartSaturdayStage), request.EarlyStartSaturdayStage, RaceDay.Saturday),
                     (nameof(request.EarlyStartSundayStage), request.EarlyStartSundayStage, RaceDay.Sunday),
                 })
        {
            if (stageNumber is int number
                && !await db.Stages.AnyAsync(s => s.Event!.Teams.Any(t => t.Id == teamId) && s.Number == number && s.Day == day, ct))
            {
                return ApiProblems.Invalid(field, $"Stage {number} isn't a {day} stage of this event.");
            }
        }

        return null;
    }
}
