using System.Security.Claims;
using GreenBelt.Api.Auth;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Email;
using GreenBelt.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Auth");

        // MapIdentityApi adds ready-made endpoints: /login, /refresh, /forgotPassword, /resetPassword,
        // /manage/info (change own email/password) and more. Three adjustments:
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
                // 3. Sign-in, refresh and reset-password requests count towards the per-address limit.
                endpoint.Metadata.Add(new EnableRateLimitingAttribute(SignInProtection.RateLimitPolicy));
            }

            // Leave the disabled /register out of the OpenAPI document, so the generated TypeScript client doesn't offer it.
            if (pattern.EndsWith("/register", StringComparison.OrdinalIgnoreCase))
            {
                endpoint.Metadata.Add(new ExcludeFromDescriptionAttribute());
            }
        });

        // The second step of an administrator's sign-in. /login answers 401 "RequiresTwoFactor" and leaves a short-lived
        // cookie saying whose password was right; these two use it.
        var twoFactor = auth.MapGroup("/two-factor").AllowAnonymous().RequireRateLimiting(SignInProtection.RateLimitPolicy);
        twoFactor.MapPost("/send-code", SendCode);
        twoFactor.MapPost("/verify", Verify);

        auth.MapPost("/logout", Logout);
        auth.MapGet("/me", Me);
    }

    /// <summary>Emails a sign-in code to the person whose password was just accepted. Also used for "Send a new code".</summary>
    static async Task<Results<NoContent, UnauthorizedHttpResult>> SendCode(
        SignInManager<AppUser> signInManager, UserManager<AppUser> users, AccountEmails emails, IEmailTransport transport, CancellationToken ct)
    {
        var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user?.Email is null)
        {
            return TypedResults.Unauthorized(); // no password step (or it was too long ago): start again
        }

        // A six-digit code, valid for a few minutes, made from the account's security stamp: changing the password
        // makes outstanding codes useless.
        var code = await users.GenerateTwoFactorTokenAsync(user, TokenOptions.DefaultEmailProvider);
        await transport.SendAsync(user.Email, emails.SignInCode(code), ct);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Checks the emailed code and finishes signing in, the same two ways as /login: a cookie with useCookies=true,
    /// otherwise a bearer token. A wrong code counts towards the account's lockout, like a wrong password.
    /// </summary>
    static async Task<Results<EmptyHttpResult, ProblemHttpResult>> Verify(
        TwoFactorCodeRequest request, bool? useCookies, SignInManager<AppUser> signInManager)
    {
        signInManager.AuthenticationScheme = useCookies == true ? IdentityConstants.ApplicationScheme : IdentityConstants.BearerScheme;
        var result = await signInManager.TwoFactorSignInAsync(
            TokenOptions.DefaultEmailProvider, request.Code.Replace(" ", ""), isPersistent: false, rememberClient: request.TrustDevice);
        if (!result.Succeeded)
        {
            // Same style as /login's answers, so the app reads both the same way.
            return TypedResults.Problem(result.IsLockedOut ? "LockedOut" : "InvalidCode", statusCode: StatusCodes.Status401Unauthorized);
        }

        return TypedResults.Empty; // the sign-in has written the cookie, or the token response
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
