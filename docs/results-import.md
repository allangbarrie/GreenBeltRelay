# Importing results

Admin → **Results** imports a whole sheet of results at once. It works the same whether the rows come from a CSV
file or the event's Google Sheet:

1. **Preview.** Every row is checked against the event, and nothing is saved yet. The preview says whether each row
   is **New**, an **Update** (a different time is already saved, which the preview shows), **Unchanged**, or has a
   **Problem**. A row has a problem when:
   - its stage or bib is unknown, or its time can't be read;
   - the same stage and bib appear twice in the sheet;
   - **more than one runner from a team is on the same stage**. That can be two bibs from one team in the sheet (neither
     is saved, because it can't be known which is wrong), or a bib from a team that already has a result saved on that
     stage. Remove the wrong result on the stage page, then import again.

   A team has one runner per stage, and its total adds up its stage times, so a second runner would be counted twice.
   Entering a result by hand follows the same rule.
   Notes point out things worth checking:
   - a bib with no runner;
   - a time over the cutoff;
   - an early starter, or a runner who declared an early start on a different stage that day;
   - a bib with two results on the same day.
   Under the table, **Still missing after this import** lists any teams that would have no result on the stages in
   the file once it's saved, because every team runs every stage.
2. **Save.** New and updated rows are saved together. Rows with problems are skipped: fix them in the sheet and
   import again. Importing the same sheet again doesn't create duplicates, because there is only ever one result
   per stage and bib.

The Results page also shows **Missing results**: for each stage that has any results so far, the teams that have
none yet. Each stage links to where you can enter the missing time.

If a team had **no runner** on a stage, choose **Mark no runner** (on the Missing results list, or on the stage's page).
The team gets a "no runner" entry, shown on the results as "No runner" and counted as the stage cutoff + 3 seconds (the event's no-runner penalty; see Penalties on the event's admin page).
If the runner's time turns up after all, import or enter it: it replaces the entry, and the preview says so.

To add a missing time or correct one by hand, choose the stage under **Enter or correct results by stage**.

## Importing during the race

Import the whole sheet again after each stage. Results already saved show as **Unchanged**, the new stage's results
are **New**, and any time corrected in the sheet since the last import is an **Update**. Stages that haven't been run
yet (no bibs typed) are skipped, and *Still missing after this import* shows who is still out on the course.

The sheet is the master copy. Worth knowing:

- **A bib with no time yet counts as the cutoff.** A blank time means "finished, but no time was taken", so a runner
  whose bib is typed before their time is saved at the cutoff. The next import, with the time typed, replaces it.
  To keep the leaderboard right throughout, import once a stage's times are complete.
- **Importing never deletes a result.** If a mistyped bib is corrected in the sheet, the result saved for the wrong
  bib stays: delete it on the stage page. (If that team's real runner on the stage turns up, the preview flags it,
  so it doesn't go unnoticed.)
- **A real time in the sheet replaces one entered by hand.** If the sheet shows a different time for the runner,
  importing again replaces the hand-entered one. A blank, or the cutoff, in the sheet keeps it. So make corrections
  in the sheet where you can.

## Sheet layout

Two layouts are read. Either way only the **bib** and **time** a timekeeper typed matter; other columns (team names,
positions, adjusted times) are ignored.

### The timekeepers' sheet: one block per stage

This is the layout of the Google Sheet the timekeepers use, with every stage one below the other on one tab:

```
Green Belt Relay - Stage 4 Results          ← title: the stage number is read from here
Start time       8:30                       ← rows about the stage: ignored
Cutoff (clock)   10:48
     Pos  Bib   Time      Team     Adjusted Time   ← header: finds the Bib and Time columns
4    1    816   1:11:45   ...      1:11:45
4    2    195   DNF       ...
```

- A **title** is a row whose only filled cell names the stage, such as "Green Belt Relay - Stage 4 Results".
- The **header** after it must have a column whose name contains "Bib" and one whose name contains "Time" ("Time" or
  "Recorded Time"). A column called "Adjusted Time" is never read: it's a formula that caps the time at the cutoff,
  and the app applies the cutoff itself.
- Rows with neither a bib nor a time (spare rows the formulas fill in) are skipped. So is everything above the first
  title, such as the instructions.

### A flat table

One row per result, with the stage in a column of its own: the old app's CSV format, and handy for a few corrections.

- **Without a header row**, the columns must be in the order stage, bib, time.
- **With a header row** (for example `Stage, Bib, Time`), the columns are found by name. They can be in any order,
  and other columns, such as runner names, are ignored.
- The stage can be `4` or `Stage 4`.

### Times

- Times are `h:mm:ss`, for example `1:02:44`.
- **`DNF`** (any case) is a runner who started but didn't finish. They count as the stage cutoff + 2 seconds (the
  event's DNF penalty).
- **A blank time, or the cutoff itself**, means the runner finished but no time was taken. Timekeepers can't wait at
  the finish for the slowest runners and early starters, and often type the cutoff for them (for example `2:01:00`
  on a stage whose cutoff is 2:01:00). The runner counts as the cutoff, or the cutoff + 1 second for an early starter,
  which is what they'd count as anyway.
- If the real time turns up later, for example when a captain texts it in, enter it on the stage's page. It's shown
  on hover but doesn't change what counts. Importing the sheet again, still blank or showing the cutoff, keeps a time
  entered this way.
- Early starters and teams with no runner aren't marked in the sheet. An early start is set on the runner's details
  (with the stage); a team with no runner is added from the stage's page.
- Row numbers in the preview match the sheet's own row numbers.

[sample-results.csv](sample-results.csv) is an example that fits the development sample data. It includes two rows
with problems, so you can see how they're reported.

## Setting up Google Sheets import

The API reads the sheet as a **service account**. A service account is a Google identity that belongs to the app, not
to a person. You share the sheet with its email address, just as you would with a colleague. Nobody signs in to
Google in the browser, and the key stays on the server.

### One-off setup in Google Cloud

1. Go to https://console.cloud.google.com and create a project (for example "Green Belt Relay").
2. **APIs & Services → Library**: enable the **Google Sheets API**.
3. **IAM & Admin → Service accounts → Create service account**. Name it something like `results-import`. It needs
   no roles.
4. Open the service account, go to **Keys → Add key → Create new key → JSON**, and download it. The key works like a
   password:
   - Don't put it in the repository. `.gitignore` already ignores `*service-account*.json`.
   - Don't email it.

### Give the key to the API

Locally, use user-secrets. They're stored in your Windows profile, outside the repository:

```bash
cd api/GreenBelt.Api
dotnet user-secrets set "GoogleSheets:ServiceAccountKeyFile" "C:/path/to/results-import-service-account.json"
```

In Azure, the key goes in Key Vault and the app setting refers to it, so the key itself never appears in the app's
settings. Once (the vault's name is `<name>-kv`, normally `greenbeltrelay-kv`):

```powershell
az keyvault secret set --vault-name greenbeltrelay-kv --name google-sheets-service-account-key `
    --file C:/path/to/results-import-service-account.json
./infra/deploy.ps1 -AdminEmail <organiser's address> -GoogleSheetsKeyInVault
```

Running the deploy script with `-GoogleSheetsKeyInVault` adds the app setting that refers to the secret, and
restarts the app. After that, delete the downloaded file. To replace the key later, run `az keyvault secret set`
again and restart the web app.

The API logs nothing about the key. Admin → Events → (event) → **Results sheet** shows the service account's email
address once the key is in place.

### Each year

1. Create or copy the timekeepers' sheet.
2. **Share** it with the service account's email address, with Viewer access.
3. Paste the sheet's link into the event's **Results sheet** setting. If the link includes `#gid=…`, that tab is
   read. Otherwise the first tab is read.
