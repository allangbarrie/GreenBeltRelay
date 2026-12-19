using System.Net;
using System.Net.Http.Json;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Development;

namespace GreenBelt.Tests.Api;

/// <summary>
/// The public "follow a team" page's data, checked against the leaderboard and stage results pages, which must agree
/// with it. Sample data: results on stages 1-5, except that the last team has no stage 5 result yet.
/// </summary>
[Collection(ApiCollection.Name)]
public class TeamResultsTests(ApiFactory factory)
{
    const int EventId = 1;

    HttpClient Anonymous => factory.CreateClient();

    async Task<T> GetAsync<T>(string url) => (await Anonymous.GetFromJsonAsync<T>(url, ApiFactory.Json))!;

    [Fact]
    public async Task A_teams_results_match_the_leaderboard_and_the_stage_results()
    {
        var board = await GetAsync<LeaderboardDto>($"/api/events/{EventId}/leaderboard");
        var row = board.Rows[2];

        var team = await GetAsync<TeamResultsDto>($"/api/teams/{row.TeamId}/results");

        Assert.Equal(row.Team, team.Team);
        Assert.Equal(row.TeamCategory, team.TeamCategory);
        Assert.Equal(5, team.AfterStage);
        Assert.Equal(row.Position, team.Position);
        Assert.Equal(row.CategoryPosition, team.CategoryPosition);
        Assert.Equal(row.Total, team.Total);
        Assert.Equal(row.BehindLeader, team.BehindLeader);
        Assert.Equal(DevelopmentSeeder.TeamCount - 1, team.TeamCount);
        Assert.Empty(team.MissingStages);

        // Every stage is listed; only stages 1-5 have been run.
        Assert.Equal(22, team.Stages.Count);
        Assert.Equal([1, 2, 3, 4, 5], team.Stages.Where(s => s.HasResults).Select(s => s.StageNumber));
        Assert.All(team.Stages.Where(s => !s.HasResults), s => Assert.Null(s.CountedTime));

        var total = TimeSpan.Zero;
        foreach (var stage in team.Stages.Where(s => s.HasResults))
        {
            // The same place and time as on the stage's own results page.
            var results = await GetAsync<StageResultsDto>($"/api/stages/{stage.StageId}/results");
            var mine = results.Rows.Single(r => r.TeamId == row.TeamId);
            Assert.Equal(mine.Position, stage.StagePosition);
            Assert.Equal(mine.CategoryPosition, stage.StageCategoryPosition);
            Assert.Equal(mine.CountedTime, stage.CountedTime);
            Assert.Equal(mine.Runner, stage.NoRunner ? "No runner" : stage.Runner);
            Assert.Equal(mine.CutoffApplied, stage.CutoffApplied);
            Assert.Equal(results.Rows.Count, stage.StageEntries);

            // A running total, and the overall place the leaderboard gave after that stage.
            total += stage.CountedTime!.Value;
            Assert.Equal(total, stage.RunningTotal);
            var after = await GetAsync<LeaderboardDto>($"/api/events/{EventId}/leaderboard?afterStage={stage.StageNumber}");
            var then = after.Rows.Single(r => r.TeamId == row.TeamId);
            Assert.Equal(then.Position, stage.Position);
            Assert.Equal(then.CategoryPosition, stage.CategoryPosition);
        }
    }

    [Fact]
    public async Task A_team_missing_a_stage_is_not_placed_until_it_has_a_time()
    {
        var board = await GetAsync<LeaderboardDto>($"/api/events/{EventId}/leaderboard");
        var incomplete = board.Rows.Single(r => r.Position is null);

        var team = await GetAsync<TeamResultsDto>($"/api/teams/{incomplete.TeamId}/results");

        Assert.Null(team.Position);
        Assert.Equal([5], team.MissingStages);
        var five = team.Stages.Single(s => s.StageNumber == 5);
        Assert.True(five.HasResults); // other teams have run it
        Assert.Null(five.CountedTime);
        Assert.Null(five.StagePosition);
        Assert.Null(five.Position);
        Assert.NotNull(team.Stages.Single(s => s.StageNumber == 4).Position);
    }

    [Fact]
    public async Task An_unknown_team_is_not_found()
    {
        var response = await Anonymous.GetAsync("/api/teams/999999/results");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_runner_index_lists_runners_who_have_raced_with_their_team()
    {
        var runners = await GetAsync<List<RunnerIndexDto>>($"/api/events/{EventId}/runners");

        Assert.NotEmpty(runners);
        Assert.All(runners, r => Assert.NotEmpty(r.Stages));
        Assert.All(runners, r => Assert.All(r.Stages, s => Assert.InRange(s, 1, 5)));

        // Someone from stage 1's results can be found, with the team they ran for.
        var stages = await GetAsync<List<StageDto>>($"/api/events/{EventId}/stages");
        var stageOne = await GetAsync<StageResultsDto>($"/api/stages/{stages.Single(s => s.Number == 1).Id}/results");
        var winner = stageOne.Rows.First(r => !r.NoRunner);
        Assert.Contains(runners, r => r.Runner == winner.Runner && r.TeamId == winner.TeamId && r.Team == winner.Team && r.Stages.Contains(1));
    }

    [Fact]
    public async Task The_runner_index_of_an_unknown_event_is_not_found()
    {
        var response = await Anonymous.GetAsync("/api/events/999999/runners");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
