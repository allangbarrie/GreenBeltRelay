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
}
