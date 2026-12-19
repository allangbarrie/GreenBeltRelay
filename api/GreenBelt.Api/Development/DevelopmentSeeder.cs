using GreenBelt.Data;
using GreenBelt.Domain;
using GreenBelt.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Development;

/// <summary>
/// Fills an empty development database with a sample event. Every team and runner is invented:
/// real participants' details must never be committed to the repository.
/// Runs only in the Development environment (see Program.cs).
/// </summary>
public static class DevelopmentSeeder
{
    static readonly (string Name, string Cutoff)[] Course =
    [
        ("Hampton Court", "02:18"), ("Staines", "01:41"), ("Boveney Church", "02:01"), ("Little Marlow", "02:20"),
        ("Great Kingshill", "02:32"), ("Chipperfield", "01:31"), ("St Albans", "02:07"), ("Letty Green", "01:55"),
        ("Dobbs Weir", "01:52"), ("High Beach", "01:38"), ("Toot Hill", "01:20"), ("Blackmore", "01:57"),
        ("Thorndon Park", "01:11"), ("Cranham", "01:39"), ("Stone Lodge", "01:43"), ("Lullingstone Park", "02:31"),
        ("Tatsfield", "01:55"), ("Merstham", "01:49"), ("Burford Bridge", "01:32"), ("West Hanger", "01:04"),
        ("Ripley", "01:30"), ("Walton Bridge", "01:20"),
    ];

    static readonly int[] MountainStages = [4, 5, 16, 18];

    /// <summary>
    /// 60 invented teams, as in a full race. The first eight are named (tests and the README refer to them); the rest
    /// are made up from the two lists below, with team categories in turn.
    /// </summary>
    static readonly (string Name, int TeamCategoryId)[] SampleTeams =
    [
        ("Riverside Runners 1", 1), ("Riverside Runners 2", 3), ("Hilltop Harriers", 1), ("Canal Path AC", 2),
        ("Parkland Striders", 4), ("Meadow Milers", 3), ("Woodland Joggers", 5), ("Ridge Racers", 1),
        .. new[] { "Bramblewick", "Thistledown", "Larkhollow", "Copperbeech", "Millbrook", "Willowmere", "Foxcombe",
                   "Ashendale", "Stonecrop", "Fernleigh", "Kestrel Vale", "Oakhollow", "Marshmoor" }
            .SelectMany(place => new[] { "Runners", "Harriers", "Striders", "AC" }.Select(kind => $"{place} {kind}"))
            .Select((name, i) => (name, i % 5 + 1)),
    ];

    public static int TeamCount => SampleTeams.Length;

    /// <summary>Each team gets a block of 15 race numbers, more than its 11 runners need, so there are spares.</summary>
    const int BibsPerTeam = 15;
    const int RunnersPerTeam = 11;

    /// <summary>
    /// Runner categories (1-10: Senior Men, Senior Women, V35 Men ... V65 Women) that fit a team category's rules, so
    /// the sample teams show no warnings. A random mix has about half women, which covers Mixed's two.
    /// </summary>
    static int[] CategoriesFitting(int teamCategoryId) => teamCategoryId switch
    {
        2 => [2, 4, 6, 8, 10],        // Women
        4 => [3, 4, 5, 6, 7, 8, 9, 10], // Veterans: V35 or older
        5 => [7, 8, 9, 10],            // Super Vets: V55 or older
        _ => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10],
    };

    /// <summary>
    /// Team 1 has 1-14 (there's no number 0), team 2 has 15-29, team 3 has 30-44, and so on: team n ends at 15n - 1.
    /// </summary>
    public static IEnumerable<int> BibNumbersForTeam(int teamNumber) =>
        Enumerable.Range(teamNumber * BibsPerTeam - BibsPerTeam, BibsPerTeam).Where(n => n > 0);

    static readonly string[] FirstNames = ["Alex", "Sam", "Jo", "Chris", "Pat", "Robin", "Jamie", "Morgan", "Taylor", "Casey", "Jordan", "Riley", "Ash", "Drew", "Charlie"];
    static readonly string[] LastNames = ["Smith", "Jones", "Taylor", "Brown", "Wilson", "Evans", "Thomas", "Roberts", "Walker", "Wright", "Green", "Hall", "Wood", "Clarke", "Hughes"];

    /// <summary>
    /// Development-only sign-ins. Safe to publish because they exist only in local development databases;
    /// production accounts are created by an administrator (phase 6 covers creating the first one).
    /// </summary>
    public const string DevPassword = "GreenBelt-Dev1";
    public const string AdminEmail = "admin@example.com";
    public const string CaptainEmail = "captain@example.com";
    public const string OtherCaptainEmail = "captain2@example.com";

    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var db = services.GetRequiredService<GreenBeltDbContext>();
        var userManager = services.GetRequiredService<UserManager<AppUser>>();

        await SeedEventAsync(db, ct);
        await SeedRecordsAsync(db, ct);
        await EnsureUserAsync(userManager, AdminEmail, Roles.Administrator);
        var captain = await EnsureUserAsync(userManager, CaptainEmail, Roles.Captain);
        var otherCaptain = await EnsureUserAsync(userManager, OtherCaptainEmail, Roles.Captain);

        // captain@example.com runs both Riverside teams; captain2@example.com runs Hilltop Harriers.
        await db.Teams.Where(t => t.Name.StartsWith("Riverside Runners") && t.CaptainUserId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.CaptainUserId, captain.Id), ct);
        await db.Teams.Where(t => t.Name == "Hilltop Harriers" && t.CaptainUserId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.CaptainUserId, otherCaptain.Id), ct);
    }

    static async Task<AppUser> EnsureUserAsync(UserManager<AppUser> userManager, string email, string role)
    {
        if (await userManager.FindByEmailAsync(email) is { } existing)
        {
            return existing;
        }

        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await userManager.CreateAsync(user, DevPassword);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Couldn't create {email}: {string.Join(" ", result.Errors.Select(e => e.Description))}");
        }

        await userManager.AddToRoleAsync(user, role);
        return user;
    }

    static async Task SeedEventAsync(GreenBeltDbContext db, CancellationToken ct)
    {
        if (await db.Events.AnyAsync(ct))
        {
            return; // already seeded
        }

        var random = new Random(2027); // fixed seed: the same sample data every time

        var ev = new Event { Name = "Green Belt Relay 2027 (sample)", Year = 2027, StartDate = new DateOnly(2027, 5, 15) };
        ev.Stages = Course
            .Select((s, i) => new Stage
            {
                Number = i + 1,
                Name = s.Name,
                Day = RaceTime.DayForStage(i + 1),
                Cutoff = TimeSpan.Parse(s.Cutoff),
                IsMountainStage = MountainStages.Contains(i + 1),
            })
            .ToList();
        db.Events.Add(ev);
        await db.SaveChangesAsync(ct); // gives ev.Id, needed by each bib

        for (var t = 0; t < SampleTeams.Length; t++)
        {
            var team = new Team { EventId = ev.Id, Name = SampleTeams[t].Name, TeamCategoryId = SampleTeams[t].TeamCategoryId };
            var fitting = CategoriesFitting(team.TeamCategoryId);
            foreach (var number in BibNumbersForTeam(t + 1))
            {
                var bib = new Bib { EventId = ev.Id, Number = number };
                team.Bibs.Add(bib);
                if (team.Runners.Count == RunnersPerTeam)
                {
                    continue; // a spare number, with no runner yet
                }

                team.Runners.Add(new Runner
                {
                    FirstName = FirstNames[random.Next(FirstNames.Length)],
                    LastName = LastNames[random.Next(LastNames.Length)],
                    CategoryId = fitting[random.Next(fitting.Length)],
                    Bib = bib,
                    // A few runners start early, as slower runners may do, on the stages they run: the team's
                    // nth runner runs stage n on Saturday and stage n + 11 on Sunday.
                    EarlyStartSaturdayStage = random.Next(12) == 0 ? team.Runners.Count + 1 : null,
                    EarlyStartSundayStage = random.Next(12) == 0 ? team.Runners.Count + 12 : null,
                });
            }

            db.Teams.Add(team);
        }

        await db.SaveChangesAsync(ct);

        // Results for the first five stages (4 and 5 are mountain stages): each team's nth number runs stage n.
        // Times range from fast to a little over the cutoff, so the cutoff rule shows up in the data.
        // The last team has no stage 5 result yet, to show how the standings treat a team that's behind.
        var bibs = await db.Bibs.Where(b => b.EventId == ev.Id).ToListAsync(ct);
        var lastTeamId = bibs.Max(b => b.TeamId);
        foreach (var stage in ev.Stages.Where(s => s.Number <= 5))
        {
            foreach (var teamBibs in bibs.GroupBy(b => b.TeamId))
            {
                if (stage.Number == 5 && teamBibs.Key == lastTeamId)
                {
                    continue;
                }

                var bib = teamBibs.OrderBy(b => b.Number).ElementAt(stage.Number - 1);
                var fraction = 0.55 + random.NextDouble() * 0.5; // 55%-105% of the cutoff
                db.Results.Add(new Result
                {
                    StageId = stage.Id,
                    TeamId = bib.TeamId,
                    BibId = bib.Id,
                    RecordedTime = TimeSpan.FromSeconds(Math.Round(stage.Cutoff.TotalSeconds * fraction)),
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Invented course records for every stage and category, set so that some of the sample results beat them
    /// and the record check has something to show.
    /// </summary>
    static async Task SeedRecordsAsync(GreenBeltDbContext db, CancellationToken ct)
    {
        if (await db.StageRecords.AnyAsync(ct))
        {
            return;
        }

        // Fraction of the stage cutoff for categories 1-10 (Senior Men ... V65 Women).
        double[] pace = [0.60, 0.66, 0.62, 0.68, 0.65, 0.72, 0.70, 0.78, 0.76, 0.85];
        var random = new Random(1987);
        for (var stage = 1; stage <= Course.Length; stage++)
        {
            var cutoff = TimeSpan.Parse(Course[stage - 1].Cutoff);
            for (var category = 1; category <= pace.Length; category++)
            {
                db.StageRecords.Add(new StageRecord
                {
                    StageNumber = stage,
                    CategoryId = category,
                    Time = TimeSpan.FromSeconds(Math.Round(cutoff.TotalSeconds * pace[category - 1] * (0.97 + random.NextDouble() * 0.06))),
                    Holder = $"{FirstNames[random.Next(FirstNames.Length)]} {LastNames[random.Next(LastNames.Length)]}",
                    Year = random.Next(2005, 2027),
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
