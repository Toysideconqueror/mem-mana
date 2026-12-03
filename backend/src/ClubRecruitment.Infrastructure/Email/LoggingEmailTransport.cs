using System.Net;
using ClubRecruitment.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ClubRecruitment.Infrastructure.Email;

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
                $"<p>To: {WebUtility.HtmlEncode(message.To)}<br>" +
                $"Subject: {WebUtility.HtmlEncode(message.Subject)}</p><hr>{message.HtmlBody}",
                cancellationToken);
        }
    }
}
