using System.Text;
using GreenBelt.Api.Auth;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Email;
using GreenBelt.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

/// <summary>Account management for administrators: create captains and admins, change roles, reset passwords, assign captains.</summary>
public static class UserEndpoints
{
    public static void MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var users = app.MapGroup("/api/users")
            .WithTags("Users")
            .RequireAuthorization(Policies.Administrator); // every endpoint in the group

        users.MapGet("/", ListUsers);
        users.MapPost("/", CreateUser);
        users.MapPut("/{userId}/role", SetRole);
        users.MapPut("/{userId}/password", SetPassword);
        users.MapDelete("/{userId}", DeleteUser);
        users.MapPost("/invites", SendInvites);

        app.MapPut("/api/teams/{teamId:int}/captain", SetCaptain)
            .WithTags("Teams")
            .RequireAuthorization(Policies.Administrator);
    }

    static async Task<Ok<List<UserDto>>> ListUsers(GreenBeltDbContext db, CancellationToken ct)
    {
        // One query for users and their roles via the Identity join table, instead of GetRolesAsync per user.
        var users = await db.Users
            .OrderBy(u => u.Email)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.LockoutEnd,
                HasPassword = u.PasswordHash != null,
                u.InvitedAt,
                Roles = db.UserRoles.Where(ur => ur.UserId == u.Id)
                    .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name!)
                    .ToList(),
                Teams = db.Teams.Where(t => t.CaptainUserId == u.Id)
                    .OrderBy(t => t.Name)
                    .Select(t => new MyTeamDto(t.Id, t.Name, t.EventId))
                    .ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(ct);

        var now = DateTimeOffset.UtcNow;
        return TypedResults.Ok(users
            .Select(u => new UserDto(u.Id, u.Email ?? "", u.Roles, u.Teams, u.LockoutEnd > now, u.HasPassword, u.InvitedAt))
            .ToList());
    }

    /// <summary>
    /// Emails a "choose your password" link to captains added from a team list: the accounts asked for, or every
    /// captain with no password who hasn't been invited yet. Accounts that already have a password are skipped.
    /// Sending again to someone already invited is fine: the new link replaces the old one.
    /// </summary>
    static async Task<Ok<SendInvitesDto>> SendInvites(
        SendInvitesRequest request, GreenBeltDbContext db, UserManager<AppUser> userManager, IEmailTransport email, AccountEmails emails,
        TimeProvider clock, CancellationToken ct)
    {
        var captainRoleId = await db.Roles.Where(r => r.Name == Roles.Captain).Select(r => r.Id).FirstAsync(ct);
        var query = request.UserIds is { Count: > 0 } ids
            ? db.Users.Where(u => ids.Contains(u.Id))
            : db.Users.Where(u => u.PasswordHash == null && u.InvitedAt == null && db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == captainRoleId));
        var chosen = await query.ToListAsync(ct);

        var sent = 0;
        foreach (var user in chosen.Where(u => u.PasswordHash is null))
        {
            var teams = await db.Teams.Where(t => t.CaptainUserId == user.Id).OrderBy(t => t.Name).Select(t => t.Name).ToListAsync(ct);
            // The same kind of code POST /api/auth/forgotPassword sends, so the React app's reset page accepts it.
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            await email.SendAsync(user.Email!, emails.CaptainInvite(user.Email!, code, teams), ct);

            user.InvitedAt = clock.GetUtcNow();
            await userManager.UpdateAsync(user);
            sent++;
        }

        return TypedResults.Ok(new SendInvitesDto(sent, chosen.Count - sent, email.CanSend));
    }

    static async Task<Results<Created<UserDto>, ValidationProblem, ProblemHttpResult>> CreateUser(
        CreateUserRequest request, UserManager<AppUser> userManager)
    {
        if (!Roles.All.Contains(request.Role))
        {
            return ApiProblems.Invalid(nameof(request.Role), $"Role must be one of: {string.Join(", ", Roles.All)}.");
        }

        if (await userManager.FindByEmailAsync(request.Email) is not null)
        {
            return ApiProblems.Conflict($"An account for {request.Email} already exists.");
        }

        var user = new AppUser { UserName = request.Email, Email = request.Email, EmailConfirmed = true };
        var created = await userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            return IdentityErrors(created, nameof(request.Password));
        }

        await userManager.AddToRoleAsync(user, request.Role);
        return TypedResults.Created($"/api/users/{user.Id}", new UserDto(user.Id, user.Email, [request.Role], [], false, true, null));
    }

    static async Task<Results<NoContent, NotFound, ValidationProblem, ProblemHttpResult>> SetRole(
        string userId, SetRoleRequest request, UserManager<AppUser> userManager, HttpContext http)
    {
        if (!Roles.All.Contains(request.Role))
        {
            return ApiProblems.Invalid(nameof(request.Role), $"Role must be one of: {string.Join(", ", Roles.All)}.");
        }

        if (userId == http.User.UserId() && request.Role != Roles.Administrator)
        {
            return ApiProblems.Conflict("You can't remove your own administrator role.");
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return TypedResults.NotFound();
        }

        // One role per account keeps things simple: replace whatever it had.
        await userManager.RemoveFromRolesAsync(user, await userManager.GetRolesAsync(user));
        await userManager.AddToRoleAsync(user, request.Role);

        // Changing the security stamp invalidates the user's existing cookie within a minute (see the
        // SecurityStampValidator interval in AuthSetup), so the new role applies promptly rather than when
        // their 8-hour sign-in expires. Bearer tokens can't be revoked: they last until they expire (1 hour)
        // and refreshing them fails once the stamp has changed.
        await userManager.UpdateSecurityStampAsync(user);
        return TypedResults.NoContent();
    }

    /// <summary>Lets an admin set a password directly, until email-based password reset is live (phase 6).</summary>
    static async Task<Results<NoContent, NotFound, ValidationProblem>> SetPassword(
        string userId, SetPasswordRequest request, UserManager<AppUser> userManager)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return TypedResults.NotFound();
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var reset = await userManager.ResetPasswordAsync(user, token, request.NewPassword);
        if (!reset.Succeeded)
        {
            return IdentityErrors(reset, nameof(request.NewPassword));
        }

        await userManager.SetLockoutEndDateAsync(user, null); // also unlocks a locked-out account
        return TypedResults.NoContent();
    }

    static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteUser(
        string userId, UserManager<AppUser> userManager, HttpContext http)
    {
        if (userId == http.User.UserId())
        {
            return ApiProblems.Conflict("You can't delete your own account.");
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return TypedResults.NotFound();
        }

        await userManager.DeleteAsync(user); // their teams' CaptainUserId is set to null by the database
        return TypedResults.NoContent();
    }

    static async Task<Results<NoContent, NotFound, ValidationProblem>> SetCaptain(
        int teamId, SetCaptainRequest request, GreenBeltDbContext db, UserManager<AppUser> userManager, CancellationToken ct)
    {
        var team = await db.Teams.FindAsync([teamId], ct);
        if (team is null)
        {
            return TypedResults.NotFound();
        }

        if (request.UserId is not null)
        {
            var user = await userManager.FindByIdAsync(request.UserId);
            if (user is null || !await userManager.IsInRoleAsync(user, Roles.Captain))
            {
                return ApiProblems.Invalid(nameof(request.UserId), "Choose an account with the Captain role.");
            }
        }

        team.CaptainUserId = request.UserId;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Turns Identity's errors (e.g. "Passwords must have at least one digit") into a field validation problem.</summary>
    static ValidationProblem IdentityErrors(IdentityResult result, string field) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            [field] = [.. result.Errors.Select(e => e.Description)],
        });
}
