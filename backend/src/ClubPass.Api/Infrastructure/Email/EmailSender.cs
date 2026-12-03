namespace ClubPass.Api.Infrastructure.Email;

/// <summary>The five automatic emails of the recruitment flow.</summary>
public enum EmailType
{
    /// <summary>T8: application received, with the status link.</summary>
    ApplicationReceived,
    /// <summary>T11: passed round 1, invited to pick an interview slot.</summary>
    InterviewInvitation,
    /// <summary>T11: did not pass round 1.</summary>
    ScreeningFailed,
    /// <summary>T14/T15: interview slot booked or changed.</summary>
    BookingConfirmed,
    /// <summary>T18: final (round 2) result.</summary>
    FinalResult
}

/// <param name="IdempotencyKey">
/// Same business event → same key (e.g. "application:{id}:received"), so a retry never sends twice.
/// Never put an access token in it: the key is logged and stored.
/// </param>
public sealed record EmailMessage(EmailType Type, string IdempotencyKey, string To, string Subject, string HtmlBody);

/// <summary>
/// Sends one email. Callers (T8, T11, T14, T15, T18) use only this signature; T19 swaps the implementation
/// for one that records EmailDelivery and calls the HTTP provider, without changing any caller.
/// </summary>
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
        logger.LogInformation("Email {Type} (not sent, no provider configured) key {IdempotencyKey} to {To}: {Subject}",
            message.Type, message.IdempotencyKey, message.To, message.Subject);
        return Task.CompletedTask;
    }
}
