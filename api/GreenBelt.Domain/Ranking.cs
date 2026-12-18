namespace GreenBelt.Domain;

/// <summary>An item with its overall and category placing.</summary>
public record Ranked<T>(
    T Item,
    int Position,
    int? CategoryPosition,
    TimeSpan BehindLeader,
    TimeSpan? BehindCategoryLeader);

public static class Ranking
{
    /// <summary>
    /// Orders items by time and assigns positions overall and within each category.
    /// Equal times share a position and the next position is skipped ("1, 2, 2, 4"), as in most race results.
    /// Items with no category get no category position.
    /// </summary>
    public static IReadOnlyList<Ranked<T>> Rank<T>(
        IEnumerable<T> items,
        Func<T, TimeSpan> time,
        Func<T, int?> category)
    {
        var ordered = items.OrderBy(time).ToList();
        if (ordered.Count == 0)
        {
            return [];
        }

        var leaderTime = time(ordered[0]);
        var categoryLeaders = new Dictionary<int, TimeSpan>();
        var categoryCounts = new Dictionary<int, int>();
        var categoryLast = new Dictionary<int, (TimeSpan Time, int Position)>();

        var result = new List<Ranked<T>>(ordered.Count);
        TimeSpan? previousTime = null;
        var position = 0;

        for (var i = 0; i < ordered.Count; i++)
        {
            var item = ordered[i];
            var t = time(item);
            if (t != previousTime)
            {
                position = i + 1;
                previousTime = t;
            }

            int? categoryPosition = null;
            TimeSpan? behindCategoryLeader = null;
            if (category(item) is int c)
            {
                categoryLeaders.TryAdd(c, t);
                var count = categoryCounts[c] = categoryCounts.GetValueOrDefault(c) + 1;
                categoryPosition = categoryLast.TryGetValue(c, out var last) && last.Time == t ? last.Position : count;
                categoryLast[c] = (t, categoryPosition.Value);
                behindCategoryLeader = t - categoryLeaders[c];
            }

            result.Add(new Ranked<T>(item, position, categoryPosition, t - leaderTime, behindCategoryLeader));
        }

        return result;
    }
}
