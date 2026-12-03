using System.Collections.Concurrent;
using ClubRecruitment.Application.Common.Interfaces;

namespace ClubRecruitment.IntegrationTests;

public sealed class RecordingEmailSender : IEmailSender
{
    public ConcurrentBag<EmailMessage> Sent { get; } = [];

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        Sent.Add(message);
        return Task.CompletedTask;
    }
}

public sealed class FailingEmailSender : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) =>
        throw new HttpRequestException("Email provider unavailable");
}
