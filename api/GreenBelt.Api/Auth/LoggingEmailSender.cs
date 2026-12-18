using GreenBelt.Data;
using Microsoft.AspNetCore.Identity;

namespace GreenBelt.Api.Auth;

/// <summary>
/// Development stand-in for a real email service: writes password-reset codes to the console log
/// so the forgot-password flow can be tried locally. Registered only in Development, because
/// reset codes in production logs would let anyone with log access take over an account.
/// A real sender (e.g. Azure Communication Services) replaces this in phase 6.
/// </summary>
public class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender<AppUser>
{
    public Task SendConfirmationLinkAsync(AppUser user, string email, string confirmationLink)
    {
        logger.LogInformation("[dev email] Confirm account for {Email}: {Link}", email, confirmationLink);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetLinkAsync(AppUser user, string email, string resetLink)
    {
        logger.LogInformation("[dev email] Password reset link for {Email}: {Link}", email, resetLink);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetCodeAsync(AppUser user, string email, string resetCode)
    {
        logger.LogInformation("[dev email] Password reset code for {Email}: {Code}", email, resetCode);
        return Task.CompletedTask;
    }
}
