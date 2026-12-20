using System.Net;
using System.Net.Http.Json;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Development;

namespace GreenBelt.Tests.Api;

[Collection(ApiCollection.Name)]
public class StageResultsTests(ApiFactory factory)
{
    [Fact]
    public async Task Early_starters_get_the_cutoff_plus_one_second_on_the_stage_they_declared_only()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var anonymous = factory.CreateClient();

        // In the sample data, each team's nth number runs stage n. Take Ridge Racers' first: it ran stage 1 (Saturday).
        var teams = await anonymous.GetFromJsonAsync<List<TeamSummaryDto>>("/api/events/1/teams");
        var team = await admin.GetFromJsonAsync<TeamDetailDto>($"/api/teams/{teams!.Single(t => t.Name == "Ridge Racers").Id}");
        var runner = team!.Runners.Single(r => r.BibNumber == team.Bibs[0].Number);
        var stages = await anonymous.GetFromJsonAsync<List<StageDto>>("/api/events/1/stages", ApiFactory.Json);
        var stage1 = stages!.Single(s => s.Number == 1);

        async Task<StageResultRowDto> RowAsync() =>
            (await anonymous.GetFromJsonAsync<StageResultsDto>($"/api/stages/{stage1.Id}/results"))!
                .Rows.Single(r => r.BibNumber == runner.BibNumber);

        async Task<HttpStatusCode> SetEarlyStartAsync(int? saturday, int? sunday) =>
            (await admin.PutAsJsonAsync($"/api/runners/{runner.Id}", new
            {
                runner.FirstName,
                runner.LastName,
                runner.CategoryId,
                runner.BibId,
                EarlyStartSaturdayStage = saturday,
                EarlyStartSundayStage = sunday,
            })).StatusCode;

        async Task<ImportRowDto> PreviewAsync()
        {
            var response = await admin.PostAsJsonAsync("/api/events/1/results/import/csv", new { text = $"1,{runner.BibNumber},1:00:00" });
            return Assert.Single((await response.Content.ReadFromJsonAsync<ImportPreviewDto>(ApiFactory.Json))!.Rows);
        }

        try
        {
            // An early start on Sunday's stage 12 only: the Saturday result is unaffected.
            Assert.Equal(HttpStatusCode.NoContent, await SetEarlyStartAsync(saturday: null, sunday: 12));
            Assert.False((await RowAsync()).EarlyStart);

            // Declared for a different Saturday stage: still a normal start here, and an import points it out.
            Assert.Equal(HttpStatusCode.NoContent, await SetEarlyStartAsync(saturday: 2, sunday: null));
            Assert.False((await RowAsync()).EarlyStart);
            Assert.Contains("Declared an early start on stage 2, not this one, so this counts as a normal start.", (await PreviewAsync()).Notes);

            // Declared for stage 1: counted as cutoff + 1s, behind everyone who made the cutoff.
            Assert.Equal(HttpStatusCode.NoContent, await SetEarlyStartAsync(saturday: 1, sunday: null));
            var row = await RowAsync();
            Assert.True(row.EarlyStart);
            Assert.False(row.CutoffApplied);
            Assert.Equal(stage1.Cutoff + TimeSpan.FromSeconds(1), row.CountedTime);
            Assert.Contains((await PreviewAsync()).Notes, n => n.StartsWith("Early starter:"));

            var all = (await anonymous.GetFromJsonAsync<StageResultsDto>($"/api/stages/{stage1.Id}/results"))!.Rows;
            Assert.All(all.Where(r => !r.EarlyStart), r => Assert.True(r.Position < row.Position));

            // The stage's timekeepers see them on the early starters list.
            var lists = (await admin.GetFromJsonAsync<List<StageEarlyStartersDto>>("/api/events/1/stages/early-starters", ApiFactory.Json))!;
            Assert.Equal(22, lists.Count);
            Assert.Contains(new EarlyStarterDto(runner.BibNumber, $"{runner.FirstName} {runner.LastName}", "Ridge Racers"), lists.Single(l => l.StageNumber == 1).Starters);
            Assert.DoesNotContain(lists.Where(l => l.StageNumber != 1), l => l.Starters.Any(x => x.BibNumber == runner.BibNumber));
        }
        finally
        {
            // Leave the shared test data as it was.
            await SetEarlyStartAsync(runner.EarlyStartSaturdayStage, runner.EarlyStartSundayStage);
        }
    }

    [Fact]
    public async Task Runners_over_the_cutoff_are_placed_by_the_time_they_ran_with_no_time_last()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var anonymous = factory.CreateClient();
        var stages = await anonymous.GetFromJsonAsync<List<StageDto>>("/api/events/1/stages", ApiFactory.Json);
        var stage = stages!.Single(s => s.Number == 3);
        async Task<List<StageResultRowDto>> RowsAsync() =>
            (await anonymous.GetFromJsonAsync<StageResultsDto>($"/api/stages/{stage.Id}/results", ApiFactory.Json))!.Rows.ToList();

        // The sample times run to 105% of the cutoff, so some runners count as the cutoff. Take one of them away
        // ("no time taken") to check it goes to the end of its group.
        var overCutoff = (await RowsAsync()).Where(r => r.CutoffApplied).ToList();
        Assert.True(overCutoff.Count >= 2, "the sample data should have runners over the cutoff");
        var noTime = overCutoff[0];
        var set = await admin.PutAsJsonAsync($"/api/stages/{stage.Id}/results/{noTime.BibNumber}", new { time = (TimeSpan?)null });
        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);

        try
        {
            var rows = await RowsAsync();
            var group = rows.Where(r => r.CountedTime == stage.Cutoff).ToList();

            // Everyone who made the cutoff is ahead; then the group by the time they ran, with no time last.
            Assert.All(rows.Where(r => r.CountedTime < stage.Cutoff), r => Assert.True(r.Position < group[0].Position));
            var timed = group.Where(r => r.RecordedTime is not null).ToList();
            Assert.Equal(timed.Select(r => r.RecordedTime).Order(), timed.Select(r => r.RecordedTime));
            Assert.Equal(noTime.BibNumber, group[^1].BibNumber);
            Assert.Null(group[^1].RecordedTime);
            Assert.Equal(group.Select(r => r.Position).Order(), group.Select(r => r.Position));
            Assert.True(group[^1].Position > group[^2].Position);
            Assert.All(group, r => Assert.Equal(stage.Cutoff, r.CountedTime)); // the cutoff is still what counts
        }
        finally
        {
            await admin.PutAsJsonAsync($"/api/stages/{stage.Id}/results/{noTime.BibNumber}", new { time = noTime.RecordedTime });
        }
    }

    [Fact]
    public async Task An_early_start_must_name_a_stage_on_the_right_day()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var teams = await admin.GetFromJsonAsync<List<TeamSummaryDto>>("/api/events/1/teams");
        var team = await admin.GetFromJsonAsync<TeamDetailDto>($"/api/teams/{teams!.Single(t => t.Name == "Meadow Milers").Id}");
        var runner = team!.Runners[0];

        async Task<HttpStatusCode> SetAsync(int? saturday, int? sunday) =>
            (await admin.PutAsJsonAsync($"/api/runners/{runner.Id}", new
            {
                runner.FirstName,
                runner.LastName,
                runner.CategoryId,
                runner.BibId,
                EarlyStartSaturdayStage = saturday,
                EarlyStartSundayStage = sunday,
            })).StatusCode;

        Assert.Equal(HttpStatusCode.BadRequest, await SetAsync(saturday: 12, sunday: null)); // a Sunday stage
        Assert.Equal(HttpStatusCode.BadRequest, await SetAsync(saturday: null, sunday: 3)); // a Saturday stage
        Assert.Equal(HttpStatusCode.BadRequest, await SetAsync(saturday: 99, sunday: null)); // no such stage
    }

    [Fact]
    public async Task Only_administrators_see_the_early_starters_list()
    {
        const string url = "/api/events/1/stages/early-starters";
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(url)).StatusCode);
        var captain = await factory.SignedInClientAsync(DevelopmentSeeder.CaptainEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await captain.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Stages_report_their_day_as_text()
    {
        var json = await factory.CreateClient().GetStringAsync("/api/events/1/stages");
        Assert.Contains("\"day\":\"Saturday\"", json);
        Assert.Contains("\"day\":\"Sunday\"", json);
    }
}
