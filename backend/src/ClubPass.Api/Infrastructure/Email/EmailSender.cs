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
/// <param name="ApplicationId">The application the email is about: T19 lists deliveries per club through it.</param>
public sealed record EmailMessage(EmailType Type, string IdempotencyKey, string To, string Subject, string HtmlBody,
    Guid? ApplicationId = null);

/// <summary>
/// Sends one email. Callers (T8, T11, T14, T15, T18) use only this signature; T19 swaps the implementation
/// for one that records EmailDelivery and calls the HTTP provider, without changing any caller.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>
/// The email provider call itself: Resend over HTTP in production, a log in development. Only the T19 delivery
/// tracker (EmailDeliveryService) calls it; features send through <see cref="IEmailSender"/>. Throws when the
/// provider refuses.
/// </summary>
public interface IEmailTransport
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>
/// Used until an HTTP email provider is configured (Render free blocks SMTP). Logs only type, key,
/// recipient and subject: bodies contain applicants' access links, and tokens must never reach the logs.
/// For local testing, Email:DevOutputDirectory (set in appsettings.Development.json only) also saves each
/// email as an .html file on the developer's machine, so the status link can be opened.
/// </summary>
public sealed class LoggingEmailTransport(ILogger<LoggingEmailTransport> logger, IConfiguration configuration,
    IHostEnvironment environment) : IEmailTransport
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        logger.LogInformation("Email {Type} (not sent, no provider configured) key {IdempotencyKey} to {To}: {Subject}",
            message.Type, message.IdempotencyKey, message.To, message.Subject);

        var directory = configuration["Email:DevOutputDirectory"];
        if (environment.IsDevelopment() && !string.IsNullOrWhiteSpace(directory))
        {
            var folder = Path.Combine(environment.ContentRootPath, directory);
            Directory.CreateDirectory(folder);
            var safeKey = string.Concat(message.IdempotencyKey.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
            await File.WriteAllTextAsync(Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMddHHmmss}_{safeKey}.html"),
                $"<p>To: {System.Net.WebUtility.HtmlEncode(message.To)}<br>Subject: {System.Net.WebUtility.HtmlEncode(message.Subject)}</p><hr>{message.HtmlBody}",
                cancellationToken);
        }
    }
}
