# Green Belt Relay

[![CI](https://github.com/allangbarrie/GreenBeltRelay/actions/workflows/ci.yml/badge.svg)](https://github.com/allangbarrie/GreenBeltRelay/actions/workflows/ci.yml)

Results and team management for the Green Belt Relay.

- `api/` - ASP.NET Core Web API (.NET 10, EF Core, SQL Server / Azure SQL, ASP.NET Identity)
- `web/` - React + TypeScript single-page app (Vite, React Router, TanStack Query)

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
**invented** sample data: one event, 22 stages, results for stages 1-5, and 60 teams of 11 runners. Each team has
15 race numbers, so there are spares: team 1 has 1-14 (there's no 0), team 2 has 15-29, team 3 has 30-44, and so on.

The sample data is only added to an empty database. To start again with the latest sample data, stop the API and drop
the database; the next run recreates it:

```bash
cd api
dotnet ef database drop --project GreenBelt.Data --startup-project GreenBelt.Api
```

Development sign-ins (local databases only), all with password `GreenBelt-Dev1`:

| Email | Role | Captains |
|---|---|---|
| `admin@example.com` | Administrator | - |
| `captain@example.com` | Captain | Riverside Runners 1 and 2 |
| `captain2@example.com` | Captain | Hilltop Harriers |

In development, password-reset codes are written to the console instead of being emailed.

- API explorer (Scalar): http://localhost:5190/scalar
- OpenAPI document: http://localhost:5190/openapi/v1.json
- Sample requests: `api/GreenBelt.Api/GreenBelt.Api.http`

### Testing with a real race's data

To check the app against a past race, use the `functional-test` profile. It runs the API on the usual port against
a separate database, `GreenBeltRelay_FunctionalTest`, with **no** sample data, so the real race is the only event:

```bash
cd api
dotnet run --project GreenBelt.Api --launch-profile functional-test
```

- **Signing in:** the empty database gets one administrator, `admin@example.com`, with no password. The "choose your
  password" link and every sign-in code are written to the API's console, as all emails are in development: no real
  captain is ever emailed from a developer's machine.
- **Real data stays on this computer.** Never commit it, or anything made from it, to the repository.
- **Afterwards,** stop the API and drop the database, which removes the real data with it:

```bash
cd api
dotnet ef database drop --project GreenBelt.Data --startup-project GreenBelt.Api --connection "Server=localhost;Database=GreenBeltRelay_FunctionalTest;Trusted_Connection=True;TrustServerCertificate=True"
```

Run the tests with `dotnet test` from `api/`. The API tests create and drop a `GreenBeltRelay_Test` database on the
local SQL Server (override with the `GREENBELT_TEST_DB` environment variable).

## Running the web app locally

Prerequisites: Node.js 24 or newer. Start the API first (above), then in a second terminal:

```bash
cd web
npm install
npm run dev            # http://localhost:5173
```

Vite forwards every `/api/...` request to the API on port 5190, so the browser sees one site: the sign-in cookie
works without any CORS setup.

| Command | What it does |
|---|---|
| `npm run dev` | Development server with instant reload |
| `npm test` | Unit and component tests (Vitest + Testing Library) |
| `npm run typecheck` | TypeScript check of the whole app |
| `npm run lint` | Lint with oxlint |
| `npm run build` | Production build into `web/dist` |
| `npm run gen:api` | Regenerate `src/api/schema.d.ts` from the API's OpenAPI document |

### Keeping the front end in step with the API

Building the API writes its OpenAPI document to `web/openapi/GreenBelt.Api.json`. After changing an endpoint or
DTO: build the API, run `npm run gen:api`, then `npm run typecheck`. TypeScript then points at every place in the
React app affected by the change. Commit both generated files with the API change.

## Race rules the app applies

- 22 stages over a weekend: stages 1-11 on Saturday, 12-22 on Sunday. Each team has 11 runners, and each runner
  runs one stage per day.
- **Team categories** and who may run in them:

  | Category | Rule |
  |---|---|
  | Open | Any sex, any age |
  | Women | Women only, any age |
  | Mixed | Any age, at least 2 women |
  | Veterans | Any sex, every runner in a V category (V35 or older) |
  | Super Vets | Any sex, every runner V55 or older |

  These aren't enforced, because a team's line-up changes up to race day. The team page shows a gentle warning when
  the runners don't fit, and the rule shows as a hint when choosing a category. The rules are stored as data on each
  team category (women only, minimum women, minimum age), and `TeamRules` turns them into the hint and warnings.
- **Counted times:** each team's entry on a stage counts as follows. By default, beyond the cutoff each kind gets one
  second more than the last, so they place in this order. Administrators can change the penalties for each event
  (Admin → Events → the event → Penalties); every result follows the new values straight away.

  | Entry | Counts as (default penalties) |
  | --- | --- |
  | Finished within the cutoff | the time they ran |
  | Finished over the cutoff, or no time taken | the cutoff (the time they ran, if known, is shown on hover) |
  | Early starter | the cutoff + 1 second, whatever time they ran (shown on hover, if known) |
  | Started but didn't finish (DNF) | the cutoff + 2 seconds |
  | No runner | the cutoff + 3 seconds |

- **One entry per team per stage:** each team has one runner on each stage, and the database enforces one result per
  team per stage.
- **Did not finish (DNF):** mark it with `DNF` in the time column of a results sheet, or with the "Did not finish"
  tick box when entering a result. An early starter who doesn't finish counts as a DNF (cutoff + 2 seconds).
- **No runner:** a team with nobody on a stage is given a "no runner" entry. An administrator adds these from the
  Missing results list. A real time entered or imported later replaces the entry.
- **Early start:** slower runners may start their stage early and time themselves. Each runner runs one stage a day,
  so the runner's details name the stage for each day (captains set these). Only a result on that stage counts as an
  early start. Admin → Early starters lists them by stage, so each stage's timekeepers know not to wait for them at
  the start: they've already gone.
- **No time:** timekeepers can't wait for the slowest runners, so a time may be left blank. It doesn't change what
  counts, and can be added later (for example when a captain texts it in).
- **Placing on a stage:** the counted time decides first. Runners who count the same time (the cutoff, or the
  cutoff plus a penalty) are then placed by the time they actually ran, and anyone whose time isn't known (no time
  taken, DNF, no runner) comes last in their group. The counted time is still what goes into totals and gaps.
- **Ties:** equal times share a position (1, 2, 2, 4); on a stage, only when the time run is equal too.
- **Leaderboard:** a team's total is the sum of its counted stage times. A team is only placed once it has an entry
  (a time, or "no runner") for every stage so far. Until then it's listed below the placed teams, with the missing
  stages named.
- **Eligible for the team results:** every runner must complete one stage on Saturday and one on Sunday.
  - A stage with no runner, or a runner who didn't finish, rules the team out automatically. Anyone who finishes
    counts, whether over the cutoff, an early starter or with no time taken. Correcting the result puts it back.
  - A substitution (a runner on two stages in one day, or a Sunday runner who didn't run a Saturday stage, checked
    once the team has every Saturday result) is allowed if a runner was injured, so it waits for the organisers on
    Admin, Eligibility. They allow it or rule the team not eligible, with a reason. Until they decide, the team is
    shown as eligible. They can also rule out any team for a reason the results don't show.
  - A team that's not eligible keeps racing and keeps its place: the leaderboard shows its name in grey, with the
    reason on hover, and the team's page says why (`TeamEligibility` in the domain project).
- **Mountains:** each team's total over the mountain stages (flagged per stage), counting those run so far.
  Organisers only: spectators and captains don't see it, nor which stages are mountain stages.
- **Following a team:** each team has a public page (`/teams/{id}/results`) with every stage's runner, time and
  place, the running total and the overall position after each stage, worked out the same way as the leaderboard.
  A spectator can follow one team: it's kept in their browser only (no account), shows first on the home and teams
  pages and is highlighted on the leaderboard. The teams page finds a team by its name or by a runner's name; only
  runners who have run a stage are searchable, so line-ups stay private until race day.
- **Records:** kept per stage number and runner category, across years. The fastest men's and women's records for a
  stage are the fastest record in any category of that sex. The record check leaves out early starters.
  Organisers only.

The rules live in `api/GreenBelt.Domain/` (`RaceTime.cs`, `Ranking.cs`, `TeamStandings.cs`), with unit tests.
Standings are computed from the results on every request, so a corrected result shows everywhere straight away.


### Offline and installing on a phone

- **The app itself** is kept on the phone by a service worker (`web/public/sw.js`, production builds only), so the
  site opens with no signal. It never caches API answers.
- **The last results** each page showed are saved in the browser by TanStack Query (`web/src/api/persist.ts`) for
  up to 7 days. Only public results queries (marked `meta: { persist: true }`) are saved, never signed-in data. With
  no connection, or when a refresh fails, a notice says when the results on screen were saved.
- **Installing:** `web/public/manifest.webmanifest` and the icons in `web/public/brand/` let phones add the site to
  the home screen. The home page offers an Install button where the browser supports it, and the steps on iPhone.
- The API serves `sw.js` and the manifest with `no-cache`, so a new version reaches phones on their next visit.

## Live updates

Browsers keep a SignalR connection to `/hubs/results`, using WebSockets where possible and falling back to Server-Sent
Events or long polling. When results change, the API sends `ResultsChanged { eventId, stageIds }`. Each open page then
refetches its own data through the normal API, so the message carries no results itself.

The header shows the connection state: Live, Reconnecting or Offline. After a reconnect the page refetches everything,
in case it missed a message. The Vite proxy forwards `/hubs` with WebSockets enabled. In Azure, turn on WebSockets for
the App Service (phase 6).

## Spectator counts

Admin → Usage shows how many people follow the results: who is watching live right now, and for each UK day the
visitors, page views (per page) and the most watching at once. Only the public results pages count. Spectators and
signed-in captains are counted; administrators are left out, so organisers checking results don't skew the numbers.

No cookies are used and nothing personal is stored:

- **Page views.** The app moves between pages in the browser, so the server only sees the first load. The web app
  therefore posts each public page it opens to `POST /api/usage/views` (`usePageViews` in `web/src/api/usage.ts`).
- **Visitors.** The API scrambles the network address and browser name with a random key that changes every day
  (SHA-256), and counts how many different results it sees that day. The key and the scrambled values are kept in
  memory only and dropped at midnight, so visits can't be traced back or linked across days. It's an estimate: people
  sharing a network and browser count once, and a phone moving from Wi-Fi to mobile data counts twice.
- **Watching now.** The number of open SignalR connections, apart from administrators'.

Counts build up in memory (`Usage/UsageTracker.cs`) and are written to the `UsageDays` and `PageViewCounts` tables
once a minute, and on shutdown. A crash can lose up to a minute of counts, and an App Service restart clears that
day's visitor list, so someone might be counted again.

Admin → Results previews a CSV file or the event's Google Sheet, checks every row, then saves new and changed
results. Importing again updates times rather than duplicating them. See [docs/results-import.md](docs/results-import.md)
for the sheet layout and the one-off Google service account setup.

## Adding teams and captains from a list

Admin → Teams and captains → **Add teams from a list** takes CSV, pasted or uploaded: team name, category, and
optionally the captain's email, one team per row, with an optional header row.

```
Team,Category,Captain email
Hilltop Harriers,Open,hilltop@example.com
Riverside Runners,Women,
```

- **Check first.** `POST /api/events/{id}/teams/import/preview` checks every row and saves nothing: unknown
  categories, bad emails, a team twice in the list. Teams already in the event are skipped, so a list can be added
  again after fixing problems. `POST .../teams/import` then saves the new teams in one transaction.
- **Race numbers.** Each new team gets the lowest free block of 15 numbers (1-14, 15-29, 30-44...), filling gaps left
  by deleted teams first (`BibBlocks` in the domain project). A club sometimes lends one of its teams a spare
  number from another. Results go to a number's team, so an administrator moves the spare first: on the borrowing
  team's page, "Add a spare number from another team" (`POST /api/teams/{id}/bibs`). Only a number nobody wears and
  nothing has been recorded under can move.
- **Captains.** An email with no account gets a captain's account with no password. One captain can run several
  teams. Nothing is emailed at this point.
- **Invites.** Admin → Accounts shows each account's sign-in status (Active, Invite not sent, Invited on a date).
  **Send invites** emails every captain not yet invited a "choose your password" link (`POST /api/users/invites`);
  each row also has **Send invite** / **Resend invite**. The link is a normal password-reset link, so it works once and
  expires after 48 hours (`AuthSetup.PasswordLinkLifetime`, which also applies to "Forgot your password?"); after that the captain can use "Forgot your password?". If email isn't set
  up on the server, nothing is sent and the page says so: set a starting password for them instead.

## Captains' corrections

A captain can correct their own team's result on a stage that has been run: who ran it (any of the team's bibs) and
their time, or "didn't finish", with an optional note. It goes to the organisers and changes nothing until one of them
approves it.

- **Captains:** the team page lists the team's result on each stage run so far, each with a **Correct** button
  (`/teams/{id}/stages/{stageId}/correction`). A team has at most one correction waiting per stage: sending another
  replaces it, and it can be withdrawn. Below the results, the team page says what became of earlier corrections,
  with the organiser's reason when one wasn't approved.
- **Organisers:** Admin → **Corrections** shows each waiting correction beside the result as it stands now, to
  **Approve** (copied onto the result: standings and every open results page update) or **Don't approve**, with an
  optional reason for the captain. The Admin menu shows how many are waiting, checked every minute. Nobody is emailed.
- **The Google Sheet:** an approved correction changes the result in the app only. If the sheet has the same mistake,
  fix it there too, or the next import's preview will offer to put the old result back.
- **API:** `PUT`/`DELETE /api/teams/{teamId}/stages/{stageId}/correction` and `GET /api/teams/{teamId}/corrections`
  (the team's captain or an administrator); `GET /api/events/{id}/corrections?status=Pending|Approved|Rejected`,
  `POST /api/corrections/{id}/approve` and `/reject` (administrators). Corrections are kept with who sent and
  checked them, as a record.

## Who can do what

| | Public | Captain | Administrator |
|---|---|---|---|
| Events, stages, team list, results | read | read | read and change |
| Import results (CSV or Google Sheet), correct results | - | - | yes |
| Leaderboard, a team's results | read | read | read |
| Mountains, course records | - | - | read |
| Check record breakers, accept or edit records | - | - | yes |
| A team's runners and bibs | - | own teams only | all teams |
| Add, edit and remove runners; rename the team | - | own teams only | all teams |
| Send a correction to a result (waits for approval) | - | own teams only | all teams |
| Approve or reject captains' corrections | - | - | yes |
| Early starters list (for timekeepers) | - | - | yes |
| Create and delete teams, assign captains, add teams from a list | - | - | yes |
| Manage accounts and roles, send captains' invites | - | - | yes |
| Spectator counts (Usage) | - | - | yes |

Every endpoint requires sign-in unless it is explicitly marked public (`.AllowAnonymous()`), so a new endpoint is
protected by default.

### Privacy and cookies

The public page `/privacy` (linked from every page's footer) lists every cookie and everything stored in the browser,
and the personal details the site holds. Everything stored is needed for something the visitor uses or asked for,
so no consent banner is needed under the UK's PECR "strictly necessary" exemption. **Keep the page up to date** when
adding a cookie or browser storage, and add a consent banner before adding anything like analytics, embedded maps
or videos, or social buttons.

### Sign-in protection

- **Lockout:** 5 wrong passwords (or sign-in codes) lock that account for 15 minutes.
- **Per-address limit:** at most 10 sign-in, code and reset-password requests a minute from one internet address;
  more get `429 Too Many Requests`. This stops one attacker trying a few passwords on every account, and floods of
  reset emails. Public pages are not limited.
- **Administrators sign in in two steps:** after the password, a 6-digit code is emailed to them (valid for a few
  minutes). They can tick "Don't ask for a code on this device for 30 days". Captains use just their password.
- Settings (`SignInProtection` section): `AdminTwoFactor` (default `true`) and `AttemptsPerMinute` (default `10`).
  In development the code appears in the API's console output (the dev email log). To skip it locally, run
  `dotnet user-secrets set "SignInProtection:AdminTwoFactor" false` in `api/GreenBelt.Api`.


## Project layout

| Project | Purpose |
|---|---|
| `GreenBelt.Domain` | Entities and pure rules (cutoffs, time parsing, ranking). No database or web code. |
| `GreenBelt.Data` | EF Core `DbContext`, Identity tables, migrations. |
| `GreenBelt.Api` | Minimal API endpoints, request/response DTOs, sign-in and authorization, OpenAPI. |
| `GreenBelt.Tests` | xUnit tests: domain rules, plus API tests that run the real app in memory (who can do what). |

## Database changes

```bash
cd api
dotnet ef migrations add <Name> --project GreenBelt.Data --startup-project GreenBelt.Api
```

## Checks on every pull request

GitHub Actions ([.github/workflows/ci.yml](.github/workflows/ci.yml)) builds and tests every PR and every push to
`main` on a fresh Linux machine:

- **API:** build, then the tests against a SQL Server container started just for the run. It also fails if the
  OpenAPI document in `web/openapi` wasn't regenerated after an API change.
- **Web:** checks the generated API types match that document, then typecheck, lint, tests and a production build.

## Production

See [docs/production.md](docs/production.md): one App Service serves the API and the React app, the settings it
needs, migrations on startup, creating the first administrator, and email. The Azure resources are described in
[`infra/main.bicep`](infra/main.bicep) and created by [`infra/deploy.ps1`](infra/deploy.ps1); every merge to `main`
that passes CI is deployed by the Deploy workflow.

To learn containers and Kubernetes, the same site also builds as a container image ([`Dockerfile`](Dockerfile)) and
runs on the Kubernetes cluster in Docker Desktop: see [docs/kubernetes.md](docs/kubernetes.md). CI checks that the
image builds and the Kubernetes files are valid.

## Data rules

Never commit real participants' names, email addresses or results. Use invented sample data,
and keep secrets (connection strings with passwords, API keys) out of the repository.
