using GreenBelt.Api.Development;
using GreenBelt.Data;
using Microsoft.EntityFrameworkCore;

namespace GreenBelt.Api.Hosting;

/// <summary>Work done once as the app starts, before it takes requests.</summary>
public static class StartupTasks
{
    public static async Task RunAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var config = app.Configuration;

        // Database migrations. Production runs them here too, when Database:MigrateOnStartup is true: this app runs
        // as a single instance, so there's no race between copies of the app migrating at once, and a release can't
        // go live against a database it doesn't match. (A site running many instances would run them as a separate
        // deployment step instead, e.g. with an EF migrations bundle.)
        if (app.Environment.IsDevelopment() || config.GetValue<bool>("Database:MigrateOnStartup"))
        {
            await services.GetRequiredService<GreenBeltDbContext>().Database.MigrateAsync();
        }

        if (app.Environment.IsDevelopment())
        {
            await DevelopmentSeeder.SeedAsync(services); // invented sample data
        }

        await services.GetRequiredService<AdminBootstrap>().RunAsync(config["Bootstrap:AdminEmail"]);
    }
}
