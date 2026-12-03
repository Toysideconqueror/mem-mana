using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.EmailDeliveries;

namespace ClubRecruitment.Application.Common.Interfaces;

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
