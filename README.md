# Green Belt Relay

Results and team management for the Green Belt Relay.

- `api/` - ASP.NET Core Web API (.NET 10, EF Core, SQL Server / Azure SQL, ASP.NET Identity)
- `web/` - React + TypeScript single-page app (Vite) - *coming in phase 3*

Replaces the earlier `WebAdminConsole` and `WebResultsConsole` MVC apps. One database now holds every year's event.

## Running the API locally

Prerequisites: .NET 10 SDK and a local SQL Server (the default connection string in
`api/GreenBelt.Api/appsettings.Development.json` uses `localhost` with Windows authentication).

```bash
cd api
dotnet tool restore                                         # installs the pinned dotnet-ef
dotnet run --project GreenBelt.Api --launch-profile http
```

On first run in Development the API creates the `GreenBeltRelay_Dev` database, applies migrations and adds
**invented** sample data (one event, 22 stages, 8 teams, results for stages 1-3).

- API explorer (Scalar): http://localhost:5190/scalar
- OpenAPI document: http://localhost:5190/openapi/v1.json
- Sample requests: `api/GreenBelt.Api/GreenBelt.Api.http`

Run the tests with `dotnet test` from `api/`.

## Project layout

| Project | Purpose |
|---|---|
| `GreenBelt.Domain` | Entities and pure rules (cutoffs, time parsing, ranking). No database or web code. |
| `GreenBelt.Data` | EF Core `DbContext`, Identity tables, migrations. |
| `GreenBelt.Api` | Minimal API endpoints, request/response DTOs, OpenAPI. |
| `GreenBelt.Tests` | xUnit tests for the domain rules. |

## Database changes

```bash
cd api
dotnet ef migrations add <Name> --project GreenBelt.Data --startup-project GreenBelt.Api
```

## Data rules

Never commit real participants' names, email addresses or results. Use invented sample data,
and keep secrets (connection strings with passwords, API keys) out of the repository.
