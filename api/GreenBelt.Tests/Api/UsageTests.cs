using System.Net;
using System.Net.Http.Json;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Development;
using GreenBelt.Api.Usage;
using GreenBelt.Data;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GreenBelt.Tests.Api;

/// <summary>
/// Spectator counts. Other tests open pages and live connections too, so these compare the counts before and after
/// rather than expecting exact numbers.
/// </summary>
[Collection(ApiCollection.Name)]
public class UsageTests(ApiFactory factory)
{
    static readonly TimeZoneInfo UkTime = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

    async Task<UsageDto> UsageAsync()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        return (await admin.GetFromJsonAsync<UsageDto>("/api/usage", ApiFactory.Json))!;
    }

    static UsageDayDto Today(UsageDto usage)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, UkTime).DateTime);
        return usage.Days.SingleOrDefault(d => d.Date == today) ?? new UsageDayDto(today, 0, 0, 0, []);
    }

    static int Views(UsageDayDto day, string path) => day.Pages.SingleOrDefault(p => p.Path == path)?.Views ?? 0;

    /// <summary>A page view from a browser at the given (documentation-range) address.</summary>
    static async Task<HttpStatusCode> ViewAsync(HttpClient client, string path, string address = "203.0.113.5", string browser = "TestBrowser/1.0")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/usage/views") { Content = JsonContent.Create(new { path }) };
        request.Headers.Add("X-Forwarded-For", address);
        request.Headers.UserAgent.ParseAdd(browser);
        return (await client.SendAsync(request)).StatusCode;
    }

    [Fact]
    public async Task Counts_page_views_per_page_and_visitors_without_cookies()
    {
        var stage = (await factory.CreateClient().GetFromJsonAsync<List<StageDto>>("/api/events/1/stages", ApiFactory.Json))!.First();
        var stagePath = $"/stages/{stage.Id}";
        var before = Today(await UsageAsync());

        var spectator = factory.CreateClient();
        // One visitor opens the leaderboard twice and a stage; another, on a different network, the home page.
        Assert.Equal(HttpStatusCode.NoContent, await ViewAsync(spectator, "/leaderboard"));
        await ViewAsync(spectator, "/leaderboard");
        await ViewAsync(spectator, stagePath);
        await ViewAsync(spectator, "/", address: "198.51.100.7");

        var after = Today(await UsageAsync());
        Assert.Equal(before.PageViews + 4, after.PageViews);
        Assert.Equal(before.Visitors + 2, after.Visitors);
        Assert.Equal(Views(before, "/leaderboard") + 2, Views(after, "/leaderboard"));
        Assert.Equal($"Stage {stage.Number}: {stage.Name}", after.Pages.Single(p => p.Path == stagePath).Label.Split(" (")[0]);
        Assert.Equal("Leaderboard", after.Pages.Single(p => p.Path == "/leaderboard").Label);

        // A team's results page counts too, named after the team.
        var team = (await factory.CreateClient().GetFromJsonAsync<List<TeamSummaryDto>>("/api/events/1/teams", ApiFactory.Json))!.First();
        Assert.Equal(HttpStatusCode.NoContent, await ViewAsync(spectator, $"/teams/{team.Id}/results"));
        Assert.StartsWith($"Team: {team.Name} (", Today(await UsageAsync()).Pages.Single(p => p.Path == $"/teams/{team.Id}/results").Label);

        // So do a captain's pages for the team, and the privacy page.
        Assert.Equal(HttpStatusCode.NoContent, await ViewAsync(spectator, $"/teams/{team.Id}"));
        Assert.Equal(HttpStatusCode.NoContent, await ViewAsync(spectator, "/privacy"));
        var pages = Today(await UsageAsync()).Pages;
        Assert.StartsWith($"Captain pages: {team.Name} (", pages.Single(p => p.Path == $"/teams/{team.Id}").Label);
        Assert.Equal("Privacy and cookies", pages.Single(p => p.Path == "/privacy").Label);

        // No cookie is set to recognise the visitor.
        var response = await spectator.PostAsJsonAsync("/api/usage/views", new { path = "/" });
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Captains_are_counted_but_administrators_and_other_pages_are_not()
    {
        var before = Today(await UsageAsync());

        // A captain following the results counts like any spectator.
        var captain = await factory.SignedInClientAsync(DevelopmentSeeder.CaptainEmail);
        Assert.Equal(HttpStatusCode.NoContent, await ViewAsync(captain, "/leaderboard", address: "192.0.2.33"));

        // An organiser checking the leaderboard doesn't.
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        Assert.Equal(HttpStatusCode.NoContent, await ViewAsync(admin, "/leaderboard", address: "192.0.2.44"));

        // Admin pages aren't counted, and captains' pages only as /teams/{id}.
        var spectator = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, await ViewAsync(spectator, "/admin/results"));
        Assert.Equal(HttpStatusCode.BadRequest, await ViewAsync(spectator, "/teams/3/edit")); // the app sends /teams/3 for it

        var after = Today(await UsageAsync());
        Assert.Equal((before.PageViews + 1, before.Visitors + 1), (after.PageViews, after.Visitors));
    }

    [Fact]
    public async Task Spectators_watching_live_are_counted_while_connected()
    {
        var before = await UsageAsync();

        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "/hubs/results"), o =>
            {
                o.Transports = HttpTransportType.LongPolling;
                o.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
            })
            .Build();
        await connection.StartAsync();

        var watching = await UsageAsync();
        Assert.Equal(before.WatchingNow + 1, watching.WatchingNow);
        Assert.True(Today(watching).PeakWatching >= watching.WatchingNow);

        await connection.DisposeAsync();

        // The server notices the closed connection a moment later.
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while ((await UsageAsync()).WatchingNow != before.WatchingNow && DateTime.UtcNow < deadline)
        {
            await Task.Delay(100);
        }
        Assert.Equal(before.WatchingNow, (await UsageAsync()).WatchingNow);
    }

    [Fact]
    public async Task Only_administrators_can_see_usage()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/usage")).StatusCode);
        var captain = await factory.SignedInClientAsync(DevelopmentSeeder.CaptainEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await captain.GetAsync("/api/usage")).StatusCode);
    }

    /// <summary>Shuts down the way the live site does: the app is asked to stop, and app.Run() stops everything once.</summary>
    [Fact]
    public async Task Counts_not_yet_saved_are_saved_when_the_app_shuts_down()
    {
        await using var app = factory.WithWebHostBuilder(_ => { }); // its own app, so the shared one keeps running
        var client = app.CreateClient();
        var before = await SavedViewsAsync("/privacy");

        Assert.Equal(HttpStatusCode.NoContent, await ViewAsync(client, "/privacy"));
        Assert.Equal(before, await SavedViewsAsync("/privacy")); // only in memory so far

        var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = lifetime.ApplicationStopped.Register(() => stopped.SetResult());
        lifetime.StopApplication();
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(before + 1, await SavedViewsAsync("/privacy"));
    }

    /// <summary>
    /// WebApplicationFactory and app.Run() both stop the app, and whichever finishes first disposes its services.
    /// The other must not then try to save with them.
    /// </summary>
    [Fact]
    public async Task Stopping_twice_saves_only_once()
    {
        factory.CreateClient(); // makes sure the database exists
        var services = new ServiceCollection()
            .AddDbContext<GreenBeltDbContext>(o => o.UseSqlServer(ApiFactory.ConnectionString))
            .BuildServiceProvider();
        var logger = new RecordingLogger();
        using var flusher = new UsageFlusher(new UsageTracker(TimeProvider.System), services.GetRequiredService<IServiceScopeFactory>(), logger);

        await flusher.StopAsync(CancellationToken.None);
        await services.DisposeAsync();
        await flusher.StopAsync(CancellationToken.None);

        Assert.Empty(logger.Messages);
    }

    /// <summary>Views of a page in the database, leaving out any still in memory.</summary>
    static async Task<int> SavedViewsAsync(string path)
    {
        await using var db = new GreenBeltDbContext(new DbContextOptionsBuilder<GreenBeltDbContext>().UseSqlServer(ApiFactory.ConnectionString).Options);
        return await db.PageViewCounts.Where(p => p.Path == path).SumAsync(p => p.Views);
    }

    sealed class RecordingLogger : ILogger<UsageFlusher>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add($"{formatter(state, exception)}: {exception?.Message}");
    }
}
