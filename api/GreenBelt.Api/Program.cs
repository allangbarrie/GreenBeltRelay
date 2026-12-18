using System.Text.Json.Serialization;
using GreenBelt.Api.Auth;
using GreenBelt.Api.Development;
using GreenBelt.Api.Endpoints;
using GreenBelt.Api.Import;
using GreenBelt.Api.Live;
using GreenBelt.Data;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// ---- Services ----

builder.Services.AddDbContext<GreenBeltDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("GreenBelt")));

// Sign-in (cookies and bearer tokens), roles, password rules and authorization policies. See Auth/AuthSetup.cs.
builder.Services.AddGreenBeltAuth(builder.Environment);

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

// Errors are returned as RFC 9457 "problem details" JSON rather than HTML error pages, which suits an API.
builder.Services.AddProblemDetails();

// Generates an OpenAPI description of every endpoint at /openapi/v1.json.
// The React app will generate its TypeScript API client from this in phase 3.
builder.Services.AddOpenApi();

var app = builder.Build();

// ---- HTTP pipeline ----

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // The docs are public in development; the fallback policy would otherwise require sign-in.
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous(); // interactive API explorer at /scalar

    // In development only: bring the local database up to date and add sample data.
    // Production migrations will run as a deployment step (phase 6), not on app startup.
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<GreenBeltDbContext>().Database.MigrateAsync();
    await DevelopmentSeeder.SeedAsync(scope.ServiceProvider);
}

app.UseHttpsRedirection();

// Order matters: first work out who the caller is (from the cookie or bearer token), then check what they may do.
app.UseAuthentication();
app.UseAuthorization();

app.MapEventEndpoints();
app.MapStageEndpoints();
app.MapResultEndpoints();
app.MapStandingsEndpoints();
app.MapRecordEndpoints();
app.MapTeamEndpoints();
app.MapReferenceDataEndpoints();
app.MapAuthEndpoints();
app.MapUserEndpoints();

// Anyone may listen for "results changed": the messages carry no data, only which stages to refetch.
app.MapHub<ResultsHub>("/hubs/results").AllowAnonymous();

app.Run();

// Lets integration tests start the API in memory with WebApplicationFactory<Program>.
public partial class Program;
