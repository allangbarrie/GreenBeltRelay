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
}
