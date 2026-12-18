namespace GreenBelt.Domain;

/// <summary>A team's counted time on one stage (normally one runner's result).</summary>
public record TeamStageTime(int TeamId, int StageNumber, TimeSpan Time);

/// <summary>A team's total over a set of stages, and which of those stages it has no result for yet.</summary>
public record TeamTotal(int TeamId, int TeamCategoryId, TimeSpan Total, IReadOnlyDictionary<int, TimeSpan> StageTimes, IReadOnlyList<int> MissingStages)
{
    public bool IsComplete => MissingStages.Count == 0;
}

/// <param name="Ranked">Teams with a result on every stage counted, in position order.</param>
/// <param name="Incomplete">Teams still missing a stage, which can't fairly be placed. Most stages run first, then fastest.</param>
public record Standings(IReadOnlyList<Ranked<TeamTotal>> Ranked, IReadOnlyList<TeamTotal> Incomplete);

/// <summary>
/// Team standings: the overall leaderboard after a given stage, and the mountain competition.
///
/// A team's total is the sum of its counted times (cutoff and early-start rules already applied) over the stages.
/// Only teams with a result on every one of those stages are placed: comparing a team that has run five stages with
/// one that has run four would put the second ahead just for having fewer times added up. (The old app did exactly
/// that, and also wrapped totals over 24 hours back to zero.) Teams still missing a stage are listed separately.
/// </summary>
public static class TeamStandings
{
    public static Standings Calculate(
        IEnumerable<(int TeamId, int TeamCategoryId)> teams,
        IEnumerable<TeamStageTime> times,
        IReadOnlyCollection<int> stages)
    {
        var stageSet = stages.ToHashSet();
        var byTeam = times
            .Where(t => stageSet.Contains(t.StageNumber))
            .GroupBy(t => t.TeamId)
            .ToDictionary(
                g => g.Key,
                g => g.GroupBy(t => t.StageNumber).ToDictionary(s => s.Key, s => s.Aggregate(TimeSpan.Zero, (sum, t) => sum + t.Time)));

        var totals = teams.Select(team =>
        {
            var stageTimes = byTeam.GetValueOrDefault(team.TeamId) ?? [];
            return new TeamTotal(
                team.TeamId,
                team.TeamCategoryId,
                stageTimes.Values.Aggregate(TimeSpan.Zero, (sum, t) => sum + t),
                stageTimes,
                stages.Where(s => !stageTimes.ContainsKey(s)).Order().ToList());
        }).ToList();

        var ranked = Ranking.Rank(totals.Where(t => t.IsComplete), t => t.Total, t => t.TeamCategoryId);
        var incomplete = totals
            .Where(t => !t.IsComplete)
            .OrderBy(t => t.MissingStages.Count)
            .ThenBy(t => t.Total)
            .ToList();
        return new Standings(ranked, incomplete);
    }
}
