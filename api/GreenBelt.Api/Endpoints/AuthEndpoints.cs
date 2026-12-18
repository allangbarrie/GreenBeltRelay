using System.Security.Claims;
using GreenBelt.Api.Auth;
using GreenBelt.Api.Contracts;
using GreenBelt.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Auth");

        // MapIdentityApi adds ready-made endpoints: /login, /refresh, /forgotPassword, /resetPassword,
        // /manage/info (change own email/password) and more. Two adjustments:
        var identity = auth.MapIdentityApi<AppUser>();

        // 1. It also adds /register, which would let anyone on the internet create an account.
        //    Accounts here are created by administrators only (see UserEndpoints), so /register answers 404.
        auth.AddEndpointFilter(async (context, next) =>
            context.HttpContext.Request.Path.Value?.EndsWith("/register", StringComparison.OrdinalIgnoreCase) == true
                ? TypedResults.NotFound()
                : await next(context));

        // 2. The fallback policy in AuthSetup requires sign-in everywhere, which would block /login itself.
        //    Mark everything outside /manage as anonymous; /manage keeps its own RequireAuthorization().
        identity.Add(endpoint =>
        {
            var pattern = (endpoint as RouteEndpointBuilder)?.RoutePattern.RawText ?? "";
            if (!pattern.Contains("/manage", StringComparison.Ordinal))
            {
                endpoint.Metadata.Add(new AllowAnonymousAttribute());
            }

            // Leave the disabled /register out of the OpenAPI document, so the generated TypeScript client doesn't offer it.
            if (pattern.EndsWith("/register", StringComparison.OrdinalIgnoreCase))
            {
                endpoint.Metadata.Add(new ExcludeFromDescriptionAttribute());
            }
        });

        auth.MapPost("/logout", Logout);
        auth.MapGet("/me", Me);
    }

    /// <summary>Ends a cookie sign-in. (Bearer-token clients simply forget their token.)</summary>
    static async Task<NoContent> Logout(SignInManager<AppUser> signInManager)
    {
        await signInManager.SignOutAsync();
        return TypedResults.NoContent();
    }

    static async Task<Results<Ok<CurrentUserDto>, UnauthorizedHttpResult>> Me(
        ClaimsPrincipal principal, UserManager<AppUser> users, GreenBeltDbContext db, CancellationToken ct)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized(); // signed in, but the account has since been deleted
        }

        var roles = await users.GetRolesAsync(user);
        var teams = await db.Teams
            .Where(t => t.CaptainUserId == user.Id)
            .OrderBy(t => t.Name)
            .Select(t => new MyTeamDto(t.Id, t.Name, t.EventId))
            .ToListAsync(ct);

        return TypedResults.Ok(new CurrentUserDto(user.Id, user.Email ?? "", [.. roles], teams));
    }
}
