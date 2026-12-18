using System.Globalization;
using System.Text.RegularExpressions;

namespace GreenBelt.Domain.Import;

/// <summary>One row of a results sheet, read but not yet checked against the database.</summary>
/// <param name="Line">Row number in the sheet (1 = first row), so problems can be found and fixed there.</param>
/// <param name="StageText">The cells as typed, shown back to the user when a row has a problem.</param>
/// <param name="StageNumber">The parsed values, or null when the cell couldn't be read.</param>
/// <param name="Time">
/// Null when the cell is blank (the runner finished but no time was taken), for a runner who didn't finish, and for
/// an unreadable time.
/// </param>
/// <param name="DidNotFinish">The time cell said "DNF": the runner started but didn't finish.</param>
/// <param name="Error">Why the row can't be used, or null.</param>
public record ResultLine(
    int Line,
    string StageText,
    string BibText,
    string TimeText,
    int? StageNumber,
    int? BibNumber,
    TimeSpan? Time,
    string? Error,
    bool DidNotFinish = false);

/// <summary>
/// Turns the rows of a results sheet (from a CSV file or a Google Sheet) into <see cref="ResultLine"/>s.
///
/// Two layouts are understood:
/// <list type="bullet">
/// <item><b>Flat</b>: one table of stage, bib and time. A header row is optional: if the first row names the columns
/// (e.g. "Stage, Bib, Time" or "Bib No, Stage, Finish time"), they are found by name and may be in any order, and
/// other columns such as a runner's name are ignored. Without a header the first three columns are stage, bib,
/// time, as in the old app's CSV files.</item>
/// <item><b>Stage blocks</b>: the timekeepers' sheet, with every stage one below the other. Each block starts with a
/// title row naming the stage ("Green Belt Relay - Stage 4 Results"), then rows about the stage (start time,
/// cutoff...), then a header row naming the Bib and Time columns, then one row per runner. The stage comes from the
/// title. Anything above the first title, and between a title and its header, is ignored.</item>
/// </list>
/// The time may be "DNF" for a runner who didn't finish, or blank when the runner finished but no time was taken (it
/// counts as the cutoff). Rows with no bib and no time are skipped.
/// </summary>
public static partial class ResultSheet
{
    public static List<ResultLine> Read(IReadOnlyList<IReadOnlyList<string>> rows) =>
        rows.Any(r => StageTitle(r) is not null) ? ReadStageBlocks(rows) : ReadFlat(rows);

    static List<ResultLine> ReadFlat(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var lines = new List<ResultLine>();
        var (stageCol, bibCol, timeCol) = (0, 1, 2);
        var first = true;

        for (var i = 0; i < rows.Count; i++)
        {
            var cells = rows[i];
            if (cells.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            if (first)
            {
                first = false;
                if (TryReadHeader(cells, out var columns) && columns.Stage >= 0)
                {
                    (stageCol, bibCol, timeCol) = columns;
                    continue;
                }
            }

            lines.Add(ReadLine(i + 1, Cell(cells, stageCol), Cell(cells, bibCol), Cell(cells, timeCol)));
        }

        return lines;
    }

    static List<ResultLine> ReadStageBlocks(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var lines = new List<ResultLine>();
        string? stage = null;            // from the current block's title
        (int Bib, int Time)? columns = null; // from the current block's header; null until it's been seen

        for (var i = 0; i < rows.Count; i++)
        {
            var cells = rows[i];
            if (StageTitle(cells) is { } title)
            {
                (stage, columns) = (title, null);
                continue;
            }

            if (stage is null)
            {
                continue; // above the first title: instructions and the like
            }

            if (TryReadHeader(cells, out var header))
            {
                columns = (header.Bib, header.Time);
                continue;
            }

            if (columns is not { } c)
            {
                continue; // the block's rows about the stage (start time, cutoff...), before its header
            }

            var (bib, time) = (Cell(cells, c.Bib), Cell(cells, c.Time));
            if (bib.Length == 0 && time.Length == 0)
            {
                continue; // a spare row: formulas such as the position fill it, but nothing was entered
            }

            lines.Add(ReadLine(i + 1, stage, bib, time));
        }

        return lines;
    }

    public static ResultLine ReadLine(int line, string stageText, string bibText, string timeText)
    {
        int? stage = RaceTime.TryParseStageNumber(stageText, out var s) ? s : null;
        int? bib = int.TryParse(bibText, NumberStyles.None, CultureInfo.InvariantCulture, out var b) && b > 0 ? b : null;
        var dnf = IsDidNotFinish(timeText);
        TimeSpan? time = !dnf && RaceTime.TryParseFinishTime(timeText, out var t) ? t : null;

        var error =
            stage is null ? (stageText.Length == 0 ? "No stage." : $"\"{stageText}\" isn't a stage number.")
            : bib is null ? (bibText.Length == 0 ? "No bib number." : $"\"{bibText}\" isn't a bib number.")
            : time is null && !dnf && timeText.Length > 0 ? $"\"{timeText}\" isn't a time. Use h:mm:ss, e.g. 1:02:44, DNF, or leave it blank."
            : null;

        return new ResultLine(line, stageText, bibText, timeText, stage, bib, time, error, dnf);
    }

    /// <summary>"DNF", in any case, with or without dots: the runner didn't finish.</summary>
    public static bool IsDidNotFinish(string? text) =>
        text is not null && text.Replace(".", "").Trim().Equals("DNF", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A row naming the bib and time columns, each in its own cell; the stage column is optional (-1 when absent).
    /// "Adjusted time" is never the time column: in the timekeepers' sheet it's a formula that caps the recorded
    /// time at the cutoff, and the import needs the time as recorded.
    /// </summary>
    static bool TryReadHeader(IReadOnlyList<string> cells, out (int Stage, int Bib, int Time) columns)
    {
        int Find(Func<string, bool> matches)
        {
            for (var c = 0; c < cells.Count; c++)
            {
                if (matches(cells[c]))
                {
                    return c;
                }
            }
            return -1;
        }

        static bool Has(string cell, string word) => cell.Contains(word, StringComparison.OrdinalIgnoreCase);

        columns = (
            Find(cell => Has(cell, "stage")),
            Find(cell => Has(cell, "bib")),
            Find(cell => Has(cell, "time") && !Has(cell, "adjusted")));

        // Each in a cell of its own: an instruction such as "Enter bib numbers... times into column D" isn't a header.
        return columns.Bib >= 0 && columns.Time >= 0 && columns.Bib != columns.Time
            && columns.Stage != columns.Bib && columns.Stage != columns.Time;
    }

    /// <summary>
    /// The stage number when the row is a stage block's title: its only filled cell names a stage, such as
    /// "Green Belt Relay - Stage 4 Results". Otherwise null.
    /// </summary>
    static string? StageTitle(IReadOnlyList<string> cells)
    {
        var filled = cells.Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
        if (filled.Count != 1)
        {
            return null;
        }

        var match = StageTitlePattern().Match(filled[0]);
        return match.Success ? match.Groups[1].Value : null;
    }

    [GeneratedRegex(@"\bstage\s+(\d{1,3})\b", RegexOptions.IgnoreCase)]
    private static partial Regex StageTitlePattern();

    static string Cell(IReadOnlyList<string> cells, int column) =>
        column < cells.Count ? cells[column].Trim() : "";
}
