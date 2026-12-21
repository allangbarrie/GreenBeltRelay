using GreenBelt.Api.Email;
using GreenBelt.Api.Hosting;
using GreenBelt.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace GreenBelt.Api.Auth;

/// <summary>Named authorization policies, used with .RequireAuthorization(Policies.X) on endpoints.</summary>
public static class Policies
{
    public const string Administrator = "Administrator";
}

public static class AuthSetup
{
    /// <summary>
    /// How long a "choose your password" link works: captains' invites, the first admin's email and "Forgot your
    /// password?" all use the same Identity reset code. Long enough for a captain to get round to an invite.
    /// </summary>
    public static readonly TimeSpan PasswordLinkLifetime = TimeSpan.FromHours(48);

    public static IServiceCollection AddGreenBeltAuth(this IServiceCollection services, IHostEnvironment env, IConfiguration config)
    {
        // AddIdentityApiEndpoints registers Identity (users, password hashing, lockout) plus two ways to sign in,
        // both handled by the same /api/auth/login endpoint:
        //   - a cookie        (POST /login?useCookies=true): the browser stores and sends it automatically
        //   - a bearer token  (POST /login): the client keeps the token and sends "Authorization: Bearer ..."
        // The React app will use the cookie (phase 3); bearer tokens suit scripts and tests.
        services
            .AddIdentityApiEndpoints<AppUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.User.RequireUniqueEmail = true;
                options.Lockout.MaxFailedAccessAttempts = 5;          // slows down password guessing
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole>() // puts each user's roles into their sign-in as role claims
            .AddEntityFrameworkStores<GreenBeltDbContext>()
            .AddSignInManager<AppSignInManager>(); // administrators always need the emailed code (SignInProtection.cs)

        services.AddSignInProtection(config);

        // Sign-in cookies, password links and "trust this device" are encrypted with keys that ASP.NET Core makes and
        // rotates itself. By default they live in memory or on the server's disk: App Service keeps its disk between
        // releases, but a container starts empty every time, so each deploy would sign everybody out and break the
        // captains' invite links. In the database, every copy of the app shares the same keys and they outlive any one.
        services.AddDataProtection()
            .SetApplicationName("GreenBeltRelay")
            .PersistKeysToDbContext<GreenBeltDbContext>();

        // Every cookie the site sets is listed on the Privacy and cookies page (web/src/pages/PrivacyPage.tsx).
        // "Trust this device": a cookie that lets an administrator skip the emailed code on this browser for a while.
        services.Configure<CookieAuthenticationOptions>(IdentityConstants.TwoFactorRememberMeScheme, options =>
        {
            options.ExpireTimeSpan = SignInProtection.TrustedDeviceLifetime;
            options.Cookie.Name = "greenbelt.trusted-device";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = env.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        });
        // Remembers whose password was right while they fetch the code: a short-lived cookie.
        services.Configure<CookieAuthenticationOptions>(IdentityConstants.TwoFactorUserIdScheme, options =>
        {
            options.ExpireTimeSpan = TimeSpan.FromMinutes(15);
            options.Cookie.Name = "greenbelt.sign-in-step";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = env.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        });

        services.AddTransient<IPasswordValidator<AppUser>, ExtraPasswordRules>();
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = PasswordLinkLifetime);

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "greenbelt.auth";
            options.Cookie.HttpOnly = true;                         // JavaScript can't read it, so an XSS bug can't steal it
            options.Cookie.SameSite = SameSiteMode.Strict;          // never sent with requests from other sites: blocks CSRF
            options.Cookie.SecurePolicy = env.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest                  // local http://localhost
                : CookieSecurePolicy.Always;                        // HTTPS only in production
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;

            // An MVC site redirects to a login page; an API should just answer 401/403 and let the SPA decide what to show.
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        // How often a signed-in cookie is re-checked against the database. A role change, password reset or
        // deleted account updates the user's "security stamp"; the next check then signs the old cookie out.
        // The default is 30 minutes; 1 minute costs one small query per user per minute, which is fine here.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

        // Account emails (password resets, the first administrator's welcome). Identity calls IEmailSender; it picks
        // the message, and the transport sends it: written to the console in development, Azure Communication
        // Services in production once Email settings exist, otherwise nothing (with a warning in the log).
        // Email:WriteToLog sends them to the log outside development too: only for a test copy of the site with no
        // email service, such as the local Kubernetes cluster (deploy/k8s/local), never the real one.
        services.Configure<AppOptions>(config.GetSection("App"));
        services.Configure<EmailOptions>(config.GetSection("Email"));
        services.AddSingleton<AccountEmails>();
        services.AddTransient<IEmailSender<AppUser>, IdentityEmailSender>();
        if (env.IsDevelopment() || config.GetValue<bool>("Email:WriteToLog"))
        {
            services.AddSingleton<IEmailTransport, LoggingEmailTransport>();
        }
        else if (config.GetSection("Email").Get<EmailOptions>() is { IsConfigured: true })
        {
            services.AddSingleton<IEmailTransport, AzureEmailTransport>();
        }
        else
        {
            services.AddSingleton<IEmailTransport, DisabledEmailTransport>();
        }
        services.AddScoped<AdminBootstrap>();

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Administrator, policy => policy.RequireRole(Roles.Administrator))
            // Secure by default: an endpoint that doesn't say otherwise requires a signed-in user.
            // Public endpoints have to opt out explicitly with .AllowAnonymous(), so forgetting to protect
            // a new endpoint fails safe. (The old app's [Authorize] without roles let any captain into admin pages.)
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }
}
