using System.Net;
using System.Net.Http.Json;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Development;
using GreenBelt.Api.Live;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace GreenBelt.Tests.Api;

/// <summary>
/// Leaderboard, mountains, records and live updates against the sample data: 60 teams, results on stages 1-5
/// except that the last team has no stage 5 result yet. Stages 4 and 5 are mountain stages.
/// </summary>
[Collection(ApiCollection.Name)]
public class StandingsTests(ApiFactory factory)
{
    const int EventId = 1;

    HttpClient Anonymous => factory.CreateClient();

    async Task<T> GetAsync<T>(string url) => (await Anonymous.GetFromJsonAsync<T>(url, ApiFactory.Json))!;

    async Task<List<StageDto>> StagesAsync() => await GetAsync<List<StageDto>>($"/api/events/{EventId}/stages");

    [Fact]
    public async Task Leaderboard_defaults_to_the_latest_stage_and_lists_teams_still_missing_a_stage_last()
    {
        var board = await GetAsync<LeaderboardDto>($"/api/events/{EventId}/leaderboard");

        Assert.Equal(5, board.AfterStage);
        Assert.Equal([1, 2, 3, 4, 5], board.StagesWithResults.Select(s => s.Number));
        Assert.Equal(DevelopmentSeeder.TeamCount, board.Rows.Count);

        var placed = board.Rows.Where(r => r.Position is not null).ToList();
        Assert.Equal(DevelopmentSeeder.TeamCount - 1, placed.Count);
        Assert.Equal(placed.Select(r => r.Total).Order(), placed.Select(r => r.Total)); // fastest first
        Assert.All(placed, r => Assert.Equal(r.Total - placed[0].Total, r.BehindLeader));

        var last = board.Rows[^1];
        Assert.Null(last.Position);
        Assert.Equal([5], last.MissingStages);
    }

    [Fact]
    public async Task A_teams_total_is_the_sum_of_its_counted_stage_times()
    {
        var stages = await StagesAsync();
        var board = await GetAsync<LeaderboardDto>($"/api/events/{EventId}/leaderboard?afterStage=3");
        Assert.Equal(3, board.AfterStage);
        Assert.All(board.Rows, r => Assert.NotNull(r.Position)); // everyone has run stages 1-3

        // The same counted times the stage results pages show (cutoff and early-start rules included).
        var counted = new Dictionary<string, TimeSpan>();
        foreach (var stage in stages.Where(s => s.Number <= 3))
        {
            foreach (var row in (await GetAsync<StageResultsDto>($"/api/stages/{stage.Id}/results")).Rows)
            {
                counted[row.Team] = counted.GetValueOrDefault(row.Team) + row.CountedTime;
            }
        }

        Assert.All(board.Rows, r => Assert.Equal(counted[r.Team], r.Total));

        // Previous positions come from the standings after stage 2.
        var afterTwo = await GetAsync<LeaderboardDto>($"/api/events/{EventId}/leaderboard?afterStage=2");
        Assert.All(board.Rows, r => Assert.Equal(afterTwo.Rows.Single(x => x.TeamId == r.TeamId).Position, r.PreviousPosition));
    }

    [Fact]
    public async Task A_team_whose_runner_didnt_finish_keeps_its_place_but_is_no_longer_eligible_until_the_result_is_corrected()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var stage2 = (await StagesAsync()).Single(s => s.Number == 2);
        var board = await GetAsync<LeaderboardDto>($"/api/events/{EventId}/leaderboard");
        Assert.All(board.Rows, r => Assert.Null(r.NotEligible)); // the sample data has nobody out

        var team = board.Rows[3];
        var row = (await GetAsync<StageResultsDto>($"/api/stages/{stage2.Id}/results")).Rows.Single(r => r.TeamId == team.TeamId);
        var dnf = await admin.PutAsJsonAsync($"/api/stages/{stage2.Id}/results/{row.BibNumber}", new { time = (TimeSpan?)null, didNotFinish = true });
        Assert.Equal(HttpStatusCode.NoContent, dnf.StatusCode);
        try
        {
            var reason = $"{row.Runner} (bib {row.BibNumber}) didn't finish stage 2";
            var after = await GetAsync<LeaderboardDto>($"/api/events/{EventId}/leaderboard");
            var flagged = Assert.Single(after.Rows, r => r.NotEligible is not null);
            Assert.Equal((team.TeamId, reason), (flagged.TeamId, flagged.NotEligible));
            Assert.NotNull(flagged.Position); // still placed, by its time

            Assert.Equal(reason, (await GetAsync<TeamResultsDto>($"/api/teams/{team.TeamId}/results")).NotEligible);

            // Before stage 2 it was still eligible.
            var afterOne = await GetAsync<LeaderboardDto>($"/api/events/{EventId}/leaderboard?afterStage=1");
            Assert.All(afterOne.Rows, r => Assert.Null(r.NotEligible));

            // It turns out the runner did finish: correcting the result makes the team eligible again.
            var corrected = await admin.PutAsJsonAsync($"/api/stages/{stage2.Id}/results/{row.BibNumber}", new { time = row.RecordedTime });
            Assert.Equal(HttpStatusCode.NoContent, corrected.StatusCode);
            var fixedBoard = await GetAsync<LeaderboardDto>($"/api/events/{EventId}/leaderboard");
            Assert.All(fixedBoard.Rows, r => Assert.Null(r.NotEligible));
            Assert.Null((await GetAsync<TeamResultsDto>($"/api/teams/{team.TeamId}/results")).NotEligible);
        }
        finally
        {
            await admin.PutAsJsonAsync($"/api/stages/{stage2.Id}/results/{row.BibNumber}", new { time = row.RecordedTime });
        }
    }

    [Fact]
    public async Task Mountains_total_the_mountain_stages_run_so_far()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var mountains = (await admin.GetFromJsonAsync<MountainsDto>($"/api/events/{EventId}/mountains", ApiFactory.Json))!;

        Assert.Equal([4, 5, 16, 18], mountains.Stages.Select(s => s.Number));
        Assert.Equal(DevelopmentSeeder.TeamCount - 1, mountains.Rows.Count(r => r.Position is not null));
        Assert.All(mountains.Rows, r => Assert.Equal(4, r.StageTimes.Count));
        Assert.All(
            mountains.Rows.Where(r => r.Position is not null),
            r => Assert.Equal(r.StageTimes[0]!.Value + r.StageTimes[1]!.Value, r.Total));

        var incomplete = Assert.Single(mountains.Rows, r => r.Position is null);
        Assert.Equal([5], incomplete.MissingStages);
        Assert.Null(incomplete.StageTimes[1]);
    }

    [Fact]
    public async Task Record_breakers_beat_their_category_record_and_can_be_accepted()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var records = (await admin.GetFromJsonAsync<List<RecordDto>>("/api/records", ApiFactory.Json))!;
        Assert.Equal(22 * 10, records.Count);

        var breakers = (await admin.GetFromJsonAsync<List<RecordBreakerDto>>($"/api/events/{EventId}/record-breakers"))!;
        Assert.NotEmpty(breakers); // the sample records are set so some sample results beat them
        Assert.All(breakers, b => Assert.True(b.Time < b.RecordTime));
        Assert.Equal(breakers.Count, breakers.Select(b => (b.StageNumber, b.CategoryId)).Distinct().Count()); // fastest only

        // Accepting one makes it the record, so it's no longer listed.
        var first = breakers[0];
        var originalRecord = records.Single(r => r.StageNumber == first.StageNumber && r.CategoryId == first.CategoryId);
        var accept = await admin.PutAsJsonAsync($"/api/records/{first.StageNumber}/{first.CategoryId}", new { time = first.Time, holder = first.Runner, year = 2027 });
        Assert.Equal(HttpStatusCode.NoContent, accept.StatusCode);

        var after = (await admin.GetFromJsonAsync<List<RecordBreakerDto>>($"/api/events/{EventId}/record-breakers"))!;
        Assert.DoesNotContain(after, b => b.StageNumber == first.StageNumber && b.CategoryId == first.CategoryId);
        var updated = (await admin.GetFromJsonAsync<List<RecordDto>>("/api/records", ApiFactory.Json))!.Single(r => r.StageNumber == first.StageNumber && r.CategoryId == first.CategoryId);
        Assert.Equal((first.Time, first.Runner, (int?)2027), (updated.Time, updated.Holder, updated.Year));

        // Put the sample record back for the other tests.
        await admin.PutAsJsonAsync($"/api/records/{first.StageNumber}/{first.CategoryId}", new { time = originalRecord.Time, holder = originalRecord.Holder, year = originalRecord.Year });
    }

    [Fact]
    public async Task Only_administrators_can_see_or_change_records_or_see_the_mountains()
    {
        var captain = await factory.SignedInClientAsync(DevelopmentSeeder.CaptainEmail);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.GetAsync("/api/records")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.GetAsync($"/api/events/{EventId}/mountains")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await captain.GetAsync("/api/records")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await captain.GetAsync($"/api/events/{EventId}/mountains")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await captain.PutAsJsonAsync("/api/records/1/1", new { time = "00:10:00" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await captain.GetAsync($"/api/events/{EventId}/record-breakers")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.DeleteAsync("/api/records/1/1")).StatusCode);
    }

    [Fact]
    public async Task Pages_listening_on_the_hub_are_told_when_results_change()
    {
        // A real SignalR client connected to the in-memory server. Long polling, because the test server's
        // HTTP handler can't do WebSockets; browsers use WebSockets, but the messages are the same.
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "/hubs/results"), o =>
            {
                o.Transports = HttpTransportType.LongPolling;
                o.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
            })
            .Build();

        var received = new TaskCompletionSource<ResultsChangedMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<ResultsChangedMessage>(nameof(IResultsClient.ResultsChanged), m => received.TrySetResult(m));
        await connection.StartAsync();

        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var stage19 = (await StagesAsync()).Single(s => s.Number == 19);
        await admin.PutAsJsonAsync($"/api/stages/{stage19.Id}/results/14", new { time = "01:00:00" });

        var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(EventId, message.EventId);
        Assert.Equal([stage19.Id], message.StageIds);

        await admin.DeleteAsync($"/api/stages/{stage19.Id}/results/14");
    }
}
