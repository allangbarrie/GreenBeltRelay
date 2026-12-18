namespace GreenBelt.Domain.Entities;

/// <summary>
/// The course record for a stage in a runner category. Records span every year, so they refer
/// to the stage by its number on the course rather than to one event's stage row.
/// </summary>
public class StageRecord
{
    public int Id { get; set; }
    public int StageNumber { get; set; }

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    public TimeSpan Time { get; set; }

    /// <summary>Who set it, as it should appear on the records page. Optional: older records may not say.</summary>
    public string? Holder { get; set; }

    /// <summary>The year it was set.</summary>
    public int? Year { get; set; }
}
