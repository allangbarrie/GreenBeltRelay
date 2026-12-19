using System.Net;
using System.Net.Http.Json;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Development;

namespace GreenBelt.Tests.Api;

[Collection(ApiCollection.Name)]
public class TeamCategoryTests(ApiFactory factory)
{
    [Fact]
    public async Task Team_categories_come_with_their_rules_in_words()
    {
        var categories = await factory.CreateClient().GetFromJsonAsync<List<TeamCategoryDto>>("/api/team-categories");
        Assert.Equal(
            [
                new TeamCategoryDto(1, "Open", "Any sex, any age."),
                new TeamCategoryDto(2, "Women", "Women only, any age."),
                new TeamCategoryDto(3, "Mixed", "At least 2 women, any age."),
                new TeamCategoryDto(4, "Veterans", "Any sex, every runner V35 or older."),
                new TeamCategoryDto(5, "Super Vets", "Any sex, every runner V55 or older."),
            ],
            categories);
    }

    [Fact]
    public async Task The_sample_teams_fit_their_categories()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var teams = (await admin.GetFromJsonAsync<List<TeamSummaryDto>>("/api/events/1/teams"))!.Where(t => t.FirstBib < 1000);
        foreach (var summary in teams)
        {
            var team = (await admin.GetFromJsonAsync<TeamDetailDto>($"/api/teams/{summary.Id}"))!;
            Assert.True(team.Warnings.Count == 0, $"{team.Name}: {string.Join(" ", team.Warnings)}");
        }
    }

    [Fact]
    public async Task A_team_that_breaks_its_category_rules_gets_a_warning_but_still_saves()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var created = await admin.PostAsJsonAsync("/api/events/1/teams", new { name = "Rules Test Women", teamCategoryId = 2, firstBib = 5000, bibCount = 2 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var teamId = (await created.Content.ReadFromJsonAsync<TeamSummaryDto>())!.Id;

        try
        {
            Assert.Empty((await admin.GetFromJsonAsync<TeamDetailDto>($"/api/teams/{teamId}"))!.Warnings); // no runners yet

            // A man in a women's team: allowed, but flagged.
            var added = await admin.PostAsJsonAsync($"/api/teams/{teamId}/runners", new { firstName = "Alex", lastName = "Smith", categoryId = 1, bibId = (int?)null });
            Assert.Equal(HttpStatusCode.Created, added.StatusCode);

            var team = (await admin.GetFromJsonAsync<TeamDetailDto>($"/api/teams/{teamId}"))!;
            Assert.Equal(["Women teams are women only: Alex Smith (Senior Men) is not."], team.Warnings);
        }
        finally
        {
            await admin.DeleteAsync($"/api/teams/{teamId}");
        }
    }
}
