namespace GreenBelt.Domain.Entities;

/// <summary>Team competition category, e.g. "Open Mixed". Shared across events.</summary>
public class TeamCategory
{
    public int Id { get; set; }
    public required string Name { get; set; }
}
