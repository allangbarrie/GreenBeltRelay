namespace GreenBelt.Domain.Entities;

/// <summary>
/// How many spectators used the public results pages on one day (UK time). Only totals are stored: nothing about who
/// visited. Signed-in users (organisers, captains) aren't counted.
/// </summary>
public class UsageDay
{
    public DateOnly Date { get; set; }

    /// <summary>Different visitors that day, as near as can be told without cookies (see Usage/UsageTracker.cs).</summary>
    public int Visitors { get; set; }

    /// <summary>Public pages opened that day.</summary>
    public int PageViews { get; set; }

    /// <summary>The most pages open at once with live results that day.</summary>
    public int PeakWatching { get; set; }
}

/// <summary>How many times one public page was opened on one day.</summary>
public class PageViewCount
{
    public DateOnly Date { get; set; }

    /// <summary>The page's address, such as /leaderboard or /stages/12.</summary>
    public string Path { get; set; } = "";

    public int Views { get; set; }
}
