using System.Security.Cryptography;
using System.Text;
using GreenBelt.Data;
using GreenBelt.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Usage;

/// <summary>
/// Counts spectators and captains on the results, privacy and captains' pages (not administrators), without cookies and without storing anything about who they are.
///
/// <list type="bullet">
/// <item><b>Watching now</b>: pages connected to live results (the SignalR hub) by anyone but an administrator. A browser
/// tab is one; the count goes down when it's closed.</item>
/// <item><b>Visitors</b>: telling one visitor from another needs something that stays the same across their visits.
/// Instead of a cookie, the browser's network address and description (user agent) are mixed with a random value
/// and scrambled (SHA-256). The scrambled value can't be turned back into the address, and the random value is
/// replaced every day, so the same visitor can't be linked from one day to the next. The scrambled values are kept
/// in memory only, and dropped at midnight; only the day's count is saved. It's an estimate: people sharing a
/// network and browser count once, and a phone moving from Wi-Fi to mobile data counts twice.</item>
/// <item><b>Page views</b>: public pages opened, per page.</item>
/// </list>
///
/// Counting happens in memory and <see cref="UsageFlusher"/> adds it to the database once a minute, so a busy
/// race day doesn't mean a database write for every page view. A restart loses at most that minute, and a visitor
/// seen before a restart is counted again after it.
/// </summary>
public sealed class UsageTracker(TimeProvider clock)
{
    static readonly TimeZoneInfo UkTime = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

    readonly Lock _lock = new();
    readonly SemaphoreSlim _saving = new(1, 1);

    // Today's state. Replaced when the day changes (see Today()).
    DateOnly _day;
    byte[] _salt = [];
    HashSet<string> _visitors = [];
    int _watching;

    // Counted but not yet saved, by day: a minute's worth can span midnight.
    Dictionary<DateOnly, Pending> _pending = [];

    sealed class Pending
    {
        public int Visitors;
        public int PageViews;
        public int PeakWatching;
        public Dictionary<string, int> Pages { get; } = [];
    }

    /// <summary>Pages open with live results right now, by anyone but an administrator.</summary>
    public int Watching
    {
        get { lock (_lock) return _watching; }
    }

    /// <summary>The date in the UK, where the race is: a day runs from midnight to midnight there.</summary>
    public DateOnly Date() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), UkTime).DateTime);

    /// <summary>A spectator opened a public page.</summary>
    /// <param name="visitor">The network address and user agent: only ever scrambled, never stored.</param>
    public void PageViewed(string path, string visitor)
    {
        lock (_lock)
        {
            var pending = Today();
            pending.PageViews++;
            pending.Pages[path] = pending.Pages.GetValueOrDefault(path) + 1;
            if (_visitors.Add(Scramble(visitor)))
            {
                pending.Visitors++;
            }
        }
    }

    /// <summary>A spectator's page connected to live results.</summary>
    public void StartedWatching()
    {
        lock (_lock)
        {
            var pending = Today();
            _watching++;
            pending.PeakWatching = Math.Max(pending.PeakWatching, _watching);
        }
    }

    /// <summary>That page closed, or lost its connection.</summary>
    public void StoppedWatching()
    {
        lock (_lock)
        {
            _watching = Math.Max(0, _watching - 1);
        }
    }

    /// <summary>Adds what's been counted since last time to the database. Safe to call at any time.</summary>
    public async Task SaveAsync(GreenBeltDbContext db, CancellationToken ct)
    {
        await _saving.WaitAsync(ct);
        try
        {
            Dictionary<DateOnly, Pending> toSave;
            lock (_lock)
            {
                Today(); // so a quiet day still gets its row, with the peak of those watching since midnight
                (toSave, _pending) = (_pending, []);
            }

            try
            {
                await AddToDatabaseAsync(db, toSave, ct);
            }
            catch
            {
                // Not saved: put the counts back so the next attempt includes them.
                lock (_lock)
                {
                    foreach (var (day, counts) in toSave)
                    {
                        Merge(PendingFor(day), counts);
                    }
                }
                throw;
            }
        }
        finally
        {
            _saving.Release();
        }
    }

    static async Task AddToDatabaseAsync(GreenBeltDbContext db, Dictionary<DateOnly, Pending> counts, CancellationToken ct)
    {
        if (counts.Count == 0)
        {
            return;
        }

        var days = counts.Keys.ToList();
        var savedDays = await db.UsageDays.Where(d => days.Contains(d.Date)).ToDictionaryAsync(d => d.Date, ct);
        var savedPages = await db.PageViewCounts.Where(p => days.Contains(p.Date)).ToDictionaryAsync(p => (p.Date, p.Path), ct);

        foreach (var (date, add) in counts)
        {
            if (!savedDays.TryGetValue(date, out var day))
            {
                db.UsageDays.Add(day = new UsageDay { Date = date });
            }
            day.Visitors += add.Visitors;
            day.PageViews += add.PageViews;
            day.PeakWatching = Math.Max(day.PeakWatching, add.PeakWatching);

            foreach (var (path, views) in add.Pages)
            {
                if (!savedPages.TryGetValue((date, path), out var page))
                {
                    db.PageViewCounts.Add(page = new PageViewCount { Date = date, Path = path });
                }
                page.Views += views;
            }
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Today's pending counts, starting a new day (new random value, no visitors yet) when the date has changed.</summary>
    Pending Today()
    {
        var today = Date();
        if (today != _day)
        {
            _day = today;
            _salt = RandomNumberGenerator.GetBytes(32);
            _visitors = [];
        }

        var pending = PendingFor(today);
        pending.PeakWatching = Math.Max(pending.PeakWatching, _watching); // those still watching count on the new day too
        return pending;
    }

    Pending PendingFor(DateOnly day) => _pending.TryGetValue(day, out var p) ? p : _pending[day] = new Pending();

    static void Merge(Pending into, Pending from)
    {
        into.Visitors += from.Visitors;
        into.PageViews += from.PageViews;
        into.PeakWatching = Math.Max(into.PeakWatching, from.PeakWatching);
        foreach (var (path, views) in from.Pages)
        {
            into.Pages[path] = into.Pages.GetValueOrDefault(path) + views;
        }
    }

    string Scramble(string visitor) => Convert.ToHexString(SHA256.HashData([.. _salt, .. Encoding.UTF8.GetBytes(visitor)]));
}

/// <summary>Saves the counts once a minute, and once more when the app shuts down.</summary>
public sealed class UsageFlusher(UsageTracker tracker, IServiceScopeFactory scopes, ILogger<UsageFlusher> logger) : BackgroundService
{
    static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    readonly Lock _stopLock = new();
    Task? _stopping;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await SaveAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutting down.
        }
    }

    // The app can be asked to stop twice at once: in the tests, by both app.Run() and WebApplicationFactory. Whichever
    // finishes first disposes the services the other would save with, so both share one stop and one final save.
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        lock (_stopLock)
        {
            return _stopping ??= StopOnceAsync(cancellationToken);
        }
    }

    async Task StopOnceAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await SaveAsync(cancellationToken); // the last minute's counts
    }

    async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await tracker.SaveAsync(scope.ServiceProvider.GetRequiredService<GreenBeltDbContext>(), ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Counts aren't worth failing over: they stay in memory and the next save tries again.
            logger.LogWarning(e, "Couldn't save usage counts; will try again");
        }
    }
}
