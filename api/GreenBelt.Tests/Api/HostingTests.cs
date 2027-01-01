using System.Net;
using System.Text;
using GreenBelt.Api.Email;
using GreenBelt.Api.Hosting;
using GreenBelt.Api.Auth;
using GreenBelt.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GreenBelt.Tests.Api;

/// <summary>Serving the React app, the health check, account emails and creating the first administrator.</summary>
[Collection(ApiCollection.Name)]
public class HostingTests(ApiFactory factory)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/leaderboard")]
    [InlineData("/stages/3")]
    [InlineData("/admin/results")] // the React app decides who may see admin pages; the page itself is public
    public async Task Pages_get_the_React_apps_index_html(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains(ApiFactory.IndexMarker, await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl?.NoCache); // always check for a newer build
    }

    [Fact]
    public async Task Built_assets_are_cached_for_a_long_time()
    {
        var response = await factory.CreateClient().GetAsync("/assets/index-abc123.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(TimeSpan.FromDays(365), response.Headers.CacheControl?.MaxAge);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync("/assets/missing.js")).StatusCode);
    }

    [Theory]
    [InlineData("/sw.js", "text/javascript")]
    [InlineData("/manifest.webmanifest", "application/manifest+json")]
    public async Task The_service_worker_and_install_manifest_are_always_rechecked(string path, string type)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(type, response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoCache); // a stale service worker would keep serving an old app
    }

    [Fact]
    public async Task Unknown_api_addresses_are_a_404_not_the_page()
    {
        var response = await factory.CreateClient().GetAsync("/api/no-such-thing");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain(ApiFactory.IndexMarker, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/leaderboard")]
    [InlineData("/assets/index-abc123.js")]
    [InlineData("/api/events")]
    [InlineData("/api/no-such-thing")]
    public async Task Search_engines_are_asked_not_to_list_the_site(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);
        Assert.Equal("noindex", Assert.Single(response.Headers.GetValues(SearchEngines.Header)));
    }

    [Fact]
    public async Task Search_engines_may_list_the_site_when_the_setting_is_off()
    {
        using var listed = factory.WithWebHostBuilder(host => host.UseSetting(SearchEngines.Setting, "false"));
        var response = await listed.CreateClient().GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains(SearchEngines.Header));
    }

    [Fact]
    public async Task Health_check_answers_without_signing_in()
    {
        var response = await factory.CreateClient().GetAsync("/healthz");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public void Reset_emails_link_to_the_React_reset_page()
    {
        var emails = new AccountEmails(Options.Create(new AppOptions { PublicUrl = "https://relay.example.org/" }));

        var email = emails.PasswordReset("sam+test@example.com", "Q2Rl_ZA-");

        Assert.Contains("https://relay.example.org/reset-password?email=sam%2Btest%40example.com&code=Q2Rl_ZA-", email.Text);
        Assert.Contains("href=\"https://relay.example.org/reset-password?email=sam%2Btest%40example.com&amp;code=Q2Rl_ZA-\"", email.Html);
    }

    [Fact]
    public async Task Sign_in_keys_are_kept_in_the_database()
    {
        // Keys kept only on one machine's disk would sign everybody out whenever the app moved to a fresh one.
        var protector = factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test");
        var secret = protector.Protect("hello");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GreenBeltDbContext>();
        Assert.NotEmpty(db.DataProtectionKeys.ToList());
        Assert.Equal("hello", protector.Unprotect(secret));
    }

    [Fact]
    public void Outside_development_emails_never_go_to_the_log()
    {
        // With no email settings the real site sends nothing; it must never fall back to logging codes and links.
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var services = new ServiceCollection().AddLogging();

        services.AddGreenBeltAuth(new HostingEnvironment { EnvironmentName = Environments.Production }, config);

        Assert.IsType<DisabledEmailTransport>(services.BuildServiceProvider().GetRequiredService<IEmailTransport>());
    }

    [Fact]
    public async Task The_first_administrator_is_created_only_when_there_is_none()
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var db = scope.ServiceProvider.GetRequiredService<GreenBeltDbContext>();
        var sent = new RecordingTransport();
        var bootstrap = new AdminBootstrap(users, sent, scope.ServiceProvider.GetRequiredService<AccountEmails>(), NullLogger<AdminBootstrap>.Instance);
        const string email = "first-admin@example.com";

        // The sample data has an administrator already, and no address means nothing to do.
        Assert.Equal(AdminBootstrap.Outcome.NotConfigured, await bootstrap.RunAsync(null));
        Assert.Equal(AdminBootstrap.Outcome.AdministratorExists, await bootstrap.RunAsync(email));
        Assert.Null(await users.FindByEmailAsync(email));

        // A brand-new database, simulated inside a transaction that's rolled back: take away every administrator.
        await using var transaction = await db.Database.BeginTransactionAsync();
        foreach (var admin in await users.GetUsersInRoleAsync(Roles.Administrator))
        {
            await users.RemoveFromRoleAsync(admin, Roles.Administrator);
        }

        Assert.Equal(AdminBootstrap.Outcome.Created, await bootstrap.RunAsync(email));

        var created = await users.FindByEmailAsync(email);
        Assert.NotNull(created);
        Assert.True(await users.IsInRoleAsync(created, Roles.Administrator));
        Assert.False(await users.HasPasswordAsync(created)); // chosen through the emailed link

        // The email's link carries a code the reset endpoint accepts.
        var (to, content) = Assert.Single(sent.Sent);
        Assert.Equal(email, to);
        var code = Uri.UnescapeDataString(content.Text.Split("code=")[1].Split('\n')[0].Trim());
        var token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        Assert.True((await users.ResetPasswordAsync(created, token, "Chosen-Passw0rd")).Succeeded);

        await transaction.RollbackAsync();
    }

    class RecordingTransport : IEmailTransport
    {
        public List<(string To, EmailContent Content)> Sent { get; } = [];
        public bool CanSend => true;

        public Task SendAsync(string to, EmailContent content, CancellationToken ct = default)
        {
            Sent.Add((to, content));
            return Task.CompletedTask;
        }
    }
}
