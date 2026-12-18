using GreenBelt.Domain;

namespace GreenBelt.Tests;

public class TeamStandingsTests
{
    static TeamStageTime T(int team, int stage, string time) => new(team, stage, TimeSpan.Parse(time));

    [Fact]
    public void Totals_each_teams_times_over_the_stages_and_ranks_them()
    {
        var standings = TeamStandings.Calculate(
            [(1, 1), (2, 1), (3, 2)],
            [T(1, 1, "01:00:00"), T(1, 2, "01:10:00"), T(2, 1, "00:50:00"), T(2, 2, "01:00:00"), T(3, 1, "01:05:00"), T(3, 2, "01:10:00")],
            [1, 2]);

        Assert.Equal(
            [(2, 1, TimeSpan.Parse("01:50:00"), 1), (1, 2, TimeSpan.Parse("02:10:00"), 2), (3, 3, TimeSpan.Parse("02:15:00"), 1)],
            standings.Ranked.Select(r => (r.Item.TeamId, r.Position, r.Item.Total, r.CategoryPosition)));
        Assert.Empty(standings.Incomplete);
    }

    [Fact]
    public void A_team_missing_a_stage_is_not_placed_above_teams_that_have_run_it()
    {
        // Team 2 is quickest so far but hasn't got a stage 2 time: it mustn't lead on a smaller sum.
        var standings = TeamStandings.Calculate(
            [(1, 1), (2, 1)],
            [T(1, 1, "01:00:00"), T(1, 2, "01:00:00"), T(2, 1, "00:55:00")],
            [1, 2]);

        Assert.Equal([1], standings.Ranked.Select(r => r.Item.TeamId));
        var incomplete = Assert.Single(standings.Incomplete);
        Assert.Equal(2, incomplete.TeamId);
        Assert.Equal([2], incomplete.MissingStages);
    }

    [Fact]
    public void Only_the_chosen_stages_count()
    {
        var standings = TeamStandings.Calculate([(1, 1)], [T(1, 1, "01:00:00"), T(1, 2, "01:00:00"), T(1, 3, "01:00:00")], [1, 3]);
        Assert.Equal(TimeSpan.Parse("02:00:00"), standings.Ranked.Single().Item.Total);
    }

    [Fact]
    public void Totals_keep_counting_past_24_hours()
    {
        var stages = Enumerable.Range(1, 22).ToList();
        var standings = TeamStandings.Calculate([(1, 1)], stages.Select(s => T(1, s, "01:15:00")), stages);
        Assert.Equal(TimeSpan.FromHours(27.5), standings.Ranked.Single().Item.Total);
    }

    [Fact]
    public void Incomplete_teams_are_listed_most_stages_run_first()
    {
        var standings = TeamStandings.Calculate(
            [(1, 1), (2, 1), (3, 1)],
            [T(1, 1, "01:00:00"), T(2, 1, "01:00:00"), T(2, 2, "01:00:00")],
            [1, 2, 3]);

        Assert.Empty(standings.Ranked);
        Assert.Equal([2, 1, 3], standings.Incomplete.Select(t => t.TeamId));
    }
}
