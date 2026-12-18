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
    public record CheckedRow(ImportRowDto Dto, int? StageId, int? BibId);

    public static async Task<List<CheckedRow>> CheckAsync(GreenBeltDbContext db, int eventId, IReadOnlyList<ResultLine> lines, CancellationToken ct)
    {
        // Four queries load everything the checks need, however many rows there are.
        var stages = await db.Stages.AsNoTracking().Where(s => s.EventId == eventId).ToDictionaryAsync(s => s.Number, ct);
        var bibs = await db.Bibs
            .Where(b => b.EventId == eventId)
            .Select(b => new { b.Id, b.Number, Team = b.Team!.Name })
            .ToDictionaryAsync(b => b.Number, ct);
        var runners = await db.Runners
            .Where(r => r.BibId != null && r.Team!.EventId == eventId)
            .Select(r => new { BibId = r.BibId!.Value, Name = r.FirstName + " " + r.LastName, r.EarlyStartSaturday, r.EarlyStartSunday })
            .ToDictionaryAsync(r => r.BibId, ct);
        var saved = await db.Results
            .Where(r => r.Stage!.EventId == eventId)
            .Select(r => new { r.BibId, r.StageId, r.RecordedTime })
            .ToListAsync(ct);
        var savedTime = saved.ToDictionary(r => (r.StageId, r.BibId), r => r.RecordedTime);

        // Each runner runs one stage per day, so a bib with two results on the same day is probably a typo.
        // Track the stages each bib has (saved or earlier in this sheet) to spot that.
        var stagesById = stages.Values.ToDictionary(s => s.Id);
        var bibStages = saved
            .GroupBy(r => r.BibId)
            .ToDictionary(g => g.Key, g => g.Select(r => stagesById.GetValueOrDefault(r.StageId)).OfType<Stage>().ToHashSet());
        var seen = new Dictionary<(int Stage, int Bib), int>(); // (stage, bib) -> line it first appeared on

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
            var notes = new List<string>();
            var status = ImportStatus.Error;

            if (error is null)
            {
                seen[(stage!.Number, bib!.Number)] = line.Line;
                var time = line.Time!.Value;
                current = savedTime.TryGetValue((stage.Id, bib.Id), out var t) ? t : null;
                status = current is null ? ImportStatus.New : current == time ? ImportStatus.Unchanged : ImportStatus.Update;

                var early = runner is not null && (stage.Day == RaceDay.Saturday ? runner.EarlyStartSaturday : runner.EarlyStartSunday);
                if (runner is null)
                {
                    notes.Add("No runner has this bib yet.");
                }
                if (early)
                {
                    notes.Add($"Early starter: counts as {RaceTime.Format(RaceTime.CountedTime(time, stage.Cutoff, true))}.");
                }
                else if (time > stage.Cutoff)
                {
                    notes.Add($"Over the cutoff: counts as {RaceTime.Format(stage.Cutoff)}.");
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
                line.Line,
                line.StageText,
                line.BibText,
                line.TimeText,
                line.StageNumber,
                line.BibNumber,
                line.Time,
                bib?.Team,
                runner?.Name,
                status,
                current,
                error,
                notes);
            rows.Add(new CheckedRow(dto, stage?.Id, bib?.Id));
        }

        return rows;
    }

    public static ImportPreviewDto Preview(IReadOnlyList<CheckedRow> rows) =>
        new(
            rows.Select(r => r.Dto).ToList(),
            rows.Count(r => r.Dto.Status == ImportStatus.New),
            rows.Count(r => r.Dto.Status == ImportStatus.Update),
            rows.Count(r => r.Dto.Status == ImportStatus.Unchanged),
            rows.Count(r => r.Dto.Status == ImportStatus.Error));

    /// <summary>
    /// Adds or updates results for rows that passed the checks: one row per (stage, bib), so importing the
    /// same sheet twice changes nothing, and a corrected time replaces the old one instead of duplicating it.
    /// </summary>
    public static async Task<SaveResultsDto> SaveAsync(GreenBeltDbContext db, IReadOnlyList<CheckedRow> rows, CancellationToken ct)
    {
        var updates = rows.Where(r => r.Dto.Status == ImportStatus.Update).ToList();
        var stageIds = updates.Select(r => r.StageId!.Value).Distinct().ToList();
        var bibIds = updates.Select(r => r.BibId!.Value).Distinct().ToList();
        var existing = await db.Results
            .Where(r => stageIds.Contains(r.StageId) && bibIds.Contains(r.BibId))
            .ToDictionaryAsync(r => (r.StageId, r.BibId), ct);

        foreach (var row in updates)
        {
            existing[(row.StageId!.Value, row.BibId!.Value)].RecordedTime = row.Dto.RecordedTime!.Value;
        }

        var added = rows.Where(r => r.Dto.Status == ImportStatus.New).ToList();
        db.Results.AddRange(added.Select(r => new Result
        {
            StageId = r.StageId!.Value,
            BibId = r.BibId!.Value,
            RecordedTime = r.Dto.RecordedTime!.Value,
        }));

        // One SaveChanges is one database transaction: either every row is saved or none is.
        await db.SaveChangesAsync(ct);
        return new SaveResultsDto(added.Count, updates.Count, rows.Count(r => r.Dto.Status == ImportStatus.Unchanged));
    }
}
