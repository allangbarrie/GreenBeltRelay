using System.Text.Json.Serialization;
using GreenBelt.Api.Auth;
using GreenBelt.Api.Hosting;
using GreenBelt.Api.Endpoints;
using GreenBelt.Api.Import;
using GreenBelt.Api.Live;
using GreenBelt.Api.Usage;
using GreenBelt.Data;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// ---- Services ----

builder.Services.AddDbContext<GreenBeltDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("GreenBelt"), sql =>
    {
        // The Azure SQL free database pauses when idle, and the first connection after that fails while it wakes
        // (about a minute). Retrying transient errors rides that out instead of showing an error page. Not in
        // Development: a local database never pauses, and retries don't mix with transactions the code opens itself.
        if (!builder.Environment.IsDevelopment())
        {
            sql.EnableRetryOnFailure(maxRetryCount: 6, maxRetryDelay: TimeSpan.FromSeconds(30), errorNumbersToAdd: null);
        }
    }));

// Sign-in (cookies and bearer tokens), roles, password rules and authorization policies. See Auth/AuthSetup.cs.
builder.Services.AddGreenBeltAuth(builder.Environment, builder.Configuration);

// Validates [Required], [Range] etc. on request DTOs before the endpoint runs; failures become a 400 ValidationProblem.
builder.Services.AddValidation();

// Numbers must be sent as JSON numbers ("id": 5, not "id": "5"). Besides being stricter, this makes the OpenAPI
// document describe ids as plain integers, so the generated TypeScript types say number rather than number | string.
// Enums travel as their names ("Saturday") rather than numbers (0): readable, and the OpenAPI document lists
// the allowed values, so TypeScript gets a union type such as "Saturday" | "Sunday".
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Google Sheets results import. The service account key comes from configuration (user-secrets locally,
// an app setting or Key Vault in Azure), never from the repository. Without one, CSV upload still works.
builder.Services.Configure<GoogleSheetsOptions>(builder.Configuration.GetSection("GoogleSheets"));
builder.Services.AddSingleton<IResultsSheetReader, GoogleSheetsReader>();

// Live updates: browsers keep a SignalR connection open and are told when results change. See Live/ResultsHub.cs.
// The hub serialises messages with the same camelCase JSON as the API.
builder.Services.AddSignalR();
builder.Services.AddSingleton<ResultsNotifier>();

// Spectator counts: kept in memory and saved once a minute. No cookies; see Usage/UsageTracker.cs.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<UsageTracker>();
builder.Services.AddScoped<TeamImporter>(); // adding teams and captains from a list
builder.Services.AddHostedService<UsageFlusher>();

// Errors are returned as RFC 9457 "problem details" JSON rather than HTML error pages, which suits an API.
builder.Services.AddProblemDetails();

// GET /healthz answers 200 while the app is running. App Service's health check calls it, and restarts the app
// if it stops answering.
builder.Services.AddHealthChecks();

// Generates an OpenAPI description of every endpoint at /openapi/v1.json.
// The React app will generate its TypeScript API client from this in phase 3.
builder.Services.AddOpenApi();

var app = builder.Build();

// ---- HTTP pipeline ----

// First, so that it covers the page, the API and errors alike. See Hosting/SearchEngines.cs.
app.UseSearchEngineSetting();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // The docs are public in development; the fallback policy would otherwise require sign-in.
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous(); // interactive API explorer at /scalar
}
else
{
    // Tells browsers to use HTTPS for this site from now on, even if someone types http://.
    app.UseHsts();
}

// Migrations, sample data in development, and the first administrator in a new database. See Hosting/StartupTasks.cs.
await StartupTasks.RunAsync(app);

app.UseHttpsRedirection();

// The built React app (production only; see Hosting/SpaHosting.cs). Before authentication, as its files are public.
app.UseSpaFiles();

// Routing picks the endpoint for a request. Called here, after the files, on purpose: WebApplication would otherwise
// run it first, and the file server steps aside for any request that already has an endpoint (such as the 404 for
// missing files), so real files would never be served.
app.UseRouting();

// Order matters: first work out who the caller is (from the cookie or bearer token), then check what they may do.
app.UseAuthentication();
app.UseAuthorization();

// Limits how often one address may try to sign in (Auth/SignInProtection.cs). After routing, so it knows the endpoint.
app.UseRateLimiter();

app.MapEventEndpoints();
app.MapStageEndpoints();
app.MapResultEndpoints();
app.MapCorrectionEndpoints();
app.MapEligibilityEndpoints();
app.MapStandingsEndpoints();
app.MapRecordEndpoints();
app.MapTeamEndpoints();
app.MapReferenceDataEndpoints();
app.MapAuthEndpoints();
app.MapUserEndpoints();
app.MapUsageEndpoints();

// Anyone may listen for "results changed": the messages carry no data, only which stages to refetch.
app.MapHub<ResultsHub>("/hubs/results").AllowAnonymous();

app.MapHealthChecks("/healthz").AllowAnonymous();

// Last: any other address gets the React app's index.html (unknown /api addresses get a 404).
app.MapSpaFallback();

app.Run();

// Lets integration tests start the API in memory with WebApplicationFactory<Program>.
public partial class Program;
