# Running in production

How the site runs in Azure: what the app expects, the Azure resources it uses (all created by
[`infra/deploy.ps1`](../infra/deploy.ps1) from [`infra/main.bicep`](../infra/main.bicep)), and how a release gets
there.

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

The deploy script sets all of these except `App__HideFromSearchEngines`; this table says what each is for. App Service "Environment variables" become
.NET configuration. A double underscore stands for the `:` in a setting
name, so `Email__SenderAddress` is `Email:SenderAddress`. Secrets go here (or in Key Vault), never in the repository.

| Setting | Example | What it's for |
|---|---|---|
| `ConnectionStrings__GreenBelt` | `Server=tcp:greenbeltrelay-sql.database.windows.net,1433;Database=greenbelt;Authentication=Active Directory Managed Identity;Encrypt=True` | The Azure SQL database. `Active Directory Managed Identity` signs in as the App Service's own identity, so the connection string holds no password. |
| `Database__MigrateOnStartup` | `true` | Brings the database up to date when the app starts (below). |
| `App__PublicUrl` | the site's `https://…azurewebsites.net` address | The site's address, for links in emails. |
| `App__HideFromSearchEngines` | `false` | Whether search engines are asked not to list the site ("Search engines" below). |
| `Bootstrap__AdminEmail` | an organiser's address | Creates the first administrator in a new database (below). |
| `Email__ConnectionString` | from the Communication Services resource's "Keys" | Sends account emails. **Secret.** |
| `Email__SenderAddress` | `DoNotReply@<id>.azurecomm.net` | The address emails come from (the resource's email domain). |
| `GoogleSheets__ServiceAccountKey` | a Key Vault reference to the service account's JSON key | "Import from sheet". **Secret.** Without it, CSV upload still works. |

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

`main.bicep` sets these:

- **WebSockets: On**, or live updates fall back to slower long polling.
- **HTTPS Only: On.**
- **Health check path:** `/healthz`.
- **One instance.** The spectator counts (README, "Spectator counts") are also kept in the instance's memory
  between saves, so a second instance would count its own spectators separately.

Sign-in cookies, password links and emailed codes are encrypted with keys that ASP.NET Core makes and rotates
itself. They're kept in the database (the `DataProtectionKeys` table), so they survive restarts, new releases and
scaling between plans (F1 and B1), and every copy of the app uses the same keys.

### Search engines

The site currently asks search engines not to list it (`App:HideFromSearchEngines` is `true` in `appsettings.json`),
because it can hold a test event. It's only a request: anyone with the link can still open the site. To let the site
be found before a real event, change that to `false` in a pull request. Setting `App__HideFromSearchEngines` in Azure
works too, but the next run of the deploy script removes it. Search engines can take days or weeks to notice.

## The Azure resources

All in one resource group, `rg-greenbeltrelay` in UK South. Names start with the script's `-Name` (default
`greenbeltrelay`).

| Resource | Name | What it's for | Cost |
|---|---|---|---|
| App Service plan (Linux) | `greenbeltrelay-plan` | The machine the site runs on | F1 (normally): free, but sleeps when idle and has daily limits. B1 (race weekend): roughly £10 a month while it's on |
| App Service | `greenbeltrelay` | The site (API and React app) | included in the plan |
| Azure SQL server and database | `greenbeltrelay-sql` / `greenbelt` | The data | free offer: a monthly allowance; it pauses rather than charges when used up |
| Key Vault | `greenbeltrelay-kv` | The Google key | pennies (charged per 10,000 reads) |
| Communication Services and Email | `greenbeltrelay-acs` / `greenbeltrelay-email` | Account emails | a fraction of a penny per email |
| Managed identity | `greenbeltrelay-github` | Lets the GitHub workflow deploy | free |

How they trust each other, with no passwords anywhere:

- **The web app has its own identity** (a *system-assigned managed identity*). The database has a user for it, and
  Key Vault lets it read secrets. When the app connects, Azure vouches for it.
- **The database accepts Entra sign-ins only.** Its administrator is whoever ran the deploy script; there is no SQL
  username or password to leak.
- **GitHub deploys with a token, not a key.** Each workflow run asks GitHub for a signed token saying "this is the
  production environment of allangbarrie/GreenBeltRelay". The `greenbeltrelay-github` identity trusts exactly that
  (a *federated credential*) and may publish to this one web app. Nothing secret is stored in GitHub. GitHub now
  names the repository by its ID numbers too (`repo:allangbarrie@51610478/GreenBeltRelay@1502371095`), so a
  re-created repository with the same name couldn't deploy; `deploy.ps1` asks GitHub for the exact form. If a deploy
  fails at "azure/login" with `AADSTS700213: No matching federated identity record`, the two have drifted apart:
  run `deploy.ps1` again.
- **The email connection string** is copied from the Communication Services resource into the app setting by the
  deployment itself, so it never passes through a person or the repository.

### Creating or updating them

Sign in to both CLIs first (`az login`, `gh auth login`), then from the repository root:

```powershell
./infra/deploy.ps1 -AdminEmail <organiser's address>
```

It is safe to run again: Bicep only changes what differs from the file. Options: `-Sku B1` for the paid plan (the
default is the free F1, and the script sets the plan each time it runs, so pass `-Sku B1` if you run it during race
weekend), `-Name` for different resource names, `-GoogleSheetsKeyInVault` once the Google key is stored (see
[results-import.md](results-import.md#give-the-key-to-the-api)), `-SkipGitHub` to leave GitHub alone.

Step 3 opens the database firewall to your computer's address for a moment (found with api.ipify.org) to create the
web app's database user, then closes it again.

To remove everything: `az group delete --name rg-greenbeltrelay`. Key Vault keeps deleted vaults for 7 days, so
reusing the same name within a week needs `az keyvault purge --name greenbeltrelay-kv` first.

### Race weekend

F1 is enough for the rest of the year, but not for race day: it sleeps when idle, stops for the day after 60 CPU
minutes, and allows few live-update connections. Switch to B1 a day or two before the race and back afterwards. B1
is charged by the hour, roughly £10 a month while it's on:

```powershell
az appservice plan update -g rg-greenbeltrelay -n greenbeltrelay-plan --sku B1
az appservice plan update -g rg-greenbeltrelay -n greenbeltrelay-plan --sku F1
```

The switch takes a minute and restarts the site. Nobody stays signed out: the sign-in keys are in the database.

## Deploying

[`.github/workflows/deploy.yml`](../.github/workflows/deploy.yml) runs when CI passes on `main`, so merging a pull
request publishes it. It can also be started by hand: Actions → Deploy → Run workflow. It:

1. checks out the exact commit CI tested;
2. builds the React app and publishes the API with it in `wwwroot` (as below);
3. signs in to Azure with the GitHub token, and deploys;
4. waits for `/healthz` to answer. The app migrates the database before it starts answering, so a green run means
   the new release is up.

Until `deploy.ps1` has set the repository's `AZURE_*` variables, the workflow skips itself.

The free database pauses after an hour without use. The first visit after that waits while it wakes up (up to about a
minute); the app retries rather than showing an error.

## Building a release by hand

The deploy workflow does this; it's here so it can be done (and checked) locally:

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
