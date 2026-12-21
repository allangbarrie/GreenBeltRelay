using GreenBelt.Domain.Entities;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Data;

public class GreenBeltDbContext(DbContextOptions<GreenBeltDbContext> options)
    : IdentityDbContext<AppUser>(options), IDataProtectionKeyContext
{
    /// <summary>
    /// The keys that protect sign-in cookies, password links and the emailed codes (ASP.NET Core "data protection").
    /// Kept here rather than on the server's disk, so they survive a container being replaced. See Auth/AuthSetup.cs.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<Event> Events => Set<Event>();
    public DbSet<Stage> Stages => Set<Stage>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<TeamCategory> TeamCategories => Set<TeamCategory>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Bib> Bibs => Set<Bib>();
    public DbSet<Runner> Runners => Set<Runner>();
    public DbSet<Result> Results => Set<Result>();
    public DbSet<ResultCorrection> ResultCorrections => Set<ResultCorrection>();
    public DbSet<StageRecord> StageRecords => Set<StageRecord>();
    public DbSet<UsageDay> UsageDays => Set<UsageDay>();
    public DbSet<PageViewCount> PageViewCounts => Set<PageViewCount>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder); // Identity tables

        // The two roles exist in every database, created by the migration. Fixed ids and concurrency
        // stamps keep EF from thinking the data changed every time a new migration is generated.
        builder.Entity<IdentityRole>().HasData(
            new IdentityRole { Id = "8b1e2c55-0b5f-4a43-9a4e-0d6c2f4d3a01", Name = GreenBelt.Data.Roles.Administrator, NormalizedName = GreenBelt.Data.Roles.Administrator.ToUpperInvariant(), ConcurrencyStamp = "a3f6c1de-6a0e-4f0b-8f43-1c2b3d4e5f01" },
            new IdentityRole { Id = "8b1e2c55-0b5f-4a43-9a4e-0d6c2f4d3a02", Name = GreenBelt.Data.Roles.Captain, NormalizedName = GreenBelt.Data.Roles.Captain.ToUpperInvariant(), ConcurrencyStamp = "a3f6c1de-6a0e-4f0b-8f43-1c2b3d4e5f02" });

        // SQL Server refuses two cascade-delete paths to the same table, so deleting an event
        // cascades along one path only (Event -> Team -> Bib/Runner, Event -> Stage -> Result)
        // and the other relationships are Restrict: the API checks and reports those cases instead.

        builder.Entity<Event>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.ResultsSheetUrl).HasMaxLength(500);
            e.Ignore(x => x.Penalties);
            e.HasIndex(x => x.Year).IsUnique();
        });

        builder.Entity<Stage>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Day).HasConversion<string>().HasMaxLength(10); // stored as "Saturday"/"Sunday", readable in SQL
            e.HasIndex(x => new { x.EventId, x.Number }).IsUnique();
            e.HasOne(x => x.Event).WithMany(x => x.Stages).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Category>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(50);
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Sex).HasConversion<string>().HasMaxLength(10);
            e.HasData(
                new Category { Id = 1, Name = "Senior Men", Sex = Sex.Male },
                new Category { Id = 2, Name = "Senior Women", Sex = Sex.Female },
                new Category { Id = 3, Name = "V35 Men", Sex = Sex.Male, MinimumAge = 35 },
                new Category { Id = 4, Name = "V35 Women", Sex = Sex.Female, MinimumAge = 35 },
                new Category { Id = 5, Name = "V45 Men", Sex = Sex.Male, MinimumAge = 45 },
                new Category { Id = 6, Name = "V45 Women", Sex = Sex.Female, MinimumAge = 45 },
                new Category { Id = 7, Name = "V55 Men", Sex = Sex.Male, MinimumAge = 55 },
                new Category { Id = 8, Name = "V55 Women", Sex = Sex.Female, MinimumAge = 55 },
                new Category { Id = 9, Name = "V65 Men", Sex = Sex.Male, MinimumAge = 65 },
                new Category { Id = 10, Name = "V65 Women", Sex = Sex.Female, MinimumAge = 65 });
        });

        builder.Entity<TeamCategory>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(50);
            e.HasIndex(x => x.Name).IsUnique();
            e.HasData(
                new TeamCategory { Id = 1, Name = "Open" },                            // any sex, any age
                new TeamCategory { Id = 2, Name = "Women", WomenOnly = true },         // women only, any age
                new TeamCategory { Id = 3, Name = "Mixed", MinimumWomen = 2 },         // any age, at least 2 women
                new TeamCategory { Id = 4, Name = "Veterans", MinimumAge = 35 },       // any sex, all in a V category
                new TeamCategory { Id = 5, Name = "Super Vets", MinimumAge = 55 });    // any sex, all V55 or older
        });

        builder.Entity<Team>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(60);
            e.HasIndex(x => new { x.EventId, x.Name }).IsUnique();
            e.Property(x => x.EligibilityDecision).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.EligibilityNote).HasMaxLength(200);
            e.HasOne(x => x.Event).WithMany(x => x.Teams).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.TeamCategory).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CaptainUserId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Bib>(e =>
        {
            e.HasIndex(x => new { x.EventId, x.Number }).IsUnique();
            e.HasOne(x => x.Team).WithMany(x => x.Bibs).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Event>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Runner>(e =>
        {
            e.Property(x => x.FirstName).HasMaxLength(50);
            e.Property(x => x.LastName).HasMaxLength(50);
            e.HasOne(x => x.Team).WithMany(x => x.Runners).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Category).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Bib).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.BibId).IsUnique(); // one runner per bib (nulls allowed)
        });

        builder.Entity<Result>(e =>
        {
            // One entry per team per stage, enforced by the database: imports update rather than duplicate, and a
            // team can't end up with two runners counted on one stage even if two requests race.
            e.HasIndex(x => new { x.StageId, x.TeamId }).IsUnique();
            e.Ignore(x => x.IsNoRunner);
            e.HasOne(x => x.Stage).WithMany().OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Team).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Bib).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ResultCorrection>(e =>
        {
            // At most one correction per team per stage waiting for approval. A filtered unique index: approved and
            // rejected ones are kept as history, as many as there are.
            e.HasIndex(x => new { x.StageId, x.TeamId }).IsUnique().HasFilter("[Status] = 'Pending'");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Note).HasMaxLength(500);
            e.Property(x => x.ReviewNote).HasMaxLength(500);
            e.Property(x => x.RequestedBy).HasMaxLength(256);
            e.Property(x => x.ReviewedBy).HasMaxLength(256);
            // Same delete paths as Result: deleting a stage (or event) removes its corrections.
            e.HasOne(x => x.Stage).WithMany().OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Team).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Bib).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<StageRecord>(e =>
        {
            e.HasIndex(x => new { x.StageNumber, x.CategoryId }).IsUnique();
            e.Property(x => x.Holder).HasMaxLength(100);
            e.HasOne(x => x.Category).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        // Spectator counts: one row per day, and one per page per day. Totals only (see Usage/UsageTracker.cs).
        builder.Entity<UsageDay>(e => e.HasKey(x => x.Date));
        builder.Entity<PageViewCount>(e =>
        {
            e.HasKey(x => new { x.Date, x.Path });
            e.Property(x => x.Path).HasMaxLength(100);
        });
    }
}
