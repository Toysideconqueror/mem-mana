namespace ClubPass.Api.Infrastructure.Email;

public sealed record EmailMessage(string To, string Subject, string HtmlBody);

/// <summary>Sends one email. T19 records every send in EmailDelivery and plugs in the HTTP provider.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>
/// Used until an HTTP email provider is configured (Render free blocks SMTP). Logs only the recipient
/// and subject: bodies contain applicants' access links, and tokens must never reach the logs.
/// </summary>
public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        logger.LogInformation("Email (not sent, no provider configured) to {To}: {Subject}", message.To, message.Subject);
        return Task.CompletedTask;
    }
}
