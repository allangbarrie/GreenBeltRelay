using GreenBelt.Api.Usage;
using GreenBelt.Data;
using Microsoft.AspNetCore.SignalR;

namespace GreenBelt.Api.Live;

/// <summary>
/// Sent to every open page when results change.
/// StageIds lists the stages affected; empty means "could be any stage" (for example, a runner's category changed).
/// </summary>
public record ResultsChangedMessage(int EventId, IReadOnlyList<int> StageIds);

/// <summary>The messages the server can send to browsers. A typed interface instead of method-name strings.</summary>
public interface IResultsClient
{
    Task ResultsChanged(ResultsChangedMessage message);
}

/// <summary>
/// SignalR hub at /hubs/results. Each browser keeps one connection open: WebSockets where possible, falling back to
/// Server-Sent Events or long polling. The server pushes a short "results changed" message down it.
///
/// The message says *what* changed, not the new data: each page then refetches what it shows through the normal
/// API. The API stays the single source of truth, and the message is the same whatever page is open.
/// Browsers only listen, so the hub has no methods for them to call.
///
/// Each connection from anyone but an administrator is someone watching, for the usage counts (Usage/UsageTracker.cs).
/// </summary>
public class ResultsHub(UsageTracker usage) : Hub<IResultsClient>
{
    const string CountedKey = "usage:counted";

    public override Task OnConnectedAsync()
    {
        if (Context.User?.IsInRole(Roles.Administrator) != true)
        {
            usage.StartedWatching();
            Context.Items[CountedKey] = true; // so the disconnect is only counted for connections that were
        }
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.Items.ContainsKey(CountedKey))
        {
            usage.StoppedWatching();
        }
        return base.OnDisconnectedAsync(exception);
    }
}

/// <summary>Lets endpoints announce changes without knowing about SignalR.</summary>
public class ResultsNotifier(IHubContext<ResultsHub, IResultsClient> hub, ILogger<ResultsNotifier> logger)
{
    public async Task ResultsChangedAsync(int eventId, IEnumerable<int>? stageIds = null)
    {
        try
        {
            await hub.Clients.All.ResultsChanged(new ResultsChangedMessage(eventId, stageIds?.Distinct().ToList() ?? []));
        }
        catch (Exception e)
        {
            // The change is already saved; a failed broadcast only means pages refresh a little later.
            logger.LogWarning(e, "Couldn't broadcast a results change for event {EventId}", eventId);
        }
    }
}
