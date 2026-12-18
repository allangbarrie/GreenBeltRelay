using System.Text.RegularExpressions;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;

namespace GreenBelt.Api.Import;

/// <summary>
/// Reads the rows of a results sheet. An interface so the integration tests can register a fake one
/// instead of calling Google, and so the endpoint doesn't care where the rows come from.
/// </summary>
public interface IResultsSheetReader
{
    /// <summary>The address a sheet must be shared with so the API can read it; null when not set up.</summary>
    string? ServiceAccountEmail { get; }

    /// <summary>Every row of the sheet as text, as it is displayed in the sheet.</summary>
    /// <exception cref="SheetReadException">The sheet couldn't be read; the message says why, for the admin.</exception>
    Task<IReadOnlyList<IReadOnlyList<string>>> ReadAsync(string sheetUrl, CancellationToken ct);
}

public class SheetReadException(string message) : Exception(message);

/// <summary>Settings in the "GoogleSheets" configuration section.</summary>
public class GoogleSheetsOptions
{
    /// <summary>The service account's JSON key, pasted whole. Use this in Azure (an app setting or Key Vault reference).</summary>
    public string? ServiceAccountKey { get; set; }

    /// <summary>Or: path to the downloaded JSON key file. Handy locally; keep the file out of the repository.</summary>
    public string? ServiceAccountKeyFile { get; set; }
}

/// <summary>
/// Reads a Google Sheet as a *service account*: a Google identity that belongs to the app rather than a person.
/// The organisers share the sheet with the service account's email address (Viewer is enough), exactly as they
/// would with a colleague. No one signs in to Google in the browser, and the key never leaves the server.
/// </summary>
public sealed class GoogleSheetsReader : IResultsSheetReader
{
    readonly SheetsService? _sheets;

    public GoogleSheetsReader(Microsoft.Extensions.Options.IOptions<GoogleSheetsOptions> options)
    {
        var o = options.Value;
        var json = !string.IsNullOrWhiteSpace(o.ServiceAccountKey) ? o.ServiceAccountKey
            : !string.IsNullOrWhiteSpace(o.ServiceAccountKeyFile) ? File.ReadAllText(o.ServiceAccountKeyFile)
            : null;
        if (json is null)
        {
            return; // not set up: ReadAsync explains, and CSV upload still works
        }

        // CredentialFactory.FromJson<ServiceAccountCredential> only accepts a service-account key, so a
        // different kind of credential pasted into the setting by mistake fails here rather than being used.
        var account = CredentialFactory.FromJson<ServiceAccountCredential>(json);
        ServiceAccountEmail = account.Id;
        _sheets = new SheetsService(new BaseClientService.Initializer
        {
            HttpClientInitializer = account.ToGoogleCredential().CreateScoped(SheetsService.Scope.SpreadsheetsReadonly),
            ApplicationName = "GreenBeltRelay",
        });
    }

    public string? ServiceAccountEmail { get; }

    public async Task<IReadOnlyList<IReadOnlyList<string>>> ReadAsync(string sheetUrl, CancellationToken ct)
    {
        if (_sheets is null)
        {
            throw new SheetReadException("Importing from Google Sheets isn't set up on the server. Upload a CSV file instead.");
        }

        if (!GoogleSheetUrl.TryParse(sheetUrl, out var spreadsheetId, out var tabId))
        {
            throw new SheetReadException("The results sheet link isn't a Google Sheets link.");
        }

        try
        {
            // A range with no tab name means the first tab. If the link names a tab (#gid=...), look up its title.
            var range = "A:Z";
            if (tabId is not null)
            {
                var info = await _sheets.Spreadsheets.Get(spreadsheetId).ExecuteAsync(ct);
                var tab = info.Sheets.FirstOrDefault(s => s.Properties.SheetId == tabId)
                    ?? throw new SheetReadException("The tab in the results sheet link no longer exists.");
                range = $"'{tab.Properties.Title.Replace("'", "''")}'!A:Z";
            }

            // FORMATTED_VALUE: cells as they're displayed, so a time shows as "1:02:44" rather than a day fraction.
            var request = _sheets.Spreadsheets.Values.Get(spreadsheetId, range);
            request.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.FORMATTEDVALUE;
            var response = await request.ExecuteAsync(ct);

            return (response.Values ?? [])
                .Select(row => (IReadOnlyList<string>)row.Select(cell => cell?.ToString() ?? "").ToList())
                .ToList();
        }
        catch (GoogleApiException e) when (e.HttpStatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.NotFound)
        {
            throw new SheetReadException($"Google wouldn't open the sheet. Check the link, and that the sheet is shared with {ServiceAccountEmail}.");
        }
        catch (GoogleApiException e)
        {
            throw new SheetReadException($"Google Sheets returned an error: {e.Message}");
        }
    }
}

/// <summary>Finds the spreadsheet id (and tab, if any) in a link such as https://docs.google.com/spreadsheets/d/ID/edit#gid=123.</summary>
public static partial class GoogleSheetUrl
{
    public static bool TryParse(string? url, out string spreadsheetId, out int? tabId)
    {
        spreadsheetId = "";
        tabId = null;
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        var match = SheetId().Match(url);
        if (!match.Success)
        {
            return false;
        }

        spreadsheetId = match.Groups[1].Value;
        var gid = TabId().Match(url);
        if (gid.Success && int.TryParse(gid.Groups[1].Value, out var id))
        {
            tabId = id;
        }
        return true;
    }

    [GeneratedRegex(@"^https://docs\.google\.com/spreadsheets/d/([A-Za-z0-9_-]{20,})")]
    private static partial Regex SheetId();

    [GeneratedRegex(@"[#?&]gid=(\d+)")]
    private static partial Regex TabId();
}
