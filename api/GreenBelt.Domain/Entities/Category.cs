namespace GreenBelt.Domain.Entities;

public enum Sex
{
    Male,
    Female,
}

/// <summary>Runner age/sex category, e.g. "V45 Women". Shared across events.</summary>
public class Category
{
    public int Id { get; set; }
    public required string Name { get; set; }

    /// <summary>
    /// Used to pick the overall men's or women's record. The old app inferred this from the
    /// category id (1, 3, 5 = male), which wrongly treated V55 and V65 men as women.
    /// </summary>
    public Sex Sex { get; set; }

    /// <summary>The youngest age the category is for: 0 for Senior, 35 for V35, and so on. Used by team rules.</summary>
    public int MinimumAge { get; set; }
}
