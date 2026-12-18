using GreenBelt.Data;
using Microsoft.AspNetCore.Identity;

namespace GreenBelt.Api.Email;

/// <summary>
/// What ASP.NET Identity calls when it needs to email someone, e.g. from POST /api/auth/forgotPassword.
/// It only chooses the message; the transport decides how (or whether) it's sent.
/// </summary>
public class IdentityEmailSender(IEmailTransport transport, AccountEmails emails) : IEmailSender<AppUser>
{
    public Task SendPasswordResetCodeAsync(AppUser user, string email, string resetCode) =>
        transport.SendAsync(email, emails.PasswordReset(email, resetCode));

    // Identity's API endpoints send codes, not these links, and accounts are confirmed when an administrator
    // creates them. Implemented anyway, so nothing silently disappears if that changes.
    public Task SendPasswordResetLinkAsync(AppUser user, string email, string resetLink) =>
        transport.SendAsync(email, new EmailContent("Reset your Green Belt Relay password", $"<p><a href=\"{System.Net.WebUtility.HtmlEncode(resetLink)}\">Reset your password</a></p>", resetLink));

    public Task SendConfirmationLinkAsync(AppUser user, string email, string confirmationLink) =>
        transport.SendAsync(email, new EmailContent("Confirm your Green Belt Relay account", $"<p><a href=\"{System.Net.WebUtility.HtmlEncode(confirmationLink)}\">Confirm your account</a></p>", confirmationLink));
}
