using System.Threading.RateLimiting;
using GreenBelt.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace GreenBelt.Api.Auth;

/// <summary>Settings for the extra sign-in protection ("SignInProtection" in configuration).</summary>
public class SignInProtectionOptions
{
    /// <summary>Administrators must enter a code emailed to them after their password.</summary>
    public bool AdminTwoFactor { get; set; } = true;

    /// <summary>Sign-in requests (passwords, codes, reset emails) allowed per minute from one internet address.</summary>
    public int AttemptsPerMinute { get; set; } = 10;
}

/// <summary>
/// Three layers against password guessing:
///  1. Identity's lockout (AuthSetup): 5 wrong passwords or codes lock that account for 15 minutes.
///  2. A rate limit per internet address on the sign-in endpoints, so one attacker can't try a few passwords on every
///     account (which lockout alone wouldn't notice), or flood people with reset emails.
///  3. Two-step sign-in for administrators: a code emailed after the password. A stolen admin password alone is no
///     longer enough to change results.
/// </summary>
public static class SignInProtection
{
    public const string RateLimitPolicy = "sign-in";

    /// <summary>How long "trust this device" skips the emailed code.</summary>
    public static readonly TimeSpan TrustedDeviceLifetime = TimeSpan.FromDays(30);

    public static IServiceCollection AddSignInProtection(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<SignInProtectionOptions>(config.GetSection("SignInProtection"));

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // A fixed window per caller's address: N requests a minute, then 429 until the minute is up.
            // On Azure App Service (Linux) the platform passes the visitor's real address on (forwarded headers are
            // switched on by ASPNETCORE_FORWARDEDHEADERS_ENABLED), so RemoteIpAddress is the visitor, not Azure's proxy.
            limiter.AddPolicy(RateLimitPolicy, context =>
            {
                var options = context.RequestServices.GetRequiredService<IOptionsMonitor<SignInProtectionOptions>>().CurrentValue;
                return RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = options.AttemptsPerMinute, Window = TimeSpan.FromMinutes(1) });
            });
            limiter.OnRejected = async (context, ct) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                }

                await TypedResults.Problem(
                    title: "Too many sign-in attempts",
                    detail: "Too many sign-in attempts from this connection. Wait a minute and try again.",
                    statusCode: StatusCodes.Status429TooManyRequests).ExecuteAsync(context.HttpContext);
            };
        });

        return services;
    }
}

/// <summary>
/// Identity's SignInManager, with one change: administrators always need the second step, whatever their own
/// two-factor setting. Identity asks this while checking a password; if it says yes (and this device isn't trusted)
/// the password alone doesn't sign in: the answer is "RequiresTwoFactor" and the app asks for the emailed code.
/// </summary>
public class AppSignInManager(
    UserManager<AppUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<AppUser> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<AppUser>> logger,
    Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider schemes,
    IUserConfirmation<AppUser> confirmation,
    IOptionsMonitor<SignInProtectionOptions> protection)
    : SignInManager<AppUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    public override async Task<bool> IsTwoFactorEnabledAsync(AppUser user) =>
        (protection.CurrentValue.AdminTwoFactor && await UserManager.IsInRoleAsync(user, Roles.Administrator))
        || await base.IsTwoFactorEnabledAsync(user);
}
