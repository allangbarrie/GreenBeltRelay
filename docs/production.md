# Running in production

How the app is set up to run in Azure. Creating the Azure resources and the deploy workflow come next (phase 6b);
this page covers what the app itself expects.

## One site, one address

The API serves the React app as well. The deploy builds the React app (`web/dist`) and copies it into the API's
`wwwroot`, so one App Service answers everything:

| Address | Served by |
|---|---|
| `/api/...` | API endpoints (unknown ones return a 404 problem, never the page) |
| `/hubs/results` | Live updates (SignalR over WebSockets) |
| `/healthz` | Health check: 200 while the app is running |
| `/assets/...`, `/favicon.svg` | The React app's built files |
| anything else | `index.html`; React Router shows the page for that address |

Because the site and the API share an address:

- the sign-in cookie can stay `SameSite=Strict` (never sent from other sites, which blocks CSRF);
- there's no CORS to configure;
- the live-updates WebSocket goes to the same host.

Caching: `index.html` is sent with `Cache-Control: no-cache`, so browsers always check for a new build. The files in
`/assets` have a hash of their contents in the name, so they're cached for a year; a new build has new names.

## Settings

App Service "Environment variables" become .NET configuration. A double underscore stands for the `:` in a setting
name, so `Email__SenderAddress` is `Email:SenderAddress`. Secrets go here (or in Key Vault), never in the repository.

| Setting | Example | What it's for |
|---|---|---|
| `ConnectionStrings__GreenBelt` | `Server=tcp:greenbelt-sql.database.windows.net,1433;Database=greenbelt;Authentication=Active Directory Default;Encrypt=True` | The Azure SQL database. `Active Directory Default` signs in as the App Service's managed identity, so the connection string holds no password. |
| `Database__MigrateOnStartup` | `true` | Brings the database up to date when the app starts (below). |
| `App__PublicUrl` | `https://greenbeltrelay.azurewebsites.net` | The site's address, for links in emails. |
| `Bootstrap__AdminEmail` | an organiser's address | Creates the first administrator in a new database (below). |
| `Email__ConnectionString` | from the Communication Services resource's "Keys" | Sends account emails. **Secret.** |
| `Email__SenderAddress` | `DoNotReply@<id>.azurecomm.net` | The address emails come from (the resource's email domain). |
| `GoogleSheets__ServiceAccountKey` | the service account's JSON key | "Import from sheet". **Secret.** Without it, CSV upload still works. |

`ASPNETCORE_ENVIRONMENT` is left unset, which means Production: no sample data, no API explorer, HTTPS-only
cookies, and HSTS.

## Database migrations

With `Database:MigrateOnStartup` set, the app applies any new EF Core migrations as it starts, before it takes
requests. A release therefore never runs against a database it doesn't match, and there's no separate step to forget.

This suits a single instance. With several instances, each copy would try to migrate at once, and the usual answer is
a separate deployment step (an EF Core *migrations bundle* run by the deploy workflow). Worth revisiting only if the
site ever scales out.

## The first administrator

A brand-new database has nobody who can sign in. Set `Bootstrap:AdminEmail`; when the app starts and finds no
administrator, it creates one for that address **with no password** and emails a link to choose one (the same page as
"Forgot your password?"). No password ever sits in configuration.

Once an administrator exists this does nothing, so the setting can stay. If email isn't set up yet, the account is
still created and the log says so: set up email, then use "Forgot your password?" on the sign-in page.

## Email

Password-reset emails, and the first administrator's welcome, go through Azure Communication Services Email when
both `Email` settings are present. Without them nothing is sent, and the log warns (without the email's contents,
which hold a reset link). In development, emails are written to the API's console instead, links included, so the
reset flow can be tried locally.

Forgot-password always answers the same way, whether or not the address has an account, so it can't be used to find
out who has one.

## Other things App Service needs

- **WebSockets: On** (Configuration → General settings), or live updates fall back to slower long polling.
- **HTTPS Only: On.**
- **Health check path:** `/healthz`.
- **One instance.** Sign-in cookies are encrypted with keys that App Service keeps in its shared `/home` storage, so
  they survive restarts.

## Building a release by hand

The deploy workflow will do this; it's here so it can be done (and checked) locally:

```bash
cd web && npm ci && npm run build && cd ..
dotnet publish api/GreenBelt.Api -c Release -o out
cp -r web/dist/. out/wwwroot/
```

`out/` is what gets deployed. To try it in Production mode against a scratch local database:

```bash
cd out
ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS=http://localhost:5299 \
ConnectionStrings__GreenBelt="Server=localhost;Database=GreenBeltRelay_ProdCheck;Trusted_Connection=True;TrustServerCertificate=True" \
Database__MigrateOnStartup=true Bootstrap__AdminEmail=first-admin@example.com App__PublicUrl=http://localhost:5299 \
dotnet GreenBelt.Api.dll
```
