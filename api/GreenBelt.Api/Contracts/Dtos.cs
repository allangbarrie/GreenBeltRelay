using System.ComponentModel.DataAnnotations;
using GreenBelt.Domain.Entities;

namespace GreenBelt.Api.Contracts;

// DTOs (data transfer objects) are the shapes the API sends and receives. They are deliberately
// separate from the EF entities so the database can change without breaking the React app,
// and so clients can never set fields they shouldn't (ids, EventId, captain, ...).
// "*Request" records come in; the others go out. Validation attributes are checked automatically
// by AddValidation() in Program.cs, which returns a 400 ValidationProblem if they fail.

// ---- Events ----
public record EventDto(int Id, string Name, int Year, DateOnly StartDate);

public record EventRequest(
    [property: Required, StringLength(100)] string Name,
    [property: Range(2000, 2100)] int Year,
    DateOnly StartDate);

// ---- Stages ----
public record StageDto(int Id, int Number, string Name, RaceDay Day, TimeSpan Cutoff, bool IsMountainStage);

public record StageRequest(
    [property: Range(1, 50)] int Number,
    [property: Required, StringLength(100)] string Name,
    RaceDay Day,
    TimeSpan Cutoff,
    bool IsMountainStage);

/// <summary>Copies another event's stages (numbers, names, days, cutoffs) into an event that has none yet.</summary>
public record CopyStagesRequest(int SourceEventId);

// ---- Reference data ----
public record CategoryDto(int Id, string Name, string Sex);
public record TeamCategoryDto(int Id, string Name);

// ---- Teams ----
public record TeamSummaryDto(int Id, string Name, int TeamCategoryId, string TeamCategory, int? FirstBib, int? LastBib, int RunnerCount);

public record TeamDetailDto(int Id, int EventId, string Name, int TeamCategoryId, string TeamCategory, IReadOnlyList<BibDto> Bibs, IReadOnlyList<RunnerDto> Runners);

public record CreateTeamRequest(
    [property: Required, StringLength(60)] string Name,
    int TeamCategoryId,
    [property: Range(1, 99999)] int FirstBib,
    [property: Range(1, 50)] int BibCount = 15);

public record UpdateTeamRequest(
    [property: Required, StringLength(60)] string Name,
    int TeamCategoryId);

public record BibDto(int Id, int Number, int? RunnerId);

// ---- Runners ----
public record RunnerDto(int Id, string FirstName, string LastName, int CategoryId, string Category, int? BibId, int? BibNumber, bool EarlyStartSaturday, bool EarlyStartSunday);

public record RunnerRequest(
    [property: Required, StringLength(50)] string FirstName,
    [property: Required, StringLength(50)] string LastName,
    int CategoryId,
    int? BibId,
    bool EarlyStartSaturday,
    bool EarlyStartSunday);

// ---- Results ----
public record StageResultRowDto(
    int Position,
    int BibNumber,
    string Runner,
    string Team,
    string? Category,
    int? CategoryPosition,
    TimeSpan RecordedTime,
    TimeSpan CountedTime,
    bool CutoffApplied,
    bool EarlyStart,
    TimeSpan BehindLeader,
    TimeSpan? BehindCategoryLeader);

public record StageResultsDto(int StageId, int StageNumber, string StageName, IReadOnlyList<StageResultRowDto> Rows);

/// <summary>An administrator entering or correcting one result by hand.</summary>
public record SetResultRequest(TimeSpan Time);

// ---- Results import ----
// Importing is two steps. Preview reads the rows (from pasted CSV text or the event's Google Sheet) and checks
// each one against the database without changing anything. Save then sends back the rows the admin accepted;
// the API checks them again, because a client can send anything, and adds or updates them.

/// <summary>What saving a row would do.</summary>
public enum ImportStatus
{
    /// <summary>No result yet for this stage and bib: it will be added.</summary>
    New,
    /// <summary>A different time is already saved: it will be replaced.</summary>
    Update,
    /// <summary>The same time is already saved: nothing to do.</summary>
    Unchanged,
    /// <summary>The row can't be saved; see Error.</summary>
    Error,
}

public record ImportRowDto(
    int Line,
    string Stage,
    string Bib,
    string Time,
    int? StageNumber,
    int? BibNumber,
    TimeSpan? RecordedTime,
    string? Team,
    string? Runner,
    ImportStatus Status,
    TimeSpan? CurrentTime,
    string? Error,
    IReadOnlyList<string> Notes);

public record ImportPreviewDto(IReadOnlyList<ImportRowDto> Rows, int New, int Updates, int Unchanged, int Errors);

/// <summary>The contents of a CSV file. The browser reads the file and sends its text, so this is plain JSON.</summary>
public record CsvImportRequest([property: Required, StringLength(1_000_000)] string Text);

public record ResultEntry([property: Range(1, 50)] int StageNumber, [property: Range(1, 99999)] int BibNumber, TimeSpan Time);

public record SaveResultsRequest([property: Required, Length(1, 5000)] List<ResultEntry> Results);

public record SaveResultsDto(int Added, int Updated, int Unchanged);

/// <summary>An event's results sheet, and the address the sheet must be shared with (null if Google Sheets isn't set up).</summary>
public record ResultsSheetDto(string? Url, string? ServiceAccountEmail);

public record ResultsSheetRequest([property: StringLength(500)] string? Url);

// ---- Auth and users ----
public record MyTeamDto(int Id, string Name, int EventId);

/// <summary>Who is signed in. The React app uses this to decide which menus and pages to show.</summary>
public record CurrentUserDto(string Id, string Email, IReadOnlyList<string> Roles, IReadOnlyList<MyTeamDto> Teams);

public record UserDto(string Id, string Email, IReadOnlyList<string> Roles, IReadOnlyList<MyTeamDto> Teams, bool LockedOut);

public record CreateUserRequest(
    [property: Required, EmailAddress, StringLength(256)] string Email,
    [property: Required] string Password,
    [property: Required] string Role);

public record SetRoleRequest([property: Required] string Role);

public record SetPasswordRequest([property: Required] string NewPassword);

/// <summary>Assigns a captain to a team; null removes the captain.</summary>
public record SetCaptainRequest(string? UserId);
