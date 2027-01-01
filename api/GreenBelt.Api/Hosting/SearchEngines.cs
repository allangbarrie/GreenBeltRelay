namespace GreenBelt.Api.Hosting;

/// <summary>
/// Asks search engines not to list the site while <c>App:HideFromSearchEngines</c> is true, such as when it holds a
/// test event with real names. It's a request, not a lock: well-behaved search engines follow it, and anyone with the
/// link can still open the site.
/// A header rather than a robots.txt: that only stops a search engine reading a page, so it would never see the
/// request, and could still list the address if another site linked to it.
/// </summary>
public static class SearchEngines
{
    public const string Setting = "App:HideFromSearchEngines";
    public const string Header = "X-Robots-Tag";

    public static void UseSearchEngineSetting(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>(Setting))
        {
            return;
        }

        app.Use((context, next) =>
        {
            // Set as the response starts, because the error handler clears headers set earlier.
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[Header] = "noindex";
                return Task.CompletedTask;
            });
            return next(context);
        });
    }
}
