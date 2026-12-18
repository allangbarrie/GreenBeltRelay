using System.Security.Claims;
using GreenBelt.Data;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Auth;

/// <summary>
/// Resource-based authorization: whether a user may manage a particular team depends on data
/// (is this user that team's captain?), so it can't be a fixed role policy on the endpoint.
/// The old app skipped this check on several captain actions, so any captain could edit any team.
/// </summary>
public static class TeamAccess
{
    public static string? UserId(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier);

    public static async Task<bool> CanManageTeamAsync(this ClaimsPrincipal user, int teamId, GreenBeltDbContext db, CancellationToken ct)
    {
        if (user.IsInRole(Roles.Administrator))
        {
            return true;
        }

        var userId = user.UserId();
        return userId is not null
            && user.IsInRole(Roles.Captain)
            && await db.Teams.AnyAsync(t => t.Id == teamId && t.CaptainUserId == userId, ct);
    }
}
