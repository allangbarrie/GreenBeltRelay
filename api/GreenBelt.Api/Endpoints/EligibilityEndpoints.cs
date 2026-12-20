using GreenBelt.Api.Auth;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Live;
using GreenBelt.Data;
using GreenBelt.Domain;
using GreenBelt.Domain.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

/// <summary>
/// The organisers' side of the eligibility rule (<see cref="TeamEligibility"/>). Did-not-finish and no-runner entries
/// rule a team out on their own; substitutions are listed here for the organisers to allow (a runner was injured) or
/// not, and they can rule any team out for another reason.
/// </summary>
public static class EligibilityEndpoints
{
    public static void MapEligibilityEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/events/{eventId:int}/eligibility", ListEligibility)
            .WithTags("Eligibility")
            .RequireAuthorization(Policies.Administrator);
        app.MapPut("/api/teams/{teamId:int}/eligibility", DecideEligibility)
            .WithTags("Eligibility")
            .RequireAuthorization(Policies.Administrator);
    }

    /// <summary>
    /// Every team with something to check or a decision, in team order, from all the results so far.
    /// </summary>
    static async Task<Results<Ok<List<TeamEligibilityDto>>, NotFound>> ListEligibility(
        int eventId, GreenBeltDbContext db, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId, ct))
        {
            return TypedResults.NotFound();
        }

        var results = await RaceQueries.CountedResultsAsync(db, eventId, ct);
        var lastStage = results.Count == 0 ? 0 : results.Max(r => r.StageNumber);
        var checks = await RaceQueries.EligibilityChecksAsync(db, eventId, results, lastStage, ct);

        var teams = await db.Teams
            .Where(t => t.EventId == eventId)
            .OrderBy(t => t.Id)
            .Select(t => new { t.Id, t.Name, Category = t.TeamCategory!.Name, t.EligibilityDecision, t.EligibilityNote })
            .ToListAsync(ct);

        return TypedResults.Ok(teams
            .Where(t => checks.ContainsKey(t.Id) || t.EligibilityDecision != EligibilityDecision.None)
            .Select(t =>
            {
                var check = checks.GetValueOrDefault(t.Id, EligibilityCheck.Clear);
                return new TeamEligibilityDto(
                    t.Id,
                    t.Name,
                    t.Category,
                    check.Out,
                    check.ToDecide,
                    t.EligibilityDecision,
                    t.EligibilityNote,
                    TeamEligibility.NotEligibleReason(check, t.EligibilityDecision, t.EligibilityNote));
            })
            .ToList());
    }

    /// <summary>
    /// Records the organisers' decision: Allowed (the team's substitutions are fine), NotEligible (with the reason the
    /// public pages show), or None to take a decision back.
    /// </summary>
    static async Task<Results<NoContent, NotFound, ValidationProblem>> DecideEligibility(
        int teamId, EligibilityDecisionRequest request, GreenBeltDbContext db, ResultsNotifier live, CancellationToken ct)
    {
        var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == teamId, ct);
        if (team is null)
        {
            return TypedResults.NotFound();
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (request.Decision == EligibilityDecision.NotEligible && note is null)
        {
            return ApiProblems.Invalid(nameof(request.Note), "Give the reason: it's shown with the team's results.");
        }

        team.EligibilityDecision = request.Decision;
        team.EligibilityNote = request.Decision == EligibilityDecision.None ? null : note;
        await db.SaveChangesAsync(ct);

        // The leaderboard and team pages show the change.
        await live.ResultsChangedAsync(team.EventId);
        return TypedResults.NoContent();
    }
}
