using GreenBelt.Domain;

namespace GreenBelt.Tests;

public class RankingTests
{
    record Row(string Name, int Minutes, int? Category);

    static IReadOnlyList<Ranked<Row>> Rank(params Row[] rows) =>
        Ranking.Rank(rows, r => TimeSpan.FromMinutes(r.Minutes), r => r.Category);

    [Fact]
    public void Empty_input_gives_empty_result() => Assert.Empty(Rank());

    [Fact]
    public void Orders_by_time_and_measures_gap_to_leader()
    {
        var ranked = Rank(new("C", 70, 1), new("A", 60, 1), new("B", 65, 1));

        Assert.Equal(["A", "B", "C"], ranked.Select(r => r.Item.Name));
        Assert.Equal([1, 2, 3], ranked.Select(r => r.Position));
        Assert.Equal(TimeSpan.FromMinutes(10), ranked[2].BehindLeader);
    }

    [Fact]
    public void Equal_times_share_a_position_and_the_next_is_skipped()
    {
        var ranked = Rank(new("A", 60, 1), new("B", 61, 1), new("C", 61, 1), new("D", 62, 1));

        Assert.Equal([1, 2, 2, 4], ranked.Select(r => r.Position));
        Assert.Equal([1, 2, 2, 4], ranked.Select(r => r.CategoryPosition));
    }

    [Fact]
    public void Category_positions_and_gaps_are_per_category()
    {
        var ranked = Rank(new("M1", 60, 1), new("W1", 62, 2), new("M2", 63, 1), new("W2", 70, 2));
        var byName = ranked.ToDictionary(r => r.Item.Name);

        Assert.Equal(1, byName["W1"].CategoryPosition);
        Assert.Equal(2, byName["W1"].Position);
        Assert.Equal(TimeSpan.FromMinutes(8), byName["W2"].BehindCategoryLeader);
        Assert.Equal(2, byName["M2"].CategoryPosition);
        Assert.Equal(TimeSpan.FromMinutes(3), byName["M2"].BehindCategoryLeader);
    }

    [Fact]
    public void Rows_without_a_category_get_an_overall_position_only()
    {
        var ranked = Rank(new("Known", 60, 1), new("Unknown", 61, null));
        var unknown = ranked.Single(r => r.Item.Name == "Unknown");

        Assert.Equal(2, unknown.Position);
        Assert.Null(unknown.CategoryPosition);
        Assert.Null(unknown.BehindCategoryLeader);
    }

    record Runner(string Name, int Counted, int? Actual, int? Category = 1);

    static IReadOnlyList<Ranked<Runner>> RankByActual(params Runner[] rows) =>
        Ranking.Rank(rows, r => TimeSpan.FromMinutes(r.Counted), r => r.Category, r => r.Actual is { } a ? TimeSpan.FromMinutes(a) : null);

    [Fact]
    public void Runners_counting_the_same_time_are_placed_by_the_time_they_ran_with_unknown_times_last()
    {
        // Cutoff 60. Over the cutoff: 63 and 61 (count 60); no time taken (counts 60). Early starters count 61: one
        // ran 50, one 55. DNFs count 62 with no time. The counted time decides first, then the time actually run.
        var ranked = RankByActual(
            new("No time", 60, null),
            new("Over 63", 60, 63),
            new("Under 58", 58, 58),
            new("Over 61", 60, 61),
            new("Early 55", 61, 55),
            new("DNF A", 62, null),
            new("Early 50", 61, 50),
            new("DNF B", 62, null));

        Assert.Equal(["Under 58", "Over 61", "Over 63", "No time", "Early 50", "Early 55", "DNF A", "DNF B"], ranked.Select(r => r.Item.Name));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 7], ranked.Select(r => r.Position)); // only equal on both times share
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 7], ranked.Select(r => r.CategoryPosition));
        // The gap is still measured in counted time.
        Assert.Equal([0, 2, 2, 2, 3, 3, 4, 4], ranked.Select(r => (int)r.BehindLeader.TotalMinutes));
    }

    [Fact]
    public void Equal_counted_and_actual_times_share_a_position()
    {
        var ranked = RankByActual(new("A", 60, 61), new("B", 60, 61), new("C", 60, 62));
        Assert.Equal([1, 1, 3], ranked.Select(r => r.Position));
    }
}
