using System.Text;

namespace GreenBelt.Domain.Import;

/// <summary>
/// A small CSV reader (RFC 4180): commas separate cells, and a cell in double quotes may contain commas,
/// line breaks and doubled quotes (""). The old app split each line on ',' which broke on any quoted cell.
/// Results sheets are tiny, so reading the whole text at once is fine.
/// </summary>
public static class Csv
{
    public static List<List<string>> Parse(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c != '"')
                {
                    cell.Append(c);
                }
                else if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    cell.Append('"'); // "" inside quotes is a literal quote
                    i++;
                }
                else
                {
                    quoted = false;
                }
                continue;
            }

            switch (c)
            {
                case '"':
                    quoted = true;
                    break;
                case ',':
                    row.Add(cell.ToString());
                    cell.Clear();
                    break;
                case '\r':
                    break; // Windows line endings: the '\n' that follows ends the row
                case '\n':
                    row.Add(cell.ToString());
                    cell.Clear();
                    rows.Add(row);
                    row = [];
                    break;
                case '\uFEFF' when i == 0:
                    break; // byte order mark that Excel puts at the start of "CSV UTF-8" files
                default:
                    cell.Append(c);
                    break;
            }
        }

        if (cell.Length > 0 || row.Count > 0)
        {
            row.Add(cell.ToString());
            rows.Add(row);
        }

        return rows;
    }
}
