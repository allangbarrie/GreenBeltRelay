namespace GreenBelt.Domain;

/// <summary>
/// Race numbers come in blocks of 15, one block per team: block 1 is 1-14 (there's no number 0), block 2 is 15-29,
/// block 3 is 30-44, and so on: block n ends at 15n - 1. A team has 11 runners, so the rest are spares.
/// </summary>
public static class BibBlocks
{
    public const int Size = 15;

    /// <summary>The numbers in block n (1-based).</summary>
    public static IReadOnlyList<int> Block(int n) =>
        Enumerable.Range(n * Size - Size, Size).Where(number => number > 0).ToList();

    /// <summary>
    /// The first <paramref name="count"/> blocks with none of their numbers already used, lowest first. A gap left
    /// by a deleted team is filled before new blocks are started.
    /// </summary>
    public static List<IReadOnlyList<int>> NextFree(IEnumerable<int> used, int count)
    {
        var taken = used.ToHashSet();
        var free = new List<IReadOnlyList<int>>();
        for (var n = 1; free.Count < count; n++)
        {
            var block = Block(n);
            if (!block.Any(taken.Contains))
            {
                free.Add(block);
            }
        }

        return free;
    }
}
