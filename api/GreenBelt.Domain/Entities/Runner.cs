namespace GreenBelt.Domain.Entities;

public class Runner
{
    public int Id { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }

    public int TeamId { get; set; }
    public Team? Team { get; set; }

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    /// <summary>The bib this runner wears. A bib can be assigned to at most one runner.</summary>
    public int? BibId { get; set; }
    public Bib? Bib { get; set; }

    // Early-start fields carried over unchanged from the 2026 "AddEarlStarter" migration.
    public int? Saturday { get; set; }
    public int? Sunday { get; set; }
}
