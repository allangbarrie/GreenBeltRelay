namespace GreenBelt.Api.Hosting;

/// <summary>Settings for the site as a whole ("App" in configuration).</summary>
public class AppOptions
{
    /// <summary>
    /// The address people use to reach the site, e.g. https://greenbeltrelay.azurewebsites.net. Links in emails point
    /// here. In development it's the Vite dev server, http://localhost:5173.
    /// </summary>
    public string PublicUrl { get; set; } = "";
}
