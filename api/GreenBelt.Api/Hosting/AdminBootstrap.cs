using System.Text;
using GreenBelt.Api.Email;
using GreenBelt.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace GreenBelt.Api.Hosting;

/// <summary>
/// Solves "who creates the first administrator?" in a brand-new database, where nobody can sign in yet.
///
/// Set Bootstrap:AdminEmail (an app setting). At startup, if no administrator exists, that address gets an
/// administrator account with no password, and an email with a link to choose one. No password ever sits in
/// configuration. Once there's an administrator this does nothing, so the setting can stay; if every administrator
/// is somehow removed, restarting the app brings this account back.
/// </summary>
public class AdminBootstrap(UserManager<AppUser> users, IEmailTransport email, AccountEmails emails, ILogger<AdminBootstrap> logger)
{
    public enum Outcome { NotConfigured, AdministratorExists, Created }

    public async Task<Outcome> RunAsync(string? adminEmail, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(adminEmail))
        {
            return Outcome.NotConfigured;
        }
        if ((await users.GetUsersInRoleAsync(Roles.Administrator)).Count > 0)
        {
            return Outcome.AdministratorExists;
        }

        adminEmail = adminEmail.Trim();
        var user = await users.FindByEmailAsync(adminEmail);
        if (user is null)
        {
            // EmailConfirmed: the address comes from whoever runs the site, and Identity only sends reset codes to
            // confirmed addresses.
            user = new AppUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true };
            Check(await users.CreateAsync(user)); // no password: one is chosen through the emailed link
        }
        Check(await users.AddToRoleAsync(user, Roles.Administrator));

        // The same kind of code POST /api/auth/forgotPassword sends, so the React app's reset page accepts it.
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        await email.SendAsync(adminEmail, emails.SetFirstPassword(adminEmail, code), ct);

        if (email.CanSend)
        {
            logger.LogWarning("Created the first administrator, {Email}, and emailed them a link to choose a password.", adminEmail);
        }
        else
        {
            logger.LogWarning(
                "Created the first administrator, {Email}, but email isn't set up, so no password link was sent. " +
                "Set up email, then use \"Forgot your password?\" on the sign-in page.", adminEmail);
        }
        return Outcome.Created;
    }

    static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("Couldn't create the first administrator: " +
                string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
