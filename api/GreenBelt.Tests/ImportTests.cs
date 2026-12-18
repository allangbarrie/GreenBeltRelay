using GreenBelt.Api.Import;
using GreenBelt.Domain.Import;

namespace GreenBelt.Tests;

public class CsvTests
{
    [Fact]
    public void Splits_rows_and_cells() =>
        Assert.Equal([["1", "2", "3"], ["4", "5", "6"]], Csv.Parse("1,2,3\n4,5,6\n"));

    [Fact]
    public void Handles_windows_line_endings_and_a_missing_final_newline() =>
        Assert.Equal([["a", "b"], ["c", "d"]], Csv.Parse("a,b\r\nc,d"));

    [Fact]
    public void Quoted_cells_may_contain_commas_quotes_and_line_breaks() =>
        Assert.Equal([["Smith, Jo", "say \"hi\"", "two\nlines"]], Csv.Parse("\"Smith, Jo\",\"say \"\"hi\"\"\",\"two\nlines\""));

    [Fact]
    public void Ignores_the_byte_order_mark_excel_adds() =>
        Assert.Equal([["Stage", "Bib"]], Csv.Parse("\uFEFFStage,Bib"));

    [Fact]
    public void Keeps_empty_cells() =>
        Assert.Equal([["1", "", "3"]], Csv.Parse("1,,3"));
}

public class ResultSheetTests
{
    static List<ResultLine> Read(params string[][] rows) => ResultSheet.Read(rows);

    [Fact]
    public void Without_a_header_the_columns_are_stage_bib_time()
    {
        var line = Assert.Single(Read(["Stage 4", "17", "1:02:44"]));
        Assert.Equal((4, 17, TimeSpan.Parse("01:02:44")), (line.StageNumber, line.BibNumber, line.Time));
        Assert.Null(line.Error);
        Assert.Equal(1, line.Line);
    }

    [Fact]
    public void A_header_row_can_put_the_columns_in_any_order_with_extra_columns()
    {
        var lines = Read(
            ["Runner", "Bib No", "Finish time", "Stage"],
            ["Jo Bloggs", "17", "0:55:10", "3"]);

        var line = Assert.Single(lines);
        Assert.Equal((3, 17, TimeSpan.Parse("00:55:10")), (line.StageNumber, line.BibNumber, line.Time));
        Assert.Equal(2, line.Line); // the row number in the sheet, header included
    }

    [Fact]
    public void Blank_rows_are_skipped_but_line_numbers_still_match_the_sheet()
    {
        var lines = Read(["1", "5", "1:00:00"], ["", "", ""], [], ["2", "6", "1:10:00"]);
        Assert.Equal([1, 4], lines.Select(l => l.Line));
    }

    [Theory]
    [InlineData("DNF")]
    [InlineData("dnf")]
    [InlineData(" D.N.F. ")]
    public void A_time_of_DNF_means_the_runner_did_not_finish(string time)
    {
        var line = Assert.Single(Read(["3", "17", time]));
        Assert.True(line.DidNotFinish);
        Assert.Null(line.Time);
        Assert.Null(line.Error);
    }

    [Fact]
    public void A_blank_time_means_no_time_was_taken()
    {
        var line = Assert.Single(Read(["1", "5", ""]));
        Assert.Equal(((TimeSpan?)null, false, (string?)null), (line.Time, line.DidNotFinish, line.Error));
    }

    /// <summary>The layout of the timekeepers' Google Sheet, with invented teams and times.</summary>
    [Fact]
    public void Reads_the_timekeepers_sheet_with_a_block_per_stage()
    {
        var lines = Read(
            ["", "Enter bib numbers in column C.\nCopy/enter times into column D."],
            [],
            ["", "Green Belt Relay - Stage 1 Results"],
            ["1", "Start time", "", "8:30"],
            ["1", "Cutoff (clock)", "", "10:48"],
            [],
            ["Column 24", "Pos", "Bib ", "Recorded Time", "Team", "Adjusted Time"],
            ["1", "1", "816", "1:11:45", "Team A", "1:11:45"],
            ["1", "2", "195", "2:30:00", "Team B", "2:18:00"], // over the cutoff: the recorded time is what's read
            ["1", "3", "", "", "", ""],                        // a spare row: only the position formula
            [],
            ["", "Green Belt Relay - Stage 2 Results"],
            ["2", "Stage record", "", "0:54:16"],
            ["Column 24", "Pos", "Bib ", "Time", "Team", "Adjusted Time"],
            ["2", "1", "17", "dnf", "Team C", ""],
            ["2", "2", "18", "", "Team D", ""]);

        Assert.Equal(
            [(8, 1, 816, "01:11:45", false), (9, 1, 195, "02:30:00", false), (15, 2, 17, "", true), (16, 2, 18, "", false)],
            lines.Select(l => (l.Line, l.StageNumber!.Value, l.BibNumber!.Value, l.Time?.ToString() ?? "", l.DidNotFinish)));
        Assert.All(lines, l => Assert.Null(l.Error));
    }

    [Fact]
    public void An_adjusted_time_column_is_never_read_as_the_time()
    {
        var line = Assert.Single(Read(["Stage", "Bib", "Adjusted time", "Time"], ["4", "17", "1:20:00", "1:25:00"]));
        Assert.Equal(TimeSpan.Parse("01:25:00"), line.Time);
    }

    [Theory]
    [InlineData("", "5", "1:00:00", "No stage.")]
    [InlineData("Start", "5", "1:00:00", "\"Start\" isn't a stage number.")]
    [InlineData("1", "", "1:00:00", "No bib number.")]
    [InlineData("1", "5a", "1:00:00", "\"5a\" isn't a bib number.")]
    [InlineData("1", "5", "62:10", "\"62:10\" isn't a time. Use h:mm:ss, e.g. 1:02:44, DNF, or leave it blank.")]
    [InlineData("1", "5", "0:00:00", "\"0:00:00\" isn't a time. Use h:mm:ss, e.g. 1:02:44, DNF, or leave it blank.")]
    public void Explains_rows_it_cannot_read(string stage, string bib, string time, string error) =>
        Assert.Equal(error, Assert.Single(Read([stage, bib, time])).Error);
}

public class GoogleSheetUrlTests
{
    const string Id = "1AbCdEfGhIjKlMnOpQrStUvWxYz0123456789_-";

    [Theory]
    [InlineData("https://docs.google.com/spreadsheets/d/" + Id + "/edit", null)]
    [InlineData("https://docs.google.com/spreadsheets/d/" + Id + "/edit#gid=0", 0)]
    [InlineData("https://docs.google.com/spreadsheets/d/" + Id + "/edit?gid=123456#gid=123456", 123456)]
    public void Finds_the_spreadsheet_and_tab(string url, int? tab)
    {
        Assert.True(GoogleSheetUrl.TryParse(url, out var id, out var tabId));
        Assert.Equal(Id, id);
        Assert.Equal(tab, tabId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("https://example.com/spreadsheets/d/" + Id)]
    [InlineData("http://docs.google.com/spreadsheets/d/" + Id)]
    [InlineData("https://docs.google.com/document/d/" + Id)]
    public void Rejects_other_links(string url) =>
        Assert.False(GoogleSheetUrl.TryParse(url, out _, out _));
}
