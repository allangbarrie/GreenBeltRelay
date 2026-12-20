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
    /// <para>
    /// <paramref name="actual"/>, when given, orders items that count the same time: on a stage, everyone who counts
    /// as the cutoff (or the cutoff plus a penalty) is placed by the time they actually ran, and anyone whose time
    /// isn't known comes last in their group. Items share a position only when both times are equal. The counted
    /// time still decides everything else, including the gaps to the leaders.
    /// </para>
    /// </summary>
    public static IReadOnlyList<Ranked<T>> Rank<T>(
        IEnumerable<T> items,
        Func<T, TimeSpan> time,
        Func<T, int?> category,
        Func<T, TimeSpan?>? actual = null)
    {
        var tiebreak = actual ?? (_ => null);
        var ordered = items
            .OrderBy(time)
            .ThenBy(x => tiebreak(x) is null) // unknown times last (false sorts before true)
            .ThenBy(x => tiebreak(x))
            .ToList();
        if (ordered.Count == 0)
        {
            return [];
        }

        var leaderTime = time(ordered[0]);
        var categoryLeaders = new Dictionary<int, TimeSpan>();
        var categoryCounts = new Dictionary<int, int>();
        var categoryLast = new Dictionary<int, ((TimeSpan, TimeSpan?) Key, int Position)>();

        var result = new List<Ranked<T>>(ordered.Count);
        (TimeSpan, TimeSpan?)? previousKey = null;
        var position = 0;

        for (var i = 0; i < ordered.Count; i++)
        {
            var item = ordered[i];
            var t = time(item);
            var key = (t, tiebreak(item));
            if (key != previousKey)
            {
                position = i + 1;
                previousKey = key;
            }

            int? categoryPosition = null;
            TimeSpan? behindCategoryLeader = null;
            if (category(item) is int c)
            {
                categoryLeaders.TryAdd(c, t);
                var count = categoryCounts[c] = categoryCounts.GetValueOrDefault(c) + 1;
                categoryPosition = categoryLast.TryGetValue(c, out var last) && last.Key == key ? last.Position : count;
                categoryLast[c] = (key, categoryPosition.Value);
                behindCategoryLeader = t - categoryLeaders[c];
            }

            result.Add(new Ranked<T>(item, position, categoryPosition, t - leaderTime, behindCategoryLeader));
        }

        return result;
    }
}
