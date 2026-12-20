using System.Net;
using System.Net.Http.Json;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Development;
using GreenBelt.Domain.Entities;

namespace GreenBelt.Tests.Api;

/// <summary>
/// Captains' corrections: they change nothing until an administrator approves them. Sample data: captain@example.com
/// runs the Riverside teams, captain2@example.com runs Hilltop Harriers; results on stages 1-5 only.
/// Each test puts the results back as it found them.
/// </summary>
[Collection(ApiCollection.Name)]
public class CorrectionTests(ApiFactory factory)
{
    const int EventId = 1;

    HttpClient Anonymous => factory.CreateClient();

    record Setup(HttpClient Captain, HttpClient Admin, TeamDetailDto Team, TeamStageDto Stage, int OtherBib);

    /// <summary>The first captain's first team, its result on stage 2, and one of its other bibs that has a runner.</summary>
    async Task<Setup> SetUpAsync()
    {
        var captain = await factory.SignedInClientAsync(DevelopmentSeeder.CaptainEmail);
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var teams = (await Anonymous.GetFromJsonAsync<List<TeamSummaryDto>>($"/api/events/{EventId}/teams", ApiFactory.Json))!;
        var teamId = teams.First(t => t.Name.StartsWith("Riverside Runners")).Id;
        var team = (await captain.GetFromJsonAsync<TeamDetailDto>($"/api/teams/{teamId}", ApiFactory.Json))!;
        var stage = (await ResultsAsync(teamId)).Stages.Single(s => s.StageNumber == 2);
        var otherBib = team.Runners.First(r => r.BibNumber is not null && r.BibNumber != stage.BibNumber).BibNumber!.Value;
        return new Setup(captain, admin, team, stage, otherBib);
    }

    async Task<TeamResultsDto> ResultsAsync(int teamId) =>
        (await Anonymous.GetFromJsonAsync<TeamResultsDto>($"/api/teams/{teamId}/results", ApiFactory.Json))!;

    async Task<List<CorrectionDto>> PendingAsync(HttpClient admin) =>
        (await admin.GetFromJsonAsync<List<CorrectionDto>>($"/api/events/{EventId}/corrections", ApiFactory.Json))!;

    static string CorrectionUrl(int teamId, int stageId) => $"/api/teams/{teamId}/stages/{stageId}/correction";

    /// <summary>Sends a correction back to the original result and approves it.</summary>
    async Task RestoreAsync(Setup s)
    {
        var send = await s.Captain.PutAsJsonAsync(
            CorrectionUrl(s.Team.Id, s.Stage.StageId),
            new { bibNumber = s.Stage.BibNumber, time = s.Stage.RecordedTime, didNotFinish = s.Stage.DidNotFinish },
            ApiFactory.Json);
        var restore = (await send.Content.ReadFromJsonAsync<CorrectionDto>(ApiFactory.Json))!;
        (await s.Admin.PostAsync($"/api/corrections/{restore.Id}/approve", null)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task A_correction_changes_nothing_until_an_administrator_approves_it()
    {
        var s = await SetUpAsync();
        var newTime = s.Stage.RecordedTime!.Value + TimeSpan.FromMinutes(1);

        var send = await s.Captain.PutAsJsonAsync(
            CorrectionUrl(s.Team.Id, s.Stage.StageId),
            new { bibNumber = s.OtherBib, time = newTime, note = "Swapped legs at the start" },
            ApiFactory.Json);
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);
        var sent = (await send.Content.ReadFromJsonAsync<CorrectionDto>(ApiFactory.Json))!;
        Assert.Equal(CorrectionStatus.Pending, sent.Status);
        Assert.Equal(DevelopmentSeeder.CaptainEmail, sent.RequestedBy);

        // Nothing public has changed.
        var before = (await ResultsAsync(s.Team.Id)).Stages.Single(x => x.StageId == s.Stage.StageId);
        Assert.Equal((s.Stage.BibNumber, s.Stage.RecordedTime), (before.BibNumber, before.RecordedTime));

        // The organisers see what it would change.
        var pending = Assert.Single(await PendingAsync(s.Admin), c => c.Id == sent.Id);
        Assert.Equal(s.Stage.BibNumber, pending.Current!.BibNumber);
        Assert.Equal(s.Stage.RecordedTime, pending.Current.Time);
        Assert.Equal(s.OtherBib, pending.Proposed.BibNumber);
        Assert.Equal(newTime, pending.Proposed.Time);
        Assert.NotNull(pending.Proposed.Runner);
        Assert.Equal("Swapped legs at the start", pending.Note);

        // Approving it changes the result, and it's no longer waiting.
        Assert.Equal(HttpStatusCode.NoContent, (await s.Admin.PostAsync($"/api/corrections/{sent.Id}/approve", null)).StatusCode);
        var after = (await ResultsAsync(s.Team.Id)).Stages.Single(x => x.StageId == s.Stage.StageId);
        Assert.Equal((s.OtherBib, newTime), (after.BibNumber!.Value, after.RecordedTime!.Value));
        Assert.DoesNotContain(await PendingAsync(s.Admin), c => c.Id == sent.Id);
        Assert.Equal(HttpStatusCode.Conflict, (await s.Admin.PostAsync($"/api/corrections/{sent.Id}/approve", null)).StatusCode);

        var history = (await s.Captain.GetFromJsonAsync<List<CorrectionDto>>($"/api/teams/{s.Team.Id}/corrections", ApiFactory.Json))!;
        var approved = Assert.Single(history, c => c.Id == sent.Id);
        Assert.Equal(CorrectionStatus.Approved, approved.Status);
        Assert.Equal(DevelopmentSeeder.AdminEmail, approved.ReviewedBy);

        await RestoreAsync(s);
        var restored = (await ResultsAsync(s.Team.Id)).Stages.Single(x => x.StageId == s.Stage.StageId);
        Assert.Equal((s.Stage.BibNumber, s.Stage.RecordedTime), (restored.BibNumber, restored.RecordedTime));
    }

    [Fact]
    public async Task Sending_again_replaces_the_waiting_correction_and_it_can_be_withdrawn()
    {
        var s = await SetUpAsync();
        var url = CorrectionUrl(s.Team.Id, s.Stage.StageId);

        var first = (await (await s.Captain.PutAsJsonAsync(url, new { bibNumber = s.Stage.BibNumber, didNotFinish = true }, ApiFactory.Json))
            .Content.ReadFromJsonAsync<CorrectionDto>(ApiFactory.Json))!;
        var second = (await (await s.Captain.PutAsJsonAsync(url, new { bibNumber = s.Stage.BibNumber, time = TimeSpan.FromMinutes(30) }, ApiFactory.Json))
            .Content.ReadFromJsonAsync<CorrectionDto>(ApiFactory.Json))!;

        Assert.Equal(first.Id, second.Id);
        var pending = Assert.Single(await PendingAsync(s.Admin), c => c.TeamId == s.Team.Id && c.StageId == s.Stage.StageId);
        Assert.Equal((TimeSpan?)TimeSpan.FromMinutes(30), pending.Proposed.Time);
        Assert.False(pending.Proposed.DidNotFinish);

        Assert.Equal(HttpStatusCode.NoContent, (await s.Captain.DeleteAsync(url)).StatusCode);
        Assert.DoesNotContain(await PendingAsync(s.Admin), c => c.TeamId == s.Team.Id && c.StageId == s.Stage.StageId);
        Assert.Equal(HttpStatusCode.NotFound, (await s.Captain.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task A_rejected_correction_leaves_the_result_and_tells_the_captain_why()
    {
        var s = await SetUpAsync();
        var sent = (await (await s.Captain.PutAsJsonAsync(
                CorrectionUrl(s.Team.Id, s.Stage.StageId), new { bibNumber = s.Stage.BibNumber, time = TimeSpan.FromMinutes(20) }, ApiFactory.Json))
            .Content.ReadFromJsonAsync<CorrectionDto>(ApiFactory.Json))!;

        var reject = await s.Admin.PostAsJsonAsync($"/api/corrections/{sent.Id}/reject", new { reason = "The finish clock says otherwise" });
        Assert.Equal(HttpStatusCode.NoContent, reject.StatusCode);

        var unchanged = (await ResultsAsync(s.Team.Id)).Stages.Single(x => x.StageId == s.Stage.StageId);
        Assert.Equal(s.Stage.RecordedTime, unchanged.RecordedTime);
        var history = (await s.Captain.GetFromJsonAsync<List<CorrectionDto>>($"/api/teams/{s.Team.Id}/corrections", ApiFactory.Json))!;
        var rejected = Assert.Single(history, c => c.Id == sent.Id);
        Assert.Equal(CorrectionStatus.Rejected, rejected.Status);
        Assert.Equal("The finish clock says otherwise", rejected.ReviewNote);
        Assert.Contains(
            await s.Admin.GetFromJsonAsync<List<CorrectionDto>>($"/api/events/{EventId}/corrections?status=Rejected", ApiFactory.Json) ?? [],
            c => c.Id == sent.Id);
    }

    [Fact]
    public async Task Corrections_are_checked()
    {
        var s = await SetUpAsync();
        var url = CorrectionUrl(s.Team.Id, s.Stage.StageId);

        // Not a bib of this team, the same as the result already says, a time out of range.
        Assert.Equal(HttpStatusCode.BadRequest, (await s.Captain.PutAsJsonAsync(url, new { bibNumber = 99999, time = TimeSpan.FromMinutes(30) }, ApiFactory.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await s.Captain.PutAsJsonAsync(url, new { bibNumber = s.Stage.BibNumber, time = s.Stage.RecordedTime }, ApiFactory.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await s.Captain.PutAsJsonAsync(url, new { bibNumber = s.Stage.BibNumber, time = TimeSpan.Zero }, ApiFactory.Json)).StatusCode);

        // A stage that hasn't been run yet.
        var notRun = (await ResultsAsync(s.Team.Id)).Stages.Single(x => x.StageNumber == 6);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await s.Captain.PutAsJsonAsync(CorrectionUrl(s.Team.Id, notRun.StageId), new { bibNumber = s.Stage.BibNumber, time = TimeSpan.FromMinutes(30) }, ApiFactory.Json)).StatusCode);
    }

    [Fact]
    public async Task Only_the_teams_captain_can_send_corrections_and_only_administrators_review_them()
    {
        var s = await SetUpAsync();
        var url = CorrectionUrl(s.Team.Id, s.Stage.StageId);
        var body = new { bibNumber = s.Stage.BibNumber, time = TimeSpan.FromMinutes(30) };
        var otherCaptain = await factory.SignedInClientAsync(DevelopmentSeeder.OtherCaptainEmail);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.PutAsJsonAsync(url, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherCaptain.PutAsJsonAsync(url, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherCaptain.GetAsync($"/api/teams/{s.Team.Id}/corrections")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.Captain.GetAsync($"/api/events/{EventId}/corrections")).StatusCode);

        var sent = (await (await s.Captain.PutAsJsonAsync(url, body, ApiFactory.Json)).Content.ReadFromJsonAsync<CorrectionDto>(ApiFactory.Json))!;
        Assert.Equal(HttpStatusCode.Forbidden, (await s.Captain.PostAsync($"/api/corrections/{sent.Id}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.Captain.PostAsJsonAsync($"/api/corrections/{sent.Id}/reject", new { reason = "" })).StatusCode);

        (await s.Captain.DeleteAsync(url)).EnsureSuccessStatusCode();
    }
}
