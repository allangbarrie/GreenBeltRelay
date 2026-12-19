using System.Net.Mail;
using GreenBelt.Api.Contracts;
using GreenBelt.Data;
using GreenBelt.Domain;
using GreenBelt.Domain.Entities;
using GreenBelt.Domain.Import;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Import;

/// <summary>
/// Adds teams, their race numbers and their captains from a list (see <see cref="TeamList"/>). Like the results
/// import, the admin previews first: every row is checked and nothing is saved until they confirm. Saving checks
/// the list again from scratch, so what's saved can't differ from a fresh preview.
/// </summary>
public class TeamImporter(GreenBeltDbContext db, UserManager<AppUser> users)
{
    /// <summary>More than any race needs; stops a wrong file creating thousands of teams.</summary>
    public const int MaxRows = 300;

    const int MaxNameLength = 60;

    /// <summary>A checked row, with what saving it would need.</summary>
    record Checked(TeamImportRowDto Row, TeamCategory? Category, IReadOnlyList<int> Bibs, string? Email);

    public async Task<TeamImportPreviewDto> PreviewAsync(int eventId, string text, CancellationToken ct)
    {
        var rows = await CheckAsync(eventId, TeamList.Parse(text), ct);
        return Summarise(rows.Select(r => r.Row).ToList());
    }

    public async Task<TeamImportResultDto> SaveAsync(int eventId, string text, CancellationToken ct)
    {
        // With retries on (in Azure), a transaction has to run inside the execution strategy, so the whole thing can
        // be retried as a unit after a dropped connection.
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear(); // a retry starts clean
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var rows = await CheckAsync(eventId, TeamList.Parse(text), ct);

            var captainsCreated = 0;
            var captainIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows.Where(r => r.Row.Status == TeamImportStatus.New))
            {
                string? captainId = null;
                if (row.Email is { } email)
                {
                    if (!captainIds.TryGetValue(email, out captainId))
                    {
                        var user = await users.FindByEmailAsync(email);
                        if (user is null)
                        {
                            // No password: the captain chooses one through the invite, sent separately.
                            // EmailConfirmed: Identity only sends password links to confirmed addresses.
                            user = new AppUser { UserName = email, Email = email, EmailConfirmed = true };
                            Check(await users.CreateAsync(user));
                            Check(await users.AddToRoleAsync(user, Roles.Captain));
                            captainsCreated++;
                        }

                        captainId = captainIds[email] = user.Id;
                    }
                }

                db.Teams.Add(new Team
                {
                    EventId = eventId,
                    Name = row.Row.Team,
                    TeamCategoryId = row.Category!.Id,
                    CaptainUserId = captainId,
                    Bibs = row.Bibs.Select(n => new Bib { EventId = eventId, Number = n }).ToList(),
                });
            }

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            var summary = Summarise(rows.Select(r => r.Row).ToList());
            return new TeamImportResultDto(summary.New, captainsCreated, summary.Skipped, summary.Errors);
        });
    }

    async Task<List<Checked>> CheckAsync(int eventId, List<TeamList.Row> list, CancellationToken ct)
    {
        var categories = await db.TeamCategories.AsNoTracking().ToListAsync(ct);
        var existingTeams = (await db.Teams.Where(t => t.EventId == eventId).Select(t => t.Name).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var usedBibs = await db.Bibs.Where(b => b.EventId == eventId).Select(b => b.Number).ToListAsync(ct);
        var emails = list.Select(r => r.CaptainEmail).Where(e => e.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var normalised = emails.Select(e => e.ToUpperInvariant()).ToList();
        var existingAccounts = (await db.Users.Where(u => normalised.Contains(u.NormalizedEmail!)).Select(u => u.NormalizedEmail!).ToListAsync(ct))
            .ToHashSet();

        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); // team name -> first line
        var checkedRows = new List<(TeamList.Row Row, TeamCategory? Category, string? Error, bool Skip, List<string> Notes)>();
        foreach (var row in list)
        {
            var notes = new List<string>();
            var category = categories.FirstOrDefault(c => c.Name.Equals(row.Category, StringComparison.OrdinalIgnoreCase));
            string? error =
                row.Team.Length == 0 ? "No team name."
                : row.Team.Length > MaxNameLength ? $"The team name is longer than {MaxNameLength} characters."
                : row.Category.Length == 0 ? "No category."
                : category is null ? $"Unknown category \"{row.Category}\". Use one of: {string.Join(", ", categories.OrderBy(c => c.Id).Select(c => c.Name))}."
                : row.CaptainEmail.Length > 0 && !IsEmail(row.CaptainEmail) ? $"\"{row.CaptainEmail}\" isn't an email address."
                : seen.TryGetValue(row.Team, out var first) ? $"{row.Team} is also on row {first}."
                : null;
            seen.TryAdd(row.Team, row.Line);

            var skip = error is null && existingTeams.Contains(row.Team);
            if (skip)
            {
                notes.Add("Already in this event, so it's left as it is.");
            }
            else if (error is null)
            {
                notes.Add(row.CaptainEmail.Length == 0 ? "No captain yet: one can be assigned later."
                    : existingAccounts.Contains(row.CaptainEmail.ToUpperInvariant()) ? "The captain already has an account."
                    : "Creates a captain account. Send the invite from Accounts when you're ready.");
            }

            checkedRows.Add((row, category, error, skip, notes));
        }

        // Race numbers for the new teams, in list order, from the lowest free blocks.
        var newCount = checkedRows.Count(r => r.Error is null && !r.Skip);
        var blocks = new Queue<IReadOnlyList<int>>(BibBlocks.NextFree(usedBibs, newCount));

        return checkedRows.Select(r =>
        {
            var status = r.Error is not null ? TeamImportStatus.Error : r.Skip ? TeamImportStatus.Skipped : TeamImportStatus.New;
            IReadOnlyList<int> bibs = status == TeamImportStatus.New ? blocks.Dequeue() : [];
            var email = r.Row.CaptainEmail.Length > 0 ? r.Row.CaptainEmail : null;
            var newCaptain = status == TeamImportStatus.New && email is not null && !existingAccounts.Contains(email.ToUpperInvariant());
            return new Checked(
                new TeamImportRowDto(
                    r.Row.Line,
                    r.Row.Team,
                    r.Category?.Name ?? r.Row.Category,
                    r.Row.CaptainEmail,
                    status,
                    bibs.Count > 0 ? bibs[0] : null,
                    bibs.Count > 0 ? bibs[^1] : null,
                    newCaptain,
                    r.Error,
                    r.Notes),
                r.Category,
                bibs,
                email);
        }).ToList();
    }

    static TeamImportPreviewDto Summarise(List<TeamImportRowDto> rows) =>
        new(
            rows,
            rows.Count(r => r.Status == TeamImportStatus.New),
            rows.Count(r => r.Status == TeamImportStatus.Skipped),
            rows.Count(r => r.Status == TeamImportStatus.Error),
            rows.Where(r => r.NewCaptain).Select(r => r.CaptainEmail.ToUpperInvariant()).Distinct().Count());

    static bool IsEmail(string text) =>
        text.Length <= 256 && MailAddress.TryCreate(text, out var address) && address.Address == text && text.Contains('.');

    static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
