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
/// </summary>
public class ResultsHub : Hub<IResultsClient>;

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
