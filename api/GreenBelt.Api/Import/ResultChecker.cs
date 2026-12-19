using GreenBelt.Api.Contracts;
using GreenBelt.Data;
using GreenBelt.Domain;
using GreenBelt.Domain.Entities;
using GreenBelt.Domain.Import;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Import;

/// <summary>
/// Checks results sheet rows against an event's stages, bibs, runners and saved results, and saves them.
/// Preview and save share these checks, so what the admin was shown is exactly what gets saved.
/// </summary>
public static class ResultChecker
{
    /// <summary>A checked row, with the database ids needed to save it.</summary>
    public record CheckedRow(ImportRowDto Dto, int? StageId, int? BibId, int? TeamId);

    /// <param name="Missing">Teams that would still have no result on the stages in the sheet, once it's saved.</param>
    public record CheckResult(List<CheckedRow> Rows, List<MissingResultsDto> Missing);

    public static async Task<CheckResult> CheckAsync(GreenBeltDbContext db, int eventId, IReadOnlyList<ResultLine> lines, CancellationToken ct)
    {
        // A handful of queries load everything the checks need, however many rows there are.
        var stages = await db.Stages.AsNoTracking().Where(s => s.EventId == eventId).ToDictionaryAsync(s => s.Number, ct);
        var penalties = await Endpoints.RaceQueries.PenaltiesAsync(db, eventId, ct);
        var teams = await db.Teams.Where(t => t.EventId == eventId).Select(t => new TeamRef(t.Id, t.Name)).ToListAsync(ct);
        var bibs = await db.Bibs
            .Where(b => b.EventId == eventId)
            .Select(b => new { b.Id, b.Number, b.TeamId, Team = b.Team!.Name })
            .ToDictionaryAsync(b => b.Number, ct);
        var bibById = bibs.Values.ToDictionary(b => b.Id);
        var runners = await db.Runners
            .Where(r => r.BibId != null && r.Team!.EventId == eventId)
            .Select(r => new { BibId = r.BibId!.Value, Name = r.FirstName + " " + r.LastName, r.EarlyStartSaturdayStage, r.EarlyStartSundayStage })
            .ToDictionaryAsync(r => r.BibId, ct);
        var saved = await db.Results
            .Where(r => r.Stage!.EventId == eventId)
            .Select(r => new { r.BibId, r.TeamId, r.StageId, r.RecordedTime, r.DidNotFinish })
            .ToListAsync(ct);
        // One entry per team per stage: either a runner's time (BibId set) or a "no runner" entry (BibId null).
        var savedEntry = saved.ToDictionary(r => (r.StageId, r.TeamId));

        // Each runner runs one stage per day, so a bib with two results on the same day is probably a typo.
        // Track the stages each bib has (saved or earlier in this sheet) to spot that.
        var stagesById = stages.Values.ToDictionary(s => s.Id);
        var bibStages = saved
            .Where(r => r.BibId is not null)
            .GroupBy(r => r.BibId!.Value)
            .ToDictionary(g => g.Key, g => g.Select(r => stagesById.GetValueOrDefault(r.StageId)).OfType<Stage>().ToHashSet());
        var seen = new Dictionary<(int Stage, int Bib), int>(); // (stage, bib) -> line it first appeared on

        // ---- Pass 1: each row on its own ----
        var rows = new List<CheckedRow>();
        foreach (var line in lines)
        {
            stages.TryGetValue(line.StageNumber ?? 0, out var stage);
            var bib = bibs.GetValueOrDefault(line.BibNumber ?? 0);
            var runner = bib is null ? null : runners.GetValueOrDefault(bib.Id);

            var error = line.Error
                ?? (stage is null ? $"Stage {line.StageNumber} isn't in this event." : null)
                ?? (bib is null ? $"Bib {line.BibNumber} isn't issued to any team." : null)
                ?? (seen.TryGetValue((line.StageNumber!.Value, line.BibNumber!.Value), out var firstLine)
                    ? $"Bib {line.BibNumber} on stage {line.StageNumber} is already on line {firstLine}."
                    : null);

            TimeSpan? current = null;
            TimeSpan? time = line.Time; // null when the runner didn't finish, or no time was taken
            var currentDnf = false;
            var notes = new List<string>();
            var status = ImportStatus.Error;

            if (error is null)
            {
                seen[(stage!.Number, bib!.Number)] = line.Line;
                var dnf = line.DidNotFinish;
                // Timekeepers type the cutoff itself when no time was taken (a slow finisher, an early starter).
                // It counts the same either way, but as "no time" a real time added later (a captain's text) isn't
                // overwritten by importing the sheet again.
                var cutoffTyped = time == stage.Cutoff;
                if (cutoffTyped)
                {
                    time = null;
                }
                var noTime = time is null && !dnf;
                var entry = savedEntry.GetValueOrDefault((stage.Id, bib.TeamId));
                if (entry is { BibId: null })
                {
                    // A real result has come in for a team that was given a "no runner" entry: it replaces that entry.
                    current = entry.RecordedTime;
                    status = ImportStatus.Update;
                    notes.Add("Replaces the team's \"no runner\" entry.");
                }
                else
                {
                    // A different bib's entry for the team is reported in pass 2; here it's treated as new.
                    var same = entry?.BibId == bib.Id ? entry : null;
                    current = same?.RecordedTime;
                    currentDnf = same?.DidNotFinish ?? false;
                    status = same is null ? ImportStatus.New
                        : same.DidNotFinish == dnf && (dnf || same.RecordedTime == time) ? ImportStatus.Unchanged
                        // A blank time never wipes out a time saved since (e.g. one a captain texted in).
                        : noTime && !same.DidNotFinish ? ImportStatus.Unchanged
                        : ImportStatus.Update;
                    if (noTime && same?.RecordedTime is { } kept)
                    {
                        notes.Add($"No time in the sheet: keeps the saved time, {RaceTime.Format(kept)}.");
                    }
                }

                var earlyStage = runner is null ? null : stage.Day == RaceDay.Saturday ? runner.EarlyStartSaturdayStage : runner.EarlyStartSundayStage;
                var early = earlyStage == stage.Number;
                if (runner is null)
                {
                    notes.Add("No runner has this bib yet.");
                }
                else if (earlyStage is { } declared && !early)
                {
                    // Probably a typo in the bib or stage, or the runner moved stage: either way, worth a look.
                    notes.Add($"Declared an early start on stage {declared}, not this one, so this counts as a normal start.");
                }
                if (dnf)
                {
                    notes.Add($"Did not finish: counts as the cutoff {Plus(penalties.DidNotFinish)}, {RaceTime.Format(stage.Cutoff + penalties.DidNotFinish)}.");
                }
                else if (early)
                {
                    notes.Add($"Early starter: counts as the cutoff {Plus(penalties.EarlyStart)}, {RaceTime.Format(stage.Cutoff + penalties.EarlyStart)}.");
                }
                else if (time > stage.Cutoff)
                {
                    notes.Add($"Over the cutoff: counts as {RaceTime.Format(stage.Cutoff)}.");
                }
                else if (noTime && current is null)
                {
                    notes.Add(cutoffTyped
                        ? $"The cutoff, so taken as no time: counts as the cutoff, {RaceTime.Format(stage.Cutoff)}. A real time can be added later."
                        : $"No time: counts as the cutoff, {RaceTime.Format(stage.Cutoff)}. The time can be added later.");
                }

                var others = bibStages.TryGetValue(bib.Id, out var set) ? set : bibStages[bib.Id] = [];
                var sameDay = others.Where(s => s.Day == stage.Day && s.Id != stage.Id).Select(s => s.Number).Order().ToList();
                if (sameDay.Count > 0)
                {
                    notes.Add($"Bib {bib.Number} also has a {stage.Day} result on stage {string.Join(", ", sameDay)}.");
                }
                others.Add(stage);
            }

            var dto = new ImportRowDto(
                line.Line, line.StageText, line.BibText, line.TimeText, line.StageNumber, line.BibNumber, time,
                bib?.Team, runner?.Name, status, current, error, notes, line.DidNotFinish, currentDnf);
            rows.Add(new CheckedRow(dto, stage?.Id, bib?.Id, bib?.TeamId));
        }

        // ---- Pass 2: one runner per team per stage ----
        // A relay team has one runner on each stage, and team totals add up the team's times on each stage, so a
        // second runner from the same team would be counted twice. Usually it's a mistyped bib.

        foreach (var group in rows.Where(r => r.Dto.Status != ImportStatus.Error).GroupBy(r => (r.TeamId!.Value, r.StageId!.Value)).ToList())
        {
            var inSheet = group.ToList();
            var stageNumber = inSheet[0].Dto.StageNumber;
            var team = inSheet[0].Dto.Team;
            string? problem = null;

            if (inSheet.Count > 1)
            {
                // Two bibs from one team in the sheet: which one is wrong isn't knowable, so neither is saved.
                var list = string.Join(", ", inSheet.Select(r => $"bib {r.Dto.BibNumber} (row {r.Dto.Line})"));
                problem = $"{team} has more than one runner on stage {stageNumber}: {list}.";
            }
            else
            {
                var entry = savedEntry.GetValueOrDefault((group.Key.Item2, group.Key.Item1));
                if (entry?.BibId is int otherBib && otherBib != inSheet[0].BibId)
                {
                    problem = $"{team} already has a result on stage {stageNumber} from bib {bibById[otherBib].Number}. " +
                        "If this one is right, remove that result first.";
                }
            }

            if (problem is not null)
            {
                foreach (var row in inSheet)
                {
                    rows[rows.IndexOf(row)] = row with { Dto = row.Dto with { Status = ImportStatus.Error, Error = problem } };
                }
            }
        }

        // ---- Completeness: every team should have a result on every stage in the sheet ----
        var covered = saved
            .Select(r => (r.TeamId, r.StageId))
            .Concat(rows.Where(r => r.Dto.Status != ImportStatus.Error).Select(r => (r.TeamId!.Value, r.StageId!.Value)))
            .ToHashSet();
        var stagesInSheet = rows.Where(r => r.StageId is not null).Select(r => stagesById[r.StageId!.Value]).Distinct();
        var missing = MissingResults(stagesInSheet, teams, covered);

        return new CheckResult(rows, missing);
    }

    public record TeamRef(int Id, string Name);

    /// <summary>"+ 1 second", "+ 2 seconds".</summary>
    static string Plus(TimeSpan penalty) =>
        $"+ {penalty.TotalSeconds:0} second{(penalty == TimeSpan.FromSeconds(1) ? "" : "s")}";

    /// <summary>For each stage, the teams with no result on it, in stage order. Stages where every team has one are left out.</summary>
    public static List<MissingResultsDto> MissingResults(IEnumerable<Stage> stages, IReadOnlyList<TeamRef> teams, IReadOnlySet<(int TeamId, int StageId)> covered) =>
        stages
            .OrderBy(s => s.Number)
            .Select(s => new MissingResultsDto(
                s.Id,
                s.Number,
                s.Name,
                teams.Where(t => !covered.Contains((t.Id, s.Id))).Select(t => t.Name).Order().ToList()))
            .Where(m => m.Teams.Count > 0)
            .ToList();

    public static ImportPreviewDto Preview(CheckResult check) =>
        new(
            check.Rows.Select(r => r.Dto).ToList(),
            check.Rows.Count(r => r.Dto.Status == ImportStatus.New),
            check.Rows.Count(r => r.Dto.Status == ImportStatus.Update),
            check.Rows.Count(r => r.Dto.Status == ImportStatus.Unchanged),
            check.Rows.Count(r => r.Dto.Status == ImportStatus.Error),
            check.Missing);

    /// <summary>
    /// Adds or updates results for rows that passed the checks: one row per (stage, bib), so importing the
    /// same sheet twice changes nothing, and a corrected time replaces the old one instead of duplicating it.
    /// </summary>
    public static async Task<SaveResultsDto> SaveAsync(GreenBeltDbContext db, IReadOnlyList<CheckedRow> rows, CancellationToken ct)
    {
        // An update is the team's existing entry on the stage: a corrected time, or a real result replacing a
        // "no runner" entry (so the bib is set too).
        var updates = rows.Where(r => r.Dto.Status == ImportStatus.Update).ToList();
        var stageIds = updates.Select(r => r.StageId!.Value).Distinct().ToList();
        var teamIds = updates.Select(r => r.TeamId!.Value).Distinct().ToList();
        var existing = await db.Results
            .Where(r => stageIds.Contains(r.StageId) && teamIds.Contains(r.TeamId))
            .ToDictionaryAsync(r => (r.StageId, r.TeamId), ct);

        foreach (var row in updates)
        {
            var result = existing[(row.StageId!.Value, row.TeamId!.Value)];
            result.BibId = row.BibId;
            result.DidNotFinish = row.Dto.DidNotFinish;
            result.RecordedTime = row.Dto.RecordedTime;
        }

        var added = rows.Where(r => r.Dto.Status == ImportStatus.New).ToList();
        db.Results.AddRange(added.Select(r => new Result
        {
            StageId = r.StageId!.Value,
            TeamId = r.TeamId!.Value,
            BibId = r.BibId!.Value,
            DidNotFinish = r.Dto.DidNotFinish,
            RecordedTime = r.Dto.RecordedTime,
        }));

        // One SaveChanges is one database transaction: either every row is saved or none is.
        await db.SaveChangesAsync(ct);
        return new SaveResultsDto(added.Count, updates.Count, rows.Count(r => r.Dto.Status == ImportStatus.Unchanged));
    }
}
