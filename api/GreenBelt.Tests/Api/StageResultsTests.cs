using System.Net;
using System.Net.Http.Json;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Development;

namespace GreenBelt.Tests.Api;

[Collection(ApiCollection.Name)]
public class StageResultsTests(ApiFactory factory)
{
    [Fact]
    public async Task Early_starters_get_the_cutoff_plus_one_second_on_their_day_only()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var anonymous = factory.CreateClient();

        // In the sample data, bib n of each team runs stage n. Take Ridge Racers' first bib: it ran stage 1 (Saturday).
        var teams = await anonymous.GetFromJsonAsync<List<TeamSummaryDto>>("/api/events/1/teams");
        var team = await admin.GetFromJsonAsync<TeamDetailDto>($"/api/teams/{teams!.Single(t => t.Name == "Ridge Racers").Id}");
        var runner = team!.Runners.Single(r => r.BibNumber == team.Bibs[0].Number);
        var stages = await anonymous.GetFromJsonAsync<List<StageDto>>("/api/events/1/stages", ApiFactory.Json);
        var stage1 = stages!.Single(s => s.Number == 1);

        async Task<StageResultRowDto> RowAsync() =>
            (await anonymous.GetFromJsonAsync<StageResultsDto>($"/api/stages/{stage1.Id}/results"))!
                .Rows.Single(r => r.BibNumber == runner.BibNumber);

        async Task SetEarlyStartAsync(bool saturday, bool sunday)
        {
            var response = await admin.PutAsJsonAsync($"/api/runners/{runner.Id}", new
            {
                runner.FirstName,
                runner.LastName,
                runner.CategoryId,
                runner.BibId,
                EarlyStartSaturday = saturday,
                EarlyStartSunday = sunday,
            });
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        // Flagged for Sunday only: the Saturday stage result is unaffected.
        await SetEarlyStartAsync(saturday: false, sunday: true);
        Assert.False((await RowAsync()).EarlyStart);

        // Flagged for Saturday: counted as cutoff + 1s, behind everyone who made the cutoff.
        await SetEarlyStartAsync(saturday: true, sunday: false);
        var row = await RowAsync();
        Assert.True(row.EarlyStart);
        Assert.False(row.CutoffApplied);
        Assert.Equal(stage1.Cutoff + TimeSpan.FromSeconds(1), row.CountedTime);

        var all = (await anonymous.GetFromJsonAsync<StageResultsDto>($"/api/stages/{stage1.Id}/results"))!.Rows;
        Assert.All(all.Where(r => !r.EarlyStart), r => Assert.True(r.Position < row.Position));

        await SetEarlyStartAsync(saturday: false, sunday: false); // leave the shared test data as it was
    }

    [Fact]
    public async Task Stages_report_their_day_as_text()
    {
        var json = await factory.CreateClient().GetStringAsync("/api/events/1/stages");
        Assert.Contains("\"day\":\"Saturday\"", json);
        Assert.Contains("\"day\":\"Sunday\"", json);
    }
}
