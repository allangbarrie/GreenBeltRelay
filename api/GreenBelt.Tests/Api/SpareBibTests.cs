using System.Net;
using System.Net.Http.Json;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Development;

namespace GreenBelt.Tests.Api;

/// <summary>
/// Moving a spare bib to another team: a club lends one of its teams a spare number from another. The test puts the
/// bib back where it found it.
/// </summary>
[Collection(ApiCollection.Name)]
public class SpareBibTests(ApiFactory factory)
{
    const int EventId = 1;

    [Fact]
    public async Task An_administrator_can_move_a_spare_bib_to_another_team_but_not_one_a_runner_wears()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var captain = await factory.SignedInClientAsync(DevelopmentSeeder.CaptainEmail);
        var teams = (await factory.CreateClient().GetFromJsonAsync<List<TeamSummaryDto>>($"/api/events/{EventId}/teams", ApiFactory.Json))!;
        var from = teams.First(t => t.Name.StartsWith("Riverside Runners"));
        var to = teams.First(t => t.Name == "Hilltop Harriers");
        async Task<TeamDetailDto> TeamAsync(int id) => (await admin.GetFromJsonAsync<TeamDetailDto>($"/api/teams/{id}", ApiFactory.Json))!;

        var source = await TeamAsync(from.Id);
        var spare = source.Bibs.First(b => b.RunnerId is null).Number;
        var worn = source.Bibs.First(b => b.RunnerId is not null).Number;
        string Url(int teamId) => $"/api/teams/{teamId}/bibs";

        try
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await captain.PostAsJsonAsync(Url(to.Id), new { number = spare })).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(Url(to.Id), new { number = worn })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Url(to.Id), new { number = 99999 })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Url(from.Id), new { number = spare })).StatusCode);

            Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync(Url(to.Id), new { number = spare })).StatusCode);
            Assert.Contains((await TeamAsync(to.Id)).Bibs, b => b.Number == spare);
            Assert.DoesNotContain((await TeamAsync(from.Id)).Bibs, b => b.Number == spare);

            // A result for the bib now counts for the team that borrowed it.
            var stages = (await admin.GetFromJsonAsync<List<StageDto>>($"/api/events/{EventId}/stages", ApiFactory.Json))!;
            var later = stages.Single(s => s.Number == 20);
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/stages/{later.Id}/results/{spare}", new { time = "01:00:00" })).StatusCode);
            var results = (await admin.GetFromJsonAsync<StageResultsDto>($"/api/stages/{later.Id}/results", ApiFactory.Json))!;
            Assert.Equal(to.Id, results.Rows.Single(r => r.BibNumber == spare).TeamId);

            // ...and with a result recorded under it, it can't move again.
            Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(Url(from.Id), new { number = spare })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/stages/{later.Id}/results/{spare}")).StatusCode);
        }
        finally
        {
            await admin.PostAsJsonAsync(Url(from.Id), new { number = spare });
        }

        Assert.Contains((await TeamAsync(from.Id)).Bibs, b => b.Number == spare);
    }
}
