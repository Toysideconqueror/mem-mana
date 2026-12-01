namespace ClubRecruitment.Application.Common.Interfaces;

public sealed record EmailSendOutcome(bool Succeeded, string? ErrorMessage);

public interface ISmtpTransport
{
    Task<EmailSendOutcome> SendRawEmailAsync(
        string recipientEmail,
        string subject,
        string body,
        CancellationToken cancellationToken = default);
}

public interface IApplicantEmailService
{
    Task<EmailSendOutcome> SendApplicationSubmittedAsync(
        Guid clubId,
        Guid applicationId,
        string recipientEmail,
        string applicantName,
        string clubName,
        string campaignTitle,
        string rawLookupToken,
        CancellationToken cancellationToken = default);

    Task<EmailSendOutcome> SendRound1ResultAsync(
        Guid clubId,
        Guid applicationId,
        string recipientEmail,
        string applicantName,
        string clubName,
        string campaignTitle,
        bool isPassed,
        DateTime? bookingDeadlineUtc,
        string rawLookupToken,
        string deduplicationKey,
        CancellationToken cancellationToken = default);

    Task<EmailSendOutcome> SendBookingConfirmationAsync(
        Guid clubId,
        Guid applicationId,
        string recipientEmail,
        string applicantName,
        string clubName,
        string campaignTitle,
        DateTime slotStartUtc,
        DateTime slotEndUtc,
        string mode,
        string locationOrLink,
        bool isRescheduled,
        string deduplicationKey,
        CancellationToken cancellationToken = default);

    Task<EmailSendOutcome> SendFinalResultAsync(
        Guid clubId,
        Guid applicationId,
        string recipientEmail,
        string applicantName,
        string clubName,
        string campaignTitle,
        bool isPassed,
        string deduplicationKey,
        CancellationToken cancellationToken = default);

    Task<EmailSendOutcome> RetryStoredDeliveryAsync(
        Guid emailDeliveryId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new EmailSendOutcome(false, "Retry not supported by this email implementation."));
}
