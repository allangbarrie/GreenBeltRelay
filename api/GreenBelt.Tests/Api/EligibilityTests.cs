using System.Net;
using System.Net.Http.Json;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Development;
using GreenBelt.Domain.Entities;

namespace GreenBelt.Tests.Api;

/// <summary>
/// The organisers' decisions on eligibility. Sample data: results on stages 1-5 (Saturday), nobody out.
/// The test puts everything back as it found it.
/// </summary>
[Collection(ApiCollection.Name)]
public class EligibilityTests(ApiFactory factory)
{
    const int EventId = 1;

    HttpClient Anonymous => factory.CreateClient();

    async Task<T> GetAsync<T>(HttpClient client, string url) => (await client.GetFromJsonAsync<T>(url, ApiFactory.Json))!;

    static string CorrectionUrl(int teamId, int stageId) => $"/api/teams/{teamId}/stages/{stageId}/correction";

    /// <summary>Sets the team's result on a stage, through an approved correction.</summary>
    static async Task SetResultAsync(HttpClient admin, int teamId, int stageId, int? bib, TimeSpan? time, bool dnf = false)
    {
        var send = await admin.PutAsJsonAsync(CorrectionUrl(teamId, stageId), new { bibNumber = bib, time, didNotFinish = dnf }, ApiFactory.Json);
        send.EnsureSuccessStatusCode();
        var correction = (await send.Content.ReadFromJsonAsync<CorrectionDto>(ApiFactory.Json))!;
        (await admin.PostAsync($"/api/corrections/{correction.Id}/approve", null)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task A_substitution_is_for_the_organisers_to_decide_and_their_decision_shows_publicly()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var captain = await factory.SignedInClientAsync(DevelopmentSeeder.CaptainEmail);
        var teams = await GetAsync<List<TeamSummaryDto>>(Anonymous, $"/api/events/{EventId}/teams");
        var teamId = teams.First(t => t.Name.StartsWith("Riverside Runners")).Id;
        var stages = (await GetAsync<TeamResultsDto>(Anonymous, $"/api/teams/{teamId}/results")).Stages;
        var stage1 = stages.Single(s => s.StageNumber == 1);
        var stage2 = stages.Single(s => s.StageNumber == 2);
        string Url(int t) => $"/api/teams/{t}/eligibility";

        Assert.Empty(await GetAsync<List<TeamEligibilityDto>>(admin, $"/api/events/{EventId}/eligibility"));

        try
        {
            // Stage 1's runner runs stage 2 as well: listed for the organisers, but not shown publicly.
            await SetResultAsync(admin, teamId, stage2.StageId, stage1.BibNumber, stage2.RecordedTime);
            var listed = Assert.Single(await GetAsync<List<TeamEligibilityDto>>(admin, $"/api/events/{EventId}/eligibility"));
            Assert.Equal(teamId, listed.TeamId);
            Assert.Null(listed.Out);
            Assert.Equal([$"{stage1.Runner} (bib {stage1.BibNumber}) ran stages 1 and 2 on Saturday"], listed.ToDecide);
            Assert.Equal(EligibilityDecision.None, listed.Decision);
            Assert.Null(listed.NotEligible);
            Assert.Null((await GetAsync<TeamResultsDto>(Anonymous, $"/api/teams/{teamId}/results")).NotEligible);

            // Captains can't decide; ruling a team out needs a reason.
            Assert.Equal(HttpStatusCode.Forbidden, (await captain.PutAsJsonAsync(Url(teamId), new { decision = "Allowed" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(Url(teamId), new { decision = "NotEligible", note = " " })).StatusCode);

            // Not eligible: the public pages show the organisers' reason.
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(Url(teamId), new { decision = "NotEligible", note = "Substitute wasn't covering an injury" })).StatusCode);
            var board = await GetAsync<LeaderboardDto>(Anonymous, $"/api/events/{EventId}/leaderboard");
            Assert.Equal("Substitute wasn't covering an injury", Assert.Single(board.Rows, r => r.NotEligible is not null).NotEligible);
            Assert.Equal(teamId, board.Rows.Single(r => r.NotEligible is not null).TeamId);
            Assert.Equal("Substitute wasn't covering an injury", (await GetAsync<TeamResultsDto>(Anonymous, $"/api/teams/{teamId}/results")).NotEligible);

            // Allowed: eligible again, and the decision is kept with its note.
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(Url(teamId), new { decision = "Allowed", note = "Injured on stage 1" })).StatusCode);
            Assert.All((await GetAsync<LeaderboardDto>(Anonymous, $"/api/events/{EventId}/leaderboard")).Rows, r => Assert.Null(r.NotEligible));
            var allowed = Assert.Single(await GetAsync<List<TeamEligibilityDto>>(admin, $"/api/events/{EventId}/eligibility"));
            Assert.Equal((EligibilityDecision.Allowed, "Injured on stage 1"), (allowed.Decision, allowed.Note));

            // Allowing doesn't overrule a did-not-finish.
            await SetResultAsync(admin, teamId, stage2.StageId, stage2.BibNumber, null, dnf: true);
            Assert.Equal(
                $"{stage2.Runner} (bib {stage2.BibNumber}) didn't finish stage 2",
                (await GetAsync<TeamResultsDto>(Anonymous, $"/api/teams/{teamId}/results")).NotEligible);
        }
        finally
        {
            await SetResultAsync(admin, teamId, stage2.StageId, stage2.BibNumber, stage2.RecordedTime, stage2.DidNotFinish);
            await admin.PutAsJsonAsync(Url(teamId), new { decision = "None" });
        }

        Assert.Empty(await GetAsync<List<TeamEligibilityDto>>(admin, $"/api/events/{EventId}/eligibility"));
    }

    [Fact]
    public async Task The_organisers_can_rule_out_a_team_with_nothing_in_its_results()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var board = await GetAsync<LeaderboardDto>(Anonymous, $"/api/events/{EventId}/leaderboard");
        var team = board.Rows[^1];
        try
        {
            (await admin.PutAsJsonAsync($"/api/teams/{team.TeamId}/eligibility", new { decision = "NotEligible", note = "Broke the race rules" })).EnsureSuccessStatusCode();
            var after = await GetAsync<LeaderboardDto>(Anonymous, $"/api/events/{EventId}/leaderboard");
            var flagged = Assert.Single(after.Rows, r => r.NotEligible is not null);
            Assert.Equal((team.TeamId, team.Position, "Broke the race rules"), (flagged.TeamId, flagged.Position, flagged.NotEligible));
        }
        finally
        {
            await admin.PutAsJsonAsync($"/api/teams/{team.TeamId}/eligibility", new { decision = "None" });
        }
    }

    [Fact]
    public async Task Only_administrators_see_the_list() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.GetAsync($"/api/events/{EventId}/eligibility")).StatusCode);
}
