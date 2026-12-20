using System.ComponentModel.DataAnnotations;
using GreenBelt.Domain;
using GreenBelt.Domain.Entities;

namespace GreenBelt.Api.Contracts;

// DTOs (data transfer objects) are the shapes the API sends and receives. They are deliberately
// separate from the EF entities so the database can change without breaking the React app,
// and so clients can never set fields they shouldn't (ids, EventId, captain, ...).
// "*Request" records come in; the others go out. Validation attributes are checked automatically
// by AddValidation() in Program.cs, which returns a 400 ValidationProblem if they fail.

// ---- Events ----
/// <param name="Penalties">Seconds beyond the stage cutoff that each kind of entry counts as. Public, so pages can explain them.</param>
public record EventDto(int Id, string Name, int Year, DateOnly StartDate, PenaltiesDto Penalties);

/// <summary>Seconds added to the stage cutoff: for an early starter, a runner who didn't finish, and a team with no runner.</summary>
public record PenaltiesDto(int EarlyStartSeconds, int DidNotFinishSeconds, int NoRunnerSeconds);

public record PenaltiesRequest(
    [property: Range(0, Penalties.MaxSeconds)] int EarlyStartSeconds,
    [property: Range(0, Penalties.MaxSeconds)] int DidNotFinishSeconds,
    [property: Range(0, Penalties.MaxSeconds)] int NoRunnerSeconds);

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

// ---- Sign-in ----
/// <param name="Code">The code from the sign-in email.</param>
/// <param name="TrustDevice">Don't ask for a code on this browser for 30 days.</param>
public record TwoFactorCodeRequest([property: Required, StringLength(20)] string Code, bool TrustDevice = false);

// ---- Reference data ----
public record CategoryDto(int Id, string Name, string Sex);
/// <param name="Rules">Who may run in it, in words, e.g. "At least 2 women, any age."</param>
public record TeamCategoryDto(int Id, string Name, string Rules);

// ---- Teams ----
public record TeamSummaryDto(int Id, string Name, int TeamCategoryId, string TeamCategory, int? FirstBib, int? LastBib, int RunnerCount);

/// <param name="Warnings">Where the runners don't fit the team category's rules. Only a warning: nothing is enforced.</param>
public record TeamDetailDto(int Id, int EventId, string Name, int TeamCategoryId, string TeamCategory, IReadOnlyList<BibDto> Bibs, IReadOnlyList<RunnerDto> Runners, IReadOnlyList<string> Warnings);

public record CreateTeamRequest(
    [property: Required, StringLength(60)] string Name,
    int TeamCategoryId,
    [property: Range(1, 99999)] int FirstBib,
    [property: Range(1, 50)] int BibCount = 15);

public record UpdateTeamRequest(
    [property: Required, StringLength(60)] string Name,
    int TeamCategoryId);

public record BibDto(int Id, int Number, int? RunnerId);

/// <summary>A spare bib, by number, to move from another team in the event.</summary>
public record MoveBibRequest([property: Range(1, 99999)] int Number);

// ---- Runners ----
/// <param name="EarlyStartSaturdayStage">The Saturday stage the runner starts early on, if any.</param>
/// <param name="EarlyStartSundayStage">The Sunday stage the runner starts early on, if any.</param>
public record RunnerDto(int Id, string FirstName, string LastName, int CategoryId, string Category, int? BibId, int? BibNumber, int? EarlyStartSaturdayStage, int? EarlyStartSundayStage);

public record RunnerRequest(
    [property: Required, StringLength(50)] string FirstName,
    [property: Required, StringLength(50)] string LastName,
    int CategoryId,
    int? BibId,
    int? EarlyStartSaturdayStage,
    int? EarlyStartSundayStage);

// ---- Results ----
/// <param name="BibNumber">Null for a "no runner" entry: the team had nobody on the stage.</param>
/// <param name="RecordedTime">The time the runner ran; null when no time was taken, for a DNF and for "no runner".</param>
/// <param name="CutoffApplied">The runner counts as the cutoff: they ran over it, or no time was taken.</param>
public record StageResultRowDto(
    int Position,
    int TeamId,
    int? BibNumber,
    string Runner,
    string Team,
    string? Category,
    int? CategoryPosition,
    TimeSpan? RecordedTime,
    TimeSpan CountedTime,
    bool CutoffApplied,
    bool EarlyStart,
    bool NoRunner,
    bool DidNotFinish,
    TimeSpan BehindLeader,
    TimeSpan? BehindCategoryLeader);

public record StageResultsDto(int StageId, int StageNumber, string StageName, IReadOnlyList<StageResultRowDto> Rows);

/// <summary>The runners who declared an early start on a stage, for its timekeepers: they've already gone.</summary>
public record StageEarlyStartersDto(int StageId, int StageNumber, string StageName, RaceDay Day, IReadOnlyList<EarlyStarterDto> Starters);

/// <param name="BibNumber">Null if the runner has no bib yet.</param>
public record EarlyStarterDto(int? BibNumber, string Runner, string Team);

/// <summary>An administrator entering or correcting one result by hand.</summary>
/// <param name="Time">The finishing time. Null when no time was taken (counts as the cutoff) or the runner didn't finish.</param>
/// <param name="DidNotFinish">The runner started but didn't finish: counts as the stage cutoff + 2 seconds.</param>
public record SetResultRequest(TimeSpan? Time, bool DidNotFinish = false);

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
    IReadOnlyList<string> Notes,
    bool DidNotFinish,
    bool CurrentDidNotFinish);

/// <summary>Teams with no result on a stage. Every team runs every stage, so each one is a result still to come (or lost).</summary>
public record MissingResultsDto(int StageId, int StageNumber, string StageName, IReadOnlyList<string> Teams);

/// <param name="Missing">For the stages in the sheet: teams that would still have no result once it's saved.</param>
public record ImportPreviewDto(IReadOnlyList<ImportRowDto> Rows, int New, int Updates, int Unchanged, int Errors, IReadOnlyList<MissingResultsDto> Missing);

/// <summary>The contents of a CSV file. The browser reads the file and sends its text, so this is plain JSON.</summary>
public record CsvImportRequest([property: Required, StringLength(1_000_000)] string Text);

/// <param name="Time">Null when no time was taken, or when DidNotFinish is true.</param>
public record ResultEntry(
    [property: Range(1, 50)] int StageNumber,
    [property: Range(1, 99999)] int BibNumber,
    TimeSpan? Time,
    bool DidNotFinish = false);

public record SaveResultsRequest([property: Required, Length(1, 5000)] List<ResultEntry> Results);

public record SaveResultsDto(int Added, int Updated, int Unchanged);

/// <summary>Give teams a "no runner" entry (the cutoff) on a stage. Null or empty: every team without an entry.</summary>
public record NoRunnerRequest(List<int>? TeamIds);

public record NoRunnerResultDto(int Added);

/// <summary>An event's results sheet, and the address the sheet must be shared with (null if Google Sheets isn't set up).</summary>
public record ResultsSheetDto(string? Url, string? ServiceAccountEmail);

public record ResultsSheetRequest([property: StringLength(500)] string? Url);

// ---- Standings ----
public record StageRefDto(int Number, string Name);

/// <param name="Position">Null for a team still missing a stage: it can't fairly be placed yet.</param>
/// <param name="PreviousPosition">Position after the stage before, to show who moved up or down.</param>
public record LeaderboardRowDto(
    int? Position,
    int? PreviousPosition,
    int TeamId,
    string Team,
    string TeamCategory,
    int? CategoryPosition,
    TimeSpan Total,
    TimeSpan? BehindLeader,
    TimeSpan? BehindCategoryLeader,
    IReadOnlyList<int> MissingStages,
    string? NotEligible = null);

/// <param name="AfterStage">The stage the totals run up to; null when there are no results yet.</param>
/// <param name="StagesWithResults">Stages that have any results, for choosing "after stage N".</param>
public record LeaderboardDto(int? AfterStage, IReadOnlyList<StageRefDto> StagesWithResults, IReadOnlyList<LeaderboardRowDto> Rows);

/// <param name="StageTimes">The team's counted time on each mountain stage, in the same order as MountainsDto.Stages.</param>
public record MountainRowDto(
    int? Position,
    int TeamId,
    string Team,
    string TeamCategory,
    int? CategoryPosition,
    IReadOnlyList<TimeSpan?> StageTimes,
    TimeSpan Total,
    TimeSpan? BehindLeader,
    IReadOnlyList<int> MissingStages);

/// <param name="Stages">Every mountain stage. Totals count those with results so far.</param>
public record MountainsDto(IReadOnlyList<StageRefDto> Stages, IReadOnlyList<MountainRowDto> Rows);

// ---- Following a team ----
/// <summary>One stage of a team's race, as a spectator following the team sees it.</summary>
/// <param name="HasResults">The stage has been run: some team has a result on it. The fields below are null until then.</param>
/// <param name="Runner">Who ran for the team; null for a "no runner" entry, or when the team has no result yet.</param>
/// <param name="StagePosition">The team's place on this stage alone, out of <paramref name="StageEntries"/>.</param>
/// <param name="StageCategoryPosition">The runner's place within their runner category on this stage.</param>
/// <param name="RunningTotal">The team's counted times added up to and including this stage.</param>
/// <param name="Position">The team's overall place after this stage; null while it is missing a stage so far.</param>
public record TeamStageDto(
    int StageId,
    int StageNumber,
    string StageName,
    bool HasResults,
    int? BibNumber,
    string? Runner,
    string? RunnerCategory,
    TimeSpan? RecordedTime,
    TimeSpan? CountedTime,
    bool CutoffApplied,
    bool EarlyStart,
    bool NoRunner,
    bool DidNotFinish,
    int? StagePosition,
    int? StageCategoryPosition,
    int StageEntries,
    TimeSpan? RunningTotal,
    int? Position,
    int? CategoryPosition);

/// <summary>A team's race so far: its place now and every stage, for the public "follow a team" page.</summary>
/// <param name="AfterStage">The latest stage with results, which the summary figures run up to; null before the race.</param>
/// <param name="Position">Overall place now; null while the team is missing a stage.</param>
/// <param name="TeamCount">How many teams are placed, for "12th of 58".</param>
public record TeamResultsDto(
    int TeamId,
    int EventId,
    string Team,
    string TeamCategory,
    int? AfterStage,
    int? Position,
    int? CategoryPosition,
    int TeamCount,
    TimeSpan Total,
    TimeSpan? BehindLeader,
    TimeSpan? BehindCategoryLeader,
    IReadOnlyList<int> MissingStages,
    IReadOnlyList<TeamStageDto> Stages,
    string? NotEligible = null);

/// <summary>A runner who has run a stage, for finding their team by name.</summary>
public record RunnerIndexDto(string Runner, int TeamId, string Team, IReadOnlyList<int> Stages);

// ---- Records ----
public record RecordDto(int StageNumber, int CategoryId, string Category, Sex Sex, TimeSpan Time, string? Holder, int? Year);

public record RecordRequest(TimeSpan Time, [property: StringLength(100)] string? Holder, [property: Range(1950, 2100)] int? Year);

/// <summary>
/// A result this year faster than the course record for its stage and category: a candidate for the records page.
/// BeatsOverall: also faster than every record on the stage for runners of the same sex.
/// </summary>
public record RecordBreakerDto(
    int StageNumber,
    string StageName,
    int BibNumber,
    string Runner,
    string Team,
    int CategoryId,
    string Category,
    TimeSpan Time,
    TimeSpan RecordTime,
    string? RecordHolder,
    int? RecordYear,
    bool BeatsOverall);

// ---- Auth and users ----
public record MyTeamDto(int Id, string Name, int EventId);

/// <summary>Who is signed in. The React app uses this to decide which menus and pages to show.</summary>
public record CurrentUserDto(string Id, string Email, IReadOnlyList<string> Roles, IReadOnlyList<MyTeamDto> Teams);

/// <param name="HasPassword">False for an account added from a team list whose holder hasn't chosen a password yet.</param>
/// <param name="InvitedAt">When they were last emailed a link to choose their password.</param>
public record UserDto(string Id, string Email, IReadOnlyList<string> Roles, IReadOnlyList<MyTeamDto> Teams, bool LockedOut, bool HasPassword, DateTimeOffset? InvitedAt);

/// <summary>Who to email a "choose your password" link: these accounts, or (when empty) every captain not yet invited.</summary>
public record SendInvitesRequest(IReadOnlyList<string>? UserIds);

/// <param name="Sent">Invites emailed.</param>
/// <param name="AlreadyActive">Accounts skipped because they already have a password.</param>
/// <param name="EmailWorking">False when email isn't set up, so nothing actually reached anyone.</param>
public record SendInvitesDto(int Sent, int AlreadyActive, bool EmailWorking);

// ---- Adding teams from a list ----
public record TeamListRequest([property: Required, StringLength(100_000)] string Text);

public enum TeamImportStatus
{
    New,
    Skipped,
    Error,
}

/// <param name="Line">Row number in the list, counting any header.</param>
/// <param name="FirstBib">The race numbers the team would get (new teams only).</param>
/// <param name="NewCaptain">The captain's email has no account yet: one would be created, with an invite to send later.</param>
public record TeamImportRowDto(
    int Line,
    string Team,
    string Category,
    string CaptainEmail,
    TeamImportStatus Status,
    int? FirstBib,
    int? LastBib,
    bool NewCaptain,
    string? Error,
    IReadOnlyList<string> Notes);

public record TeamImportPreviewDto(IReadOnlyList<TeamImportRowDto> Rows, int New, int Skipped, int Errors, int NewCaptains);

public record TeamImportResultDto(int TeamsAdded, int CaptainsCreated, int Skipped, int Errors);

public record CreateUserRequest(
    [property: Required, EmailAddress, StringLength(256)] string Email,
    [property: Required] string Password,
    [property: Required] string Role);

public record SetRoleRequest([property: Required] string Role);

public record SetPasswordRequest([property: Required] string NewPassword);

/// <summary>Assigns a captain to a team; null removes the captain.</summary>
public record SetCaptainRequest(string? UserId);

// ---- Usage ----

/// <summary>A spectator opened a public page: its address, such as /leaderboard or /stages/12.</summary>
public record PageViewRequest([property: Required, MaxLength(100)] string Path);

/// <summary>Spectator numbers for the admin Usage page.</summary>
/// <param name="WatchingNow">Pages open with live results right now.</param>
/// <param name="Days">The most recent days with any use, newest first.</param>
public record UsageDto(int WatchingNow, IReadOnlyList<UsageDayDto> Days);

public record UsageDayDto(DateOnly Date, int Visitors, int PageViews, int PeakWatching, IReadOnlyList<PageViewsDto> Pages);

/// <param name="Label">The page as a person would name it, such as "Leaderboard" or "Stage 4: Hilly Bit".</param>
public record PageViewsDto(string Path, string Label, int Views);

// ---- Captains' corrections ----
/// <summary>A captain's correction to their team's result on a stage: who ran it, and their time.</summary>
/// <param name="BibNumber">The bib of the team member who ran the stage.</param>
/// <param name="Time">The time they ran; leave it out if it isn't known. Ignored when DidNotFinish is set.</param>
/// <param name="Note">Anything that helps the organisers check it.</param>
public record CorrectionRequest(
    int BibNumber,
    TimeSpan? Time,
    bool DidNotFinish = false,
    [property: StringLength(500)] string? Note = null);

public record RejectCorrectionRequest([property: StringLength(500)] string? Reason);

/// <param name="BibNumber">Null for a "no runner" entry.</param>
/// <param name="Runner">The name of the runner with that bib, if one is listed.</param>
public record CorrectionResultDto(int? BibNumber, string? Runner, TimeSpan? Time, bool DidNotFinish);

/// <param name="Current">The team's result on the stage as it stands now (null if it has none). For a pending
/// correction, it's what approving would replace.</param>
/// <param name="Proposed">What the captain says it should be.</param>
public record CorrectionDto(
    int Id,
    int StageId,
    int StageNumber,
    string StageName,
    int TeamId,
    string Team,
    CorrectionStatus Status,
    CorrectionResultDto? Current,
    CorrectionResultDto Proposed,
    string? Note,
    string RequestedBy,
    DateTimeOffset RequestedAt,
    string? ReviewedBy,
    DateTimeOffset? ReviewedAt,
    string? ReviewNote);

// ---- Team eligibility ----
/// <summary>A team the eligibility rule has something to say about, or that the organisers have decided on.</summary>
/// <param name="Out">Why the team is no longer eligible whatever the organisers decide (a did-not-finish or a stage
/// with no runner), or null.</param>
/// <param name="ToDecide">Substitutions for the organisers to decide on: allowed if a runner was injured.</param>
/// <param name="NotEligible">What the public pages show: why the team is shown as not eligible, or null.</param>
public record TeamEligibilityDto(
    int TeamId,
    string Team,
    string Category,
    string? Out,
    IReadOnlyList<string> ToDecide,
    EligibilityDecision Decision,
    string? Note,
    string? NotEligible);

/// <summary>The organisers' decision on a team.</summary>
/// <param name="Note">The reason. Required for NotEligible, when the public pages show it.</param>
public record EligibilityDecisionRequest(
    EligibilityDecision Decision,
    [property: StringLength(200)] string? Note = null);
