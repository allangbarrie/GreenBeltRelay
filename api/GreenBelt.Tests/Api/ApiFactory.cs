using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GreenBelt.Api.Development;
using GreenBelt.Api.Email;
using GreenBelt.Api.Import;
using GreenBelt.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GreenBelt.Tests.Api;

/// <summary>
/// Runs the real API in memory (no network, no IIS) against a throwaway SQL Server database.
/// The database is dropped and recreated once per test run; Program.cs then migrates it and adds the
/// development sample data and accounts, because the factory runs in the Development environment.
///
/// Connection string: GREENBELT_TEST_DB if set (CI will use this in phase 6), otherwise a local database.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("GREENBELT_TEST_DB")
        ?? "Server=localhost;Database=GreenBeltRelay_Test;Trusted_Connection=True;TrustServerCertificate=True";

    /// <summary>The API's JSON conventions (camelCase, enums as names). Clients must read responses the same way.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public ApiFactory()
    {
        using var db = new GreenBeltDbContext(new DbContextOptionsBuilder<GreenBeltDbContext>().UseSqlServer(ConnectionString).Options);
        db.Database.EnsureDeleted();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:GreenBelt", ConnectionString);
        // Most tests sign in many times a second as the sample admin: no emailed code, no per-address limit.
        // SignInProtectionTests switches both back on.
        builder.UseSetting("SignInProtection:AdminTwoFactor", "false");
        builder.UseSetting("SignInProtection:AttemptsPerMinute", "100000");

        // Stands in for the built React app (web/dist), so the tests can check how the API serves it.
        builder.UseWebRoot(SpaRoot.Value);

        // Swap the real Google Sheets reader for one the tests control: no network, no Google account.
        // And the email sender for an outbox the tests can read.
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IResultsSheetReader>(Sheets);
            services.AddSingleton<IEmailTransport>(Emails);
        });
    }

    public const string IndexMarker = "<!-- test index.html -->";

    static readonly Lazy<string> SpaRoot = new(() =>
    {
        var root = Directory.CreateTempSubdirectory("greenbelt-spa-").FullName;
        Directory.CreateDirectory(Path.Combine(root, "assets"));
        File.WriteAllText(Path.Combine(root, "index.html"), $"<!doctype html>{IndexMarker}<div id=\"root\"></div>");
        File.WriteAllText(Path.Combine(root, "assets", "index-abc123.js"), "console.log('app')");
        File.WriteAllText(Path.Combine(root, "sw.js"), "self.addEventListener('fetch', () => {})");
        File.WriteAllText(Path.Combine(root, "manifest.webmanifest"), "{\"name\":\"test\"}");
        return root;
    });

    /// <summary>Stands in for Google Sheets; set Rows to what "the sheet" contains.</summary>
    public FakeSheetReader Sheets { get; } = new();

    /// <summary>Stands in for the email service: what would have been sent.</summary>
    public FakeEmailTransport Emails { get; } = new();

    /// <summary>A client signed in with a bearer token, as a script or mobile app would be.</summary>
    public async Task<HttpClient> SignedInClientAsync(string email, string password = DevelopmentSeeder.DevPassword)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }

    public record TokenResponse(string TokenType, string AccessToken, int ExpiresIn, string RefreshToken);
}

/// <summary>All API test classes share one factory (and so one database and one running app).</summary>
[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "API";
}

public class FakeSheetReader : IResultsSheetReader
{
    public string? ServiceAccountEmail => "results-import@example-project.iam.gserviceaccount.com";

    public List<string[]> Rows { get; set; } = [];

    public Task<IReadOnlyList<IReadOnlyList<string>>> ReadAsync(string sheetUrl, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<IReadOnlyList<string>>>(Rows);
}

public class FakeEmailTransport : IEmailTransport
{
    public bool CanSend => true;

    public List<(string To, EmailContent Content)> Sent { get; } = [];

    public Task SendAsync(string to, EmailContent content, CancellationToken ct = default)
    {
        lock (Sent)
        {
            Sent.Add((to, content));
        }

        return Task.CompletedTask;
    }
}
