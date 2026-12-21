using Azure;
using Azure.Communication.Email;
using Microsoft.Extensions.Options;

namespace GreenBelt.Api.Email;

/// <summary>Sends an email. One implementation per environment; see AuthSetup for which is used where.</summary>
public interface IEmailTransport
{
    /// <summary>False when emails can't actually be sent, so callers can warn that a link won't arrive.</summary>
    bool CanSend { get; }

    Task SendAsync(string to, EmailContent content, CancellationToken ct = default);
}

/// <summary>"Email" in configuration: Azure Communication Services.</summary>
public class EmailOptions
{
    /// <summary>The Communication Services resource's connection string. A secret: an app setting in Azure, never in the repo.</summary>
    public string? ConnectionString { get; set; }

    /// <summary>The sender, e.g. DoNotReply@xxxxxxxx.azurecomm.net (from the resource's email domain).</summary>
    public string? SenderAddress { get; set; }

    /// <summary>
    /// Write emails, links and codes included, to the log instead of sending them. For a test copy of the site with
    /// no email service; anyone who can read the log could then take over an account, so never on the real site.
    /// </summary>
    public bool WriteToLog { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ConnectionString) && !string.IsNullOrWhiteSpace(SenderAddress);
}

/// <summary>Production: sends through Azure Communication Services Email.</summary>
public class AzureEmailTransport(IOptions<EmailOptions> options, ILogger<AzureEmailTransport> logger) : IEmailTransport
{
    readonly EmailClient client = new(options.Value.ConnectionString);

    public bool CanSend => true;

    public async Task SendAsync(string to, EmailContent content, CancellationToken ct = default)
    {
        var message = new EmailMessage(
            options.Value.SenderAddress,
            to,
            new Azure.Communication.Email.EmailContent(content.Subject) { Html = content.Html, PlainText = content.Text });

        // WaitUntil.Started: hand the message to the service and return. Delivery takes seconds, and nobody should
        // wait on it: the forgot-password endpoint answers the same way whether or not an email goes out.
        var operation = await client.SendAsync(WaitUntil.Started, message, ct);

        // Never log the content: it holds a reset link that would let anyone reading the logs into the account.
        logger.LogInformation("Email \"{Subject}\" queued (operation {OperationId})", content.Subject, operation.Id);
    }
}

/// <summary>
/// Development (or Email:WriteToLog): writes emails, links included, to the console, so the reset flow can be tried
/// locally. Never on the real site, where a reset link in the logs would let anyone with log access take over an account.
/// </summary>
public class LoggingEmailTransport(ILogger<LoggingEmailTransport> logger) : IEmailTransport
{
    public bool CanSend => true;

    public Task SendAsync(string to, EmailContent content, CancellationToken ct = default)
    {
        logger.LogInformation("[dev email] To {To}: {Subject}\n{Text}", to, content.Subject, content.Text);
        return Task.CompletedTask;
    }
}

/// <summary>Production without email settings: nothing is sent, and the log says so (without the content).</summary>
public class DisabledEmailTransport(ILogger<DisabledEmailTransport> logger) : IEmailTransport
{
    public bool CanSend => false;

    public Task SendAsync(string to, EmailContent content, CancellationToken ct = default)
    {
        logger.LogWarning("Email \"{Subject}\" not sent: email isn't set up (Email:ConnectionString and Email:SenderAddress).", content.Subject);
        return Task.CompletedTask;
    }
}
