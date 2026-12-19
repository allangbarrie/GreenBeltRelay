using System.Text.RegularExpressions;
using GreenBelt.Api.Auth;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Usage;
using GreenBelt.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

/// <summary>Spectator numbers: how many people use the public results pages. See Usage/UsageTracker.cs.</summary>
public static partial class UsageEndpoints
{
    public static void MapUsageEndpoints(this IEndpointRouteBuilder app)
    {
        var usage = app.MapGroup("/api/usage").WithTags("Usage");

        // The React app switches pages without asking the server for them, so it says when a page opens.
        usage.MapPost("/views", PageViewed).AllowAnonymous();
        usage.MapGet("/", GetUsage).RequireAuthorization(Policies.Administrator);
    }

    static Results<NoContent, ValidationProblem> PageViewed(PageViewRequest request, HttpContext http, UsageTracker usage)
    {
        if (!CountedPage().IsMatch(request.Path))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(PageViewRequest.Path)] = ["Only the results, captains' and privacy pages are counted."],
            });
        }

        // Spectators and captains count; organisers checking the results don't.
        if (!http.User.IsInRole(Roles.Administrator))
        {
            usage.PageViewed(request.Path, VisitorKey(http));
        }
        return TypedResults.NoContent();
    }

    /// <summary>
    /// The network address and user agent, which the tracker only ever scrambles. In Azure the app sits behind
    /// App Service's front end, which passes the browser's address on in X-Forwarded-For. It adds that address to
    /// the end of the list, after anything the browser sent itself, so the last entry is the one to trust: reading
    /// the first would let anyone invent new visitors.
    /// </summary>
    static string VisitorKey(HttpContext http)
    {
        var forwarded = http.Request.Headers["X-Forwarded-For"].ToString();
        var address = forwarded.Length > 0 ? forwarded.Split(',')[^1].Trim() : http.Connection.RemoteIpAddress?.ToString();
        return $"{address}|{http.Request.Headers.UserAgent}";
    }

    static async Task<Ok<UsageDto>> GetUsage(GreenBeltDbContext db, UsageTracker usage, CancellationToken ct, int days = 30)
    {
        // Include the last minute's counts, which haven't been saved yet.
        await usage.SaveAsync(db, ct);

        var recent = await db.UsageDays
            .Where(d => d.PageViews > 0 || d.PeakWatching > 0)
            .OrderByDescending(d => d.Date)
            .Take(Math.Clamp(days, 1, 366))
            .ToListAsync(ct);
        var dates = recent.Select(d => d.Date).ToList();
        var pages = await db.PageViewCounts.Where(p => dates.Contains(p.Date)).ToListAsync(ct);

        // Stage pages are named after the stage, so the page list reads "Stage 4: Hilly Bit" rather than "/stages/12".
        var stageIds = pages.Select(p => StagePage().Match(p.Path)).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).Distinct().ToList();
        var stages = await db.Stages
            .Where(s => stageIds.Contains(s.Id))
            .Select(s => new { s.Id, s.Number, s.Name, s.Event!.Year })
            .ToDictionaryAsync(s => s.Id, ct);

        // Likewise team pages: "Team: Hilltop Harriers" rather than "/teams/3/results", and captains' pages
        // (counted together as /teams/3) "Captain pages: Hilltop Harriers".
        var teamIds = pages.Select(p => TeamPage().Match(p.Path)).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).Distinct().ToList();
        var teams = await db.Teams
            .Where(t => teamIds.Contains(t.Id))
            .Select(t => new { t.Id, t.Name, t.Event!.Year })
            .ToDictionaryAsync(t => t.Id, ct);

        string Label(string path)
        {
            var stage = StagePage().Match(path);
            if (stage.Success)
            {
                return stages.TryGetValue(int.Parse(stage.Groups[1].Value), out var s) ? $"Stage {s.Number}: {s.Name} ({s.Year})" : "A deleted stage";
            }

            var team = TeamPage().Match(path);
            if (team.Success)
            {
                var prefix = team.Groups[2].Success ? "Team" : "Captain pages";
                return teams.TryGetValue(int.Parse(team.Groups[1].Value), out var t) ? $"{prefix}: {t.Name} ({t.Year})" : "A deleted team";
            }
            return path switch
            {
                "/" => "Results (home page)",
                "/leaderboard" => "Leaderboard",
                "/mountains" => "Mountains",
                "/records" => "Records",
                "/teams" => "Teams",
                "/privacy" => "Privacy and cookies",
                _ => path,
            };
        }

        return TypedResults.Ok(new UsageDto(
            usage.Watching,
            recent.Select(d => new UsageDayDto(
                d.Date,
                d.Visitors,
                d.PageViews,
                d.PeakWatching,
                pages.Where(p => p.Date == d.Date)
                    .OrderByDescending(p => p.Views).ThenBy(p => p.Path)
                    .Select(p => new PageViewsDto(p.Path, Label(p.Path), p.Views))
                    .ToList()))
                .ToList()));
    }

    /// <summary>
    /// The pages counted, and nothing else: the public pages, the privacy page, and captains' pages for a team (all
    /// counted as /teams/{id}; the React app sends that for any of them). Admin and sign-in pages aren't counted.
    /// </summary>
    [GeneratedRegex(@"^/(stages/\d{1,9}|teams/\d{1,9}(/results)?|leaderboard|mountains|records|teams|privacy)?$")]
    private static partial Regex CountedPage();

    [GeneratedRegex(@"^/stages/(\d{1,9})$")]
    private static partial Regex StagePage();

    [GeneratedRegex(@"^/teams/(\d{1,9})(/results)?$")]
    private static partial Regex TeamPage();
}
