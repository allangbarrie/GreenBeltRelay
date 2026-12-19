using System.Net;
using GreenBelt.Api.Hosting;
using Microsoft.Extensions.Options;

namespace GreenBelt.Api.Email;

/// <summary>An email ready to send: a subject, and the same message as HTML and plain text.</summary>
public record EmailContent(string Subject, string Html, string Text);

/// <summary>
/// Writes the emails the site sends about accounts. Kept apart from sending, so the wording and links can be tested
/// without an email service, and the same text goes out however it's sent.
/// </summary>
public class AccountEmails(IOptions<AppOptions> app)
{
    string BaseUrl => app.Value.PublicUrl.TrimEnd('/');

    /// <summary>
    /// The React app's reset page, with the email and the reset code from Identity filled in. The code is already
    /// URL-safe (base64url), but both are escaped anyway.
    /// </summary>
    public string ResetLink(string email, string code) =>
        $"{BaseUrl}/reset-password?email={Uri.EscapeDataString(email)}&code={Uri.EscapeDataString(code)}";

    public EmailContent PasswordReset(string email, string code) =>
        Build(
            "Reset your Green Belt Relay password",
            "Someone asked to reset the password for your Green Belt Relay account.",
            "Choose a new password",
            ResetLink(email, code),
            "If that wasn't you, ignore this email: your password hasn't changed. The link works once, for 48 hours.");

    /// <summary>Sent to the first administrator, whose account is created without a password.</summary>
    public EmailContent SetFirstPassword(string email, string code) =>
        Build(
            "Your Green Belt Relay administrator account",
            "An administrator account has been created for you on the Green Belt Relay site.",
            "Choose your password",
            ResetLink(email, code),
            "The link works once, for 48 hours. If it has expired, use \"Forgot your password?\" on the sign-in page.");

    /// <summary>Sent when an administrator invites a captain whose account was added from a team list.</summary>
    public EmailContent CaptainInvite(string email, string code, IReadOnlyList<string> teams) =>
        Build(
            "Your Green Belt Relay captain's account",
            teams.Count == 0
                ? "A team captain's account has been created for you on the Green Belt Relay site."
                : $"A team captain's account has been created for you on the Green Belt Relay site, for {JoinNames(teams)}. "
                  + "Once you've chosen a password you can add your runners and their race numbers.",
            "Choose your password",
            ResetLink(email, code),
            "The link works once, for 48 hours. If it has expired, use \"Forgot your password?\" on the sign-in page.");

    /// <summary>The second step of an administrator's sign-in: a short code, typed on the sign-in page.</summary>
    public EmailContent SignInCode(string code)
    {
        const string subject = "Your Green Belt Relay sign-in code";
        var intro = "Enter this code on the sign-in page to finish signing in:";
        const string footer = "The code works for a few minutes. If you didn't try to sign in, someone may know your password: "
            + "change it with \"Forgot your password?\" on the sign-in page.";
        var html = $"""
            <p>{WebUtility.HtmlEncode(intro)}</p>
            <p style="font-size:28px;font-weight:bold;letter-spacing:4px">{WebUtility.HtmlEncode(code)}</p>
            <p>{WebUtility.HtmlEncode(footer)}</p>
            """;
        return new EmailContent(subject, html, $"{intro}\n\n{code}\n\n{footer}\n");
    }

    static string JoinNames(IReadOnlyList<string> names) =>
        names.Count == 1 ? names[0] : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";

    static EmailContent Build(string subject, string intro, string action, string link, string footer)
    {
        // Everything put into the HTML is encoded, so nothing in an address or code can change the markup.
        var html = $"""
            <p>{WebUtility.HtmlEncode(intro)}</p>
            <p><a href="{WebUtility.HtmlEncode(link)}">{WebUtility.HtmlEncode(action)}</a></p>
            <p>{WebUtility.HtmlEncode(footer)}</p>
            """;
        var text = $"{intro}\n\n{action}: {link}\n\n{footer}\n";
        return new EmailContent(subject, html, text);
    }
}
