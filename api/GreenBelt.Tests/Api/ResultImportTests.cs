using System.Net;
using System.Net.Http.Json;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Development;

namespace GreenBelt.Tests.Api;

/// <summary>
/// Results import against the sample data: 60 teams, each with 15 numbers (team 1 has 1-14, team 2 15-29, and so on)
/// and 11 runners on its first 11 numbers, so the last few are spares. Results are on stages 1-5 only, where each
/// team's nth number ran stage n. These tests write to Sunday stages 20-22 and remove what they add.
/// </summary>
[Collection(ApiCollection.Name)]
public class ResultImportTests(ApiFactory factory)
{
    const int EventId = 1;

    async Task<HttpClient> AdminAsync() => await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);

    async Task<int> StageIdAsync(int number) =>
        (await factory.CreateClient().GetFromJsonAsync<List<StageDto>>($"/api/events/{EventId}/stages", ApiFactory.Json))!
            .Single(s => s.Number == number).Id;

    async Task<IReadOnlyList<StageResultRowDto>> ResultsAsync(int stageNumber) =>
        (await factory.CreateClient().GetFromJsonAsync<StageResultsDto>($"/api/stages/{await StageIdAsync(stageNumber)}/results"))!.Rows;

    static async Task<ImportPreviewDto> PreviewCsvAsync(HttpClient client, string csv)
    {
        var response = await client.PostAsJsonAsync($"/api/events/{EventId}/results/import/csv", new { text = csv });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ImportPreviewDto>(ApiFactory.Json))!;
    }

    static Task<HttpResponseMessage> SaveAsync(HttpClient client, params (int Stage, int Bib, string Time)[] results) =>
        client.PostAsJsonAsync($"/api/events/{EventId}/results", new
        {
            results = results.Select(r => new { stageNumber = r.Stage, bibNumber = r.Bib, time = r.Time }),
        });

    [Fact]
    public async Task Preview_checks_every_row_against_the_event_and_saves_nothing()
    {
        var admin = await AdminAsync();
        var bib1Stage1 = (await ResultsAsync(1)).Single(r => r.BibNumber == 1);

        var preview = await PreviewCsvAsync(admin, $"""
            Stage,Bib,Time
            Stage 1,1,{bib1Stage1.RecordedTime:h\:mm\:ss}
            2,2,0:30:00
            21,5,1:00:00
            21,5,1:01:00
            21,9999,1:00:00
            30,6,1:00:00
            21,6,soon
            22,7,9:00:00
            """);

        Assert.Equal(
            [
                (2, ImportStatus.Unchanged, null),
                (3, ImportStatus.Update, null),
                (4, ImportStatus.New, null),
                (5, ImportStatus.Error, "Bib 5 on stage 21 is already on line 4."),
                (6, ImportStatus.Error, "Bib 9999 isn't issued to any team."),
                (7, ImportStatus.Error, "Stage 30 isn't in this event."),
                (8, ImportStatus.Error, "\"soon\" isn't a time. Use h:mm:ss, e.g. 1:02:44, DNF, or leave it blank."),
                (9, ImportStatus.New, null),
            ],
            preview.Rows.Select(r => (r.Line, r.Status, r.Error)));
        Assert.Equal((2, 1, 1, 4), (preview.New, preview.Updates, preview.Unchanged, preview.Errors));

        var update = preview.Rows.Single(r => r.Line == 3);
        Assert.NotNull(update.CurrentTime);
        Assert.NotNull(update.Team);
        Assert.NotNull(update.Runner);
        Assert.Contains(preview.Rows.Single(r => r.Line == 9).Notes, n => n.StartsWith("Over the cutoff") || n.StartsWith("Early starter"));

        Assert.DoesNotContain(await ResultsAsync(21), r => r.BibNumber == 5); // preview only
    }

    [Fact]
    public async Task Preview_notes_a_bib_with_two_results_on_the_same_day()
    {
        var preview = await PreviewCsvAsync(await AdminAsync(), "20,8,1:00:00\n22,8,1:00:00\n");
        Assert.DoesNotContain(preview.Rows[0].Notes, n => n.Contains("also has"));
        Assert.Contains("Bib 8 also has a Sunday result on stage 20.", preview.Rows[1].Notes);
    }

    [Fact]
    public async Task A_spare_number_is_accepted_and_noted_as_having_no_runner_yet()
    {
        // Team 1 has numbers 1-14 and runners on 1-11, so 12 is a spare: a runner may be added after the race.
        var row = Assert.Single((await PreviewCsvAsync(await AdminAsync(), "21,12,1:00:00\n")).Rows);
        Assert.Equal(ImportStatus.New, row.Status);
        Assert.Null(row.Runner);
        Assert.Contains("No runner has this bib yet.", row.Notes);
    }

    [Fact]
    public async Task Two_runners_from_one_team_on_the_same_stage_are_both_rejected()
    {
        // Bibs 1 and 2 belong to the same team. Which one is the mistake can't be known, so neither is saved.
        var preview = await PreviewCsvAsync(await AdminAsync(), "21,1,1:00:00\n21,2,1:01:00\n21,16,1:02:00\n");

        Assert.Equal([ImportStatus.Error, ImportStatus.Error, ImportStatus.New], preview.Rows.Select(r => r.Status));
        Assert.All(preview.Rows.Take(2), r => Assert.Contains("has more than one runner on stage 21: bib 1 (row 1), bib 2 (row 2).", r.Error));
    }

    [Fact]
    public async Task A_runner_on_a_stage_where_a_teammate_already_has_a_result_is_rejected()
    {
        // The sample data has bib 1 (team 1) on stage 1. Bib 2 is the same team.
        var admin = await AdminAsync();
        var preview = await PreviewCsvAsync(admin, "1,2,0:59:00\n");
        var row = Assert.Single(preview.Rows);
        Assert.Equal(ImportStatus.Error, row.Status);
        Assert.EndsWith("already has a result on stage 1 from bib 1. If this one is right, remove that result first.", row.Error);

        // Entering it by hand is refused for the same reason.
        var byHand = await admin.PutAsJsonAsync($"/api/stages/{await StageIdAsync(1)}/results/2", new { time = "00:59:00" });
        Assert.Equal(HttpStatusCode.BadRequest, byHand.StatusCode);
        Assert.Contains("already has a result on this stage from bib 1", await byHand.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Preview_lists_teams_that_would_still_have_no_result_on_the_stages_in_the_sheet()
    {
        var teams = (await factory.CreateClient().GetFromJsonAsync<List<TeamSummaryDto>>($"/api/events/{EventId}/teams"))!;
        var team1 = teams.Single(t => t.FirstBib == 1).Name;

        var preview = await PreviewCsvAsync(await AdminAsync(), "21,1,1:00:00\n21,9999,1:00:00\n");

        var missing = Assert.Single(preview.Missing);
        Assert.Equal(21, missing.StageNumber);
        Assert.Equal(teams.Count - 1, missing.Teams.Count); // everyone except team 1; the bad row covers nobody
        Assert.DoesNotContain(team1, missing.Teams);
    }

    [Fact]
    public async Task Missing_results_lists_teams_without_a_result_on_stages_that_have_results()
    {
        // The sample data has results on stages 1-5 for every team except the last, which has no stage 5 result.
        var admin = await AdminAsync();
        var missing = (await admin.GetFromJsonAsync<List<MissingResultsDto>>($"/api/events/{EventId}/results/missing"))!;

        var stage5 = Assert.Single(missing);
        Assert.Equal(5, stage5.StageNumber);
        Assert.Single(stage5.Teams);

        var captain = await factory.SignedInClientAsync(DevelopmentSeeder.CaptainEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await captain.GetAsync($"/api/events/{EventId}/results/missing")).StatusCode);
    }

    [Fact]
    public async Task A_team_with_no_runner_on_a_stage_gets_the_cutoff_until_a_real_time_replaces_it()
    {
        var admin = await AdminAsync();
        var anonymous = factory.CreateClient();
        var stages = (await anonymous.GetFromJsonAsync<List<StageDto>>($"/api/events/{EventId}/stages", ApiFactory.Json))!;
        var stage5 = stages.Single(s => s.Number == 5);

        // The sample data leaves the last team without a stage 5 result, so it's missing and unplaced.
        var missing = (await admin.GetFromJsonAsync<List<MissingResultsDto>>($"/api/events/{EventId}/results/missing"))!;
        var teamName = Assert.Single(Assert.Single(missing).Teams);
        var teams = (await anonymous.GetFromJsonAsync<List<TeamSummaryDto>>($"/api/events/{EventId}/teams"))!;
        var team = teams.Single(t => t.Name == teamName);

        // Give every team without an entry the cutoff; repeating it adds nothing.
        var added = await admin.PostAsJsonAsync($"/api/stages/{stage5.Id}/no-runner", new { teamIds = (int[]?)null });
        Assert.Equal(new NoRunnerResultDto(1), await added.Content.ReadFromJsonAsync<NoRunnerResultDto>());
        var again = await admin.PostAsJsonAsync($"/api/stages/{stage5.Id}/no-runner", new { teamIds = new[] { team.Id } });
        Assert.Equal(new NoRunnerResultDto(0), await again.Content.ReadFromJsonAsync<NoRunnerResultDto>());

        Assert.Empty((await admin.GetFromJsonAsync<List<MissingResultsDto>>($"/api/events/{EventId}/results/missing"))!);
        var row = (await ResultsAsync(5)).Single(r => r.TeamId == team.Id);
        Assert.True(row.NoRunner);
        Assert.Null(row.BibNumber);
        Assert.Equal("No runner", row.Runner);
        Assert.Equal(stage5.Cutoff + TimeSpan.FromSeconds(3), row.CountedTime);

        // The team is now placed, with the cutoff counted for stage 5.
        var board = (await anonymous.GetFromJsonAsync<LeaderboardDto>($"/api/events/{EventId}/leaderboard", ApiFactory.Json))!;
        Assert.All(board.Rows, r => Assert.NotNull(r.Position));

        // A real time for the team's runner replaces the entry rather than being refused as a second runner.
        var bib = team.FirstBib!.Value + 4; // bib n of each team runs stage n in the sample data
        var preview = await PreviewCsvAsync(admin, $"5,{bib},1:30:00\n");
        var update = Assert.Single(preview.Rows);
        Assert.Equal(ImportStatus.Update, update.Status);
        Assert.Contains("Replaces the team's \"no runner\" entry.", update.Notes);

        var saved = await SaveAsync(admin, (5, bib, "01:30:00"));
        Assert.Equal(new SaveResultsDto(0, 1, 0), await saved.Content.ReadFromJsonAsync<SaveResultsDto>());
        row = (await ResultsAsync(5)).Single(r => r.TeamId == team.Id);
        Assert.Equal((false, (int?)bib), (row.NoRunner, row.BibNumber));

        // Back to the sample data: no stage 5 result for this team.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/stages/{stage5.Id}/teams/{team.Id}/result")).StatusCode);
    }

    [Fact]
    public async Task Entering_a_time_by_hand_replaces_a_no_runner_entry()
    {
        var admin = await AdminAsync();
        var stage20 = await StageIdAsync(20);
        var teams = (await factory.CreateClient().GetFromJsonAsync<List<TeamSummaryDto>>($"/api/events/{EventId}/teams"))!;
        var team = teams.Single(t => t.FirstBib == 1);

        await admin.PostAsJsonAsync($"/api/stages/{stage20}/no-runner", new { teamIds = new[] { team.Id } });
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/stages/{stage20}/results/3", new { time = "00:55:00" })).StatusCode);

        var row = Assert.Single(await ResultsAsync(20));
        Assert.Equal((false, (int?)3, TimeSpan.Parse("00:55:00")), (row.NoRunner, row.BibNumber, row.RecordedTime));

        await admin.DeleteAsync($"/api/stages/{stage20}/teams/{team.Id}/result");
    }

    [Fact]
    public async Task A_runner_who_did_not_finish_counts_as_the_cutoff()
    {
        var admin = await AdminAsync();
        var stages = (await factory.CreateClient().GetFromJsonAsync<List<StageDto>>($"/api/events/{EventId}/stages", ApiFactory.Json))!;
        var stage21 = stages.Single(s => s.Number == 21);

        // DNF in the time column of a sheet.
        var preview = await PreviewCsvAsync(admin, "21,4,DNF\n");
        var row = Assert.Single(preview.Rows);
        Assert.Equal((ImportStatus.New, true, (TimeSpan?)null), (row.Status, row.DidNotFinish, row.RecordedTime));
        Assert.Contains(row.Notes, n => n.StartsWith("Did not finish: counts as the cutoff + 2 seconds"));

        var saved = await admin.PostAsJsonAsync($"/api/events/{EventId}/results", new
        {
            results = new[] { new { stageNumber = 21, bibNumber = 4, time = (string?)null, didNotFinish = true } },
        });
        Assert.Equal(new SaveResultsDto(1, 0, 0), await saved.Content.ReadFromJsonAsync<SaveResultsDto>());

        var result = Assert.Single(await ResultsAsync(21));
        Assert.True(result.DidNotFinish);
        Assert.False(result.CutoffApplied);
        Assert.Equal(stage21.Cutoff + TimeSpan.FromSeconds(2), result.CountedTime); // early starter or not

        // Importing the same DNF again changes nothing; a real time for the runner replaces it.
        Assert.Equal(ImportStatus.Unchanged, Assert.Single((await PreviewCsvAsync(admin, "21,4,dnf\n")).Rows).Status);
        var corrected = Assert.Single((await PreviewCsvAsync(admin, "21,4,1:05:00\n")).Rows);
        Assert.Equal((ImportStatus.Update, true), (corrected.Status, corrected.CurrentDidNotFinish));

        // By hand: a time, then flagged as not finishing.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/stages/{stage21.Id}/results/4", new { time = "01:05:00" })).StatusCode);
        Assert.False(Assert.Single(await ResultsAsync(21)).DidNotFinish);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/stages/{stage21.Id}/results/4", new { time = (string?)null, didNotFinish = true })).StatusCode);
        var dnf = Assert.Single(await ResultsAsync(21));
        Assert.Equal((true, (TimeSpan?)null), (dnf.DidNotFinish, dnf.RecordedTime)); // a DNF has no time of its own

        await admin.DeleteAsync($"/api/stages/{stage21.Id}/results/4");
    }

    [Fact]
    public async Task A_runner_with_no_time_counts_as_the_cutoff_until_the_time_is_added()
    {
        var admin = await AdminAsync();
        var stages = (await factory.CreateClient().GetFromJsonAsync<List<StageDto>>($"/api/events/{EventId}/stages", ApiFactory.Json))!;
        var stage22 = stages.Single(s => s.Number == 22);

        // The timekeepers had gone home: a blank time in the sheet.
        var row = Assert.Single((await PreviewCsvAsync(admin, "Stage,Bib,Time\n22,6,\n")).Rows);
        Assert.Equal((ImportStatus.New, (TimeSpan?)null, false), (row.Status, row.RecordedTime, row.DidNotFinish));
        Assert.Contains(row.Notes, n => n.StartsWith("No time: counts as the cutoff") || n.StartsWith("Early starter"));

        var saved = await admin.PostAsJsonAsync($"/api/events/{EventId}/results", new
        {
            results = new[] { new { stageNumber = 22, bibNumber = 6, time = (string?)null } },
        });
        Assert.Equal(new SaveResultsDto(1, 0, 0), await saved.Content.ReadFromJsonAsync<SaveResultsDto>());

        var result = Assert.Single(await ResultsAsync(22));
        Assert.Null(result.RecordedTime);
        var counts = result.EarlyStart ? stage22.Cutoff + TimeSpan.FromSeconds(1) : stage22.Cutoff;
        Assert.Equal((counts, !result.EarlyStart), (result.CountedTime, result.CutoffApplied));

        // A captain texts the time in: it's kept and shown, but still counts as the cutoff, as it's over it.
        var late = stage22.Cutoff + TimeSpan.FromMinutes(7);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/stages/{stage22.Id}/results/6", new { time = late })).StatusCode);
        result = Assert.Single(await ResultsAsync(22));
        Assert.Equal((late, counts), (result.RecordedTime!.Value, result.CountedTime));

        // Importing the sheet again, still blank, keeps that time.
        var again = Assert.Single((await PreviewCsvAsync(admin, "Stage,Bib,Time\n22,6,\n")).Rows);
        Assert.Equal(ImportStatus.Unchanged, again.Status);
        Assert.Contains(again.Notes, n => n.StartsWith("No time in the sheet: keeps the saved time"));

        // By hand, a blank time is allowed too.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/stages/{stage22.Id}/results/6", new { time = (string?)null })).StatusCode);
        Assert.Null(Assert.Single(await ResultsAsync(22)).RecordedTime);

        await admin.DeleteAsync($"/api/stages/{stage22.Id}/results/6");
    }

    [Fact]
    public async Task An_admin_can_change_the_events_penalties()
    {
        var admin = await AdminAsync();
        var stages = (await factory.CreateClient().GetFromJsonAsync<List<StageDto>>($"/api/events/{EventId}/stages", ApiFactory.Json))!;
        var stage21 = stages.Single(s => s.Number == 21);
        var url = $"/api/events/{EventId}/penalties";

        // Anyone can see them, as they explain the results; only administrators can change them.
        var ev = (await factory.CreateClient().GetFromJsonAsync<EventDto>($"/api/events/{EventId}", ApiFactory.Json))!;
        Assert.Equal(new PenaltiesDto(1, 2, 3), ev.Penalties);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PutAsJsonAsync(url, new PenaltiesDto(10, 20, 30))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(url, new PenaltiesDto(-1, 20, 30))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(url, new PenaltiesDto(1, 2, 3601))).StatusCode);

        await admin.PostAsJsonAsync($"/api/stages/{stage21.Id}/no-runner", new { teamIds = (int[]?)null });
        try
        {
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(url, new PenaltiesDto(10, 20, 30))).StatusCode);
            Assert.Equal(new PenaltiesDto(10, 20, 30), (await factory.CreateClient().GetFromJsonAsync<EventDto>($"/api/events/{EventId}", ApiFactory.Json))!.Penalties);

            // Counted times follow straight away: they're worked out when read, never stored.
            Assert.All(await ResultsAsync(21), r => Assert.Equal(stage21.Cutoff + TimeSpan.FromSeconds(30), r.CountedTime));
            var note = Assert.Single((await PreviewCsvAsync(admin, "21,4,DNF\n")).Rows).Notes;
            Assert.Contains(note, n => n.StartsWith("Did not finish: counts as the cutoff + 20 seconds"));
        }
        finally
        {
            await admin.PutAsJsonAsync(url, new PenaltiesDto(1, 2, 3));
            foreach (var row in await ResultsAsync(21))
            {
                await admin.DeleteAsync($"/api/stages/{stage21.Id}/teams/{row.TeamId}/result");
            }
        }
    }

    [Fact]
    public async Task Saving_twice_updates_the_result_instead_of_adding_another()
    {
        var admin = await AdminAsync();

        var first = await SaveAsync(admin, (21, 7, "01:00:00"));
        Assert.Equal(new SaveResultsDto(1, 0, 0), await first.Content.ReadFromJsonAsync<SaveResultsDto>());

        var corrected = await SaveAsync(admin, (21, 7, "01:05:00"));
        Assert.Equal(new SaveResultsDto(0, 1, 0), await corrected.Content.ReadFromJsonAsync<SaveResultsDto>());

        var again = await SaveAsync(admin, (21, 7, "01:05:00"));
        Assert.Equal(new SaveResultsDto(0, 0, 1), await again.Content.ReadFromJsonAsync<SaveResultsDto>());

        var row = Assert.Single(await ResultsAsync(21), r => r.BibNumber == 7);
        Assert.Equal(TimeSpan.Parse("01:05:00"), row.RecordedTime);

        var stage21 = await StageIdAsync(21);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/stages/{stage21}/results/7")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/api/stages/{stage21}/results/7")).StatusCode);
    }

    [Fact]
    public async Task Save_rejects_the_whole_request_if_any_row_is_invalid()
    {
        var admin = await AdminAsync();
        var response = await SaveAsync(admin, (21, 10, "01:00:00"), (21, 9999, "01:00:00"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Results[1]", await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(await ResultsAsync(21), r => r.BibNumber == 10);
    }

    [Fact]
    public async Task An_admin_can_set_a_single_result_by_hand()
    {
        var admin = await AdminAsync();
        var stage20 = await StageIdAsync(20);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/stages/{stage20}/results/11", new { time = "00:48:30" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/stages/{stage20}/results/11", new { time = "00:49:30" })).StatusCode);
        Assert.Equal(TimeSpan.Parse("00:49:30"), Assert.Single(await ResultsAsync(20), r => r.BibNumber == 11).RecordedTime);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/stages/{stage20}/results/9999", new { time = "00:48:30" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/stages/{stage20}/results/11", new { time = "00:00:00" })).StatusCode);

        await admin.DeleteAsync($"/api/stages/{stage20}/results/11");
    }

    [Fact]
    public async Task Sheet_import_reads_the_events_sheet_through_the_same_checks()
    {
        var admin = await AdminAsync();
        const string url = "https://docs.google.com/spreadsheets/d/1AbCdEfGhIjKlMnOpQrStUvWxYz0123456789_-/edit#gid=0";

        // A link that isn't a Google Sheet is refused.
        var bad = await admin.PutAsJsonAsync($"/api/events/{EventId}/results-sheet", new { url = "https://example.com/results" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/events/{EventId}/results-sheet", new { url })).StatusCode);
        var sheet = await admin.GetFromJsonAsync<ResultsSheetDto>($"/api/events/{EventId}/results-sheet");
        Assert.Equal(url, sheet!.Url);
        Assert.Equal(factory.Sheets.ServiceAccountEmail, sheet.ServiceAccountEmail);

        factory.Sheets.Rows = [["Bib", "Runner", "Stage", "Time"], ["12", "Anyone", "Stage 22", "1:10:00"], ["", "", "", ""], ["13", "", "22", "late"]];
        var response = await admin.PostAsync($"/api/events/{EventId}/results/import/sheet", null);
        var preview = (await response.Content.ReadFromJsonAsync<ImportPreviewDto>(ApiFactory.Json))!;

        Assert.Equal([(2, ImportStatus.New), (4, ImportStatus.Error)], preview.Rows.Select(r => (r.Line, r.Status)));

        // Clearing the link turns sheet import off for the event.
        await admin.PutAsJsonAsync($"/api/events/{EventId}/results-sheet", new { url = (string?)null });
        var off = await admin.PostAsync($"/api/events/{EventId}/results/import/sheet", null);
        Assert.Equal(HttpStatusCode.BadRequest, off.StatusCode);
        Assert.Contains("no results sheet", await off.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_timekeepers_sheet_imports_and_a_typed_cutoff_means_no_time()
    {
        var admin = await AdminAsync();
        var stages = (await factory.CreateClient().GetFromJsonAsync<List<StageDto>>($"/api/events/{EventId}/stages", ApiFactory.Json))!;
        var stage20 = stages.Single(s => s.Number == 20);
        var cutoff = $"{(int)stage20.Cutoff.TotalHours}:{stage20.Cutoff:mm\\:ss}";
        await admin.PutAsJsonAsync($"/api/events/{EventId}/results-sheet",
            new { url = "https://docs.google.com/spreadsheets/d/1AbCdEfGhIjKlMnOpQrStUvWxYz0123456789_-/edit#gid=0" });

        // One block per stage, as the timekeepers lay it out. Bib 8 has the cutoff typed in: no time was taken.
        factory.Sheets.Rows =
        [
            ["", "Green Belt Relay - Stage 20 Results"],
            ["20", "Cutoff (clock)", "", "14:05"],
            ["Column 24", "Pos", "Bib ", "Time", "Team", "Adjusted Time"],
            ["20", "1", "8", cutoff, "Team", cutoff],
        ];
        async Task<ImportRowDto> PreviewSheetAsync() =>
            Assert.Single((await (await admin.PostAsync($"/api/events/{EventId}/results/import/sheet", null))
                .Content.ReadFromJsonAsync<ImportPreviewDto>(ApiFactory.Json))!.Rows);

        var row = await PreviewSheetAsync();
        Assert.Equal((4, 20, 8, ImportStatus.New, (TimeSpan?)null), (row.Line, row.StageNumber, row.BibNumber, row.Status, row.RecordedTime));
        Assert.Contains(row.Notes, n => n.StartsWith("The cutoff, so taken as no time") || n.StartsWith("Early starter"));

        await SaveAsync(admin, (20, 8, cutoff));
        Assert.Null(Assert.Single(await ResultsAsync(20)).RecordedTime);

        // A captain texts the real time in; importing the sheet again (still showing the cutoff) keeps it.
        var real = stage20.Cutoff + TimeSpan.FromMinutes(4);
        await admin.PutAsJsonAsync($"/api/stages/{stage20.Id}/results/8", new { time = real });
        var again = await PreviewSheetAsync();
        Assert.Equal(ImportStatus.Unchanged, again.Status);
        Assert.Equal(real, Assert.Single(await ResultsAsync(20)).RecordedTime);

        await admin.DeleteAsync($"/api/stages/{stage20.Id}/results/8");
        await admin.PutAsJsonAsync($"/api/events/{EventId}/results-sheet", new { url = (string?)null });
    }

    [Fact]
    public async Task Captains_cannot_import_or_change_results()
    {
        var captain = await factory.SignedInClientAsync(DevelopmentSeeder.CaptainEmail);
        var stage20 = await StageIdAsync(20);

        Assert.Equal(HttpStatusCode.Forbidden, (await captain.PostAsJsonAsync($"/api/events/{EventId}/results/import/csv", new { text = "20,1,1:00:00" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SaveAsync(captain, (20, 1, "01:00:00"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await captain.PutAsJsonAsync($"/api/stages/{stage20}/results/1", new { time = "01:00:00" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await captain.GetAsync($"/api/events/{EventId}/results-sheet")).StatusCode);
    }

    [Fact]
    public async Task A_new_event_can_copy_last_years_stages_once()
    {
        var admin = await AdminAsync();
        var created = await admin.PostAsJsonAsync("/api/events", new { name = "Copy test", year = 2099, startDate = "2099-05-16" });
        var ev = (await created.Content.ReadFromJsonAsync<EventDto>())!;

        var copy = await admin.PostAsJsonAsync($"/api/events/{ev.Id}/stages/copy", new { sourceEventId = EventId });
        Assert.Equal(HttpStatusCode.OK, copy.StatusCode);
        var stages = (await copy.Content.ReadFromJsonAsync<List<StageDto>>(ApiFactory.Json))!;
        var original = (await admin.GetFromJsonAsync<List<StageDto>>($"/api/events/{EventId}/stages", ApiFactory.Json))!;
        Assert.Equal(
            original.Select(s => (s.Number, s.Name, s.Day, s.Cutoff, s.IsMountainStage)),
            stages.Select(s => (s.Number, s.Name, s.Day, s.Cutoff, s.IsMountainStage)));

        var twice = await admin.PostAsJsonAsync($"/api/events/{ev.Id}/stages/copy", new { sourceEventId = EventId });
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);

        await admin.DeleteAsync($"/api/events/{ev.Id}");
    }
}
