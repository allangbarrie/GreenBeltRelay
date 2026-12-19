using Microsoft.Net.Http.Headers;

namespace GreenBelt.Api.Hosting;

/// <summary>
/// In production the API also serves the React app: the deploy copies the built files (web/dist) into wwwroot.
/// One address for the site and the API means the sign-in cookie can stay SameSite=Strict, there's no CORS to
/// configure, and the live-updates WebSocket goes to the same host. In development, Vite serves the React app
/// instead and wwwroot is empty, so none of this has any effect.
/// </summary>
public static class SpaHosting
{
    static readonly StaticFileOptions Files = new()
    {
        OnPrepareResponse = context =>
        {
            var headers = context.Context.Response.Headers;
            if (context.File.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
                || context.File.Name is "sw.js" or "manifest.webmanifest")
            {
                // index.html names the current build's files: always check for a newer one. The same goes for the
                // service worker (a stale one would keep serving an old app) and the install manifest.
                headers[HeaderNames.CacheControl] = "no-cache";
            }
            else if (context.Context.Request.Path.StartsWithSegments("/assets"))
            {
                // Vite puts a hash of the contents in these names (index-3fa8c1.js), so a name never changes meaning:
                // browsers can keep them for a year. A new build has new names.
                headers[HeaderNames.CacheControl] = "public, max-age=31536000, immutable";
            }
        },
    };

    /// <summary>Serves files from wwwroot. Goes before authentication: the app's files are public.</summary>
    public static IApplicationBuilder UseSpaFiles(this IApplicationBuilder app) => app.UseStaticFiles(Files);

    /// <summary>
    /// Any other address that isn't a file gets index.html, and React Router shows the right page, so a bookmark or
    /// a refresh on /leaderboard works. Unknown /api addresses and missing files get a 404 instead of the page, so a
    /// mistyped API call fails clearly rather than returning HTML.
    /// </summary>
    public static void MapSpaFallback(this IEndpointRouteBuilder app)
    {
        app.MapFallback("/api/{**path}", () => TypedResults.NotFound()).AllowAnonymous().ExcludeFromDescription();
        // A file that isn't there (e.g. an old build's script) is a 404. Without this, no endpoint would match and the
        // "sign in everywhere" fallback policy would answer 401, which wrongly suggests signing in would help.
        app.MapFallback("{*path:file}", () => TypedResults.NotFound()).AllowAnonymous().ExcludeFromDescription();
        app.MapFallbackToFile("index.html", Files).AllowAnonymous();
    }
}
