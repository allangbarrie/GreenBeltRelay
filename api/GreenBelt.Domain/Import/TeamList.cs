namespace GreenBelt.Domain.Import;

/// <summary>
/// A list of teams to add, as CSV: team name, team category, and (optionally) the captain's email, one team per row.
/// A header row is allowed and skipped, so a sheet saved from Excel or Google Sheets can be used as it is.
/// </summary>
public static class TeamList
{
    /// <param name="Line">The row number in the file, counting the header, so it matches what the admin sees.</param>
    public record Row(int Line, string Team, string Category, string CaptainEmail);

    public static List<Row> Parse(string text)
    {
        var rows = new List<Row>();
        var lines = Csv.Parse(text);
        for (var i = 0; i < lines.Count; i++)
        {
            var cells = lines[i].Select(c => c.Trim()).ToList();
            if (cells.All(c => c.Length == 0))
            {
                continue; // blank lines, e.g. at the end of a pasted list
            }

            if (i == 0 && IsHeader(cells))
            {
                continue;
            }

            string Cell(int n) => n < cells.Count ? cells[n] : "";
            rows.Add(new Row(i + 1, Cell(0), Cell(1), Cell(2)));
        }

        return rows;
    }

    // Strict on purpose: a first team called "Team Hill" or "Team 1" must not be taken for a header.
    static readonly string[] TeamHeadings = ["team", "team name", "teams"];
    static readonly string[] CategoryHeadings = ["category", "team category"];

    static bool IsHeader(List<string> cells) =>
        TeamHeadings.Contains(cells[0], StringComparer.OrdinalIgnoreCase)
        || (cells.Count > 1 && CategoryHeadings.Contains(cells[1], StringComparer.OrdinalIgnoreCase));
}
