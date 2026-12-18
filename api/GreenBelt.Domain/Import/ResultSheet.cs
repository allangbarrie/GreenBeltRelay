using System.Globalization;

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
/// The columns are stage, bib and time. The time may be "DNF" for a runner who didn't finish, or blank when the runner
/// finished but no time was taken (it counts as the cutoff). A header row is optional: if the first row names the columns
/// (e.g. "Stage, Bib, Time" or "Bib No, Stage, Finish time"), they are found by name and may be in any order,
/// and other columns such as a runner's name are ignored. Without a header the first three columns are
/// stage, bib, time, as in the old app's CSV files. Blank rows are skipped.
/// </summary>
public static class ResultSheet
{
    public static List<ResultLine> Read(IReadOnlyList<IReadOnlyList<string>> rows)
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
                if (TryReadHeader(cells, out var columns))
                {
                    (stageCol, bibCol, timeCol) = columns;
                    continue;
                }
            }

            lines.Add(ReadLine(i + 1, Cell(cells, stageCol), Cell(cells, bibCol), Cell(cells, timeCol)));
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

    static bool TryReadHeader(IReadOnlyList<string> cells, out (int Stage, int Bib, int Time) columns)
    {
        int Find(string word)
        {
            for (var c = 0; c < cells.Count; c++)
            {
                if (cells[c].Contains(word, StringComparison.OrdinalIgnoreCase))
                {
                    return c;
                }
            }
            return -1;
        }

        columns = (Find("stage"), Find("bib"), Find("time"));
        return columns.Stage >= 0 && columns.Bib >= 0 && columns.Time >= 0;
    }

    static string Cell(IReadOnlyList<string> cells, int column) =>
        column < cells.Count ? cells[column].Trim() : "";
}
