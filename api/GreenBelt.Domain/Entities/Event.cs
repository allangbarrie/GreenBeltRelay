namespace GreenBelt.Domain.Entities;

/// <summary>
/// One running of the relay (e.g. the 2027 event). Everything that changes year to year
/// (stages, teams, bibs, runners, results) belongs to an event, so one database serves every year.
/// </summary>
public class Event
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int Year { get; set; }
    public DateOnly StartDate { get; set; }

    /// <summary>
    /// Link to the Google Sheet the timekeepers fill in for this year, for "Import from sheet".
    /// A new sheet each year, so it belongs to the event. Null when results come from CSV files only.
    /// </summary>
    public string? ResultsSheetUrl { get; set; }

    public List<Stage> Stages { get; set; } = [];
    public List<Team> Teams { get; set; } = [];
}
