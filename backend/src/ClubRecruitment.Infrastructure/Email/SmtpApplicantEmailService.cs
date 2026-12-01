using System.Net;
using System.Net.Mail;
using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ClubRecruitment.Infrastructure.Email;

public sealed class SmtpEmailTransport(
    IConfiguration configuration,
    ILogger<SmtpEmailTransport> logger) : ISmtpTransport
{
    public async Task<EmailSendOutcome> SendRawEmailAsync(
        string recipientEmail,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        var smtpHost = configuration["Email:SmtpHost"];
        var fromAddress = configuration["Email:FromAddress"];

        if (string.IsNullOrWhiteSpace(smtpHost) || string.IsNullOrWhiteSpace(fromAddress))
        {
            return new EmailSendOutcome(false, "Email SMTP settings (Email__SmtpHost / Email__FromAddress) are not configured.");
        }

        try
        {
            var smtpPort = int.TryParse(configuration["Email:SmtpPort"], out var p) && p > 0 ? p : 587;
            var enableSsl = !bool.TryParse(configuration["Email:EnableSsl"], out var ssl) || ssl;
            var fromName = configuration["Email:FromName"] ?? "Club Recruitment";
            var username = configuration["Email:SmtpUsername"];
            var password = configuration["Email:SmtpPassword"];

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = enableSsl
            };

            if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password))
            {
                client.Credentials = new NetworkCredential(username, password);
            }

            using var message = new MailMessage
            {
                From = new MailAddress(fromAddress, fromName),
                Subject = subject,
                Body = body
            };
            message.To.Add(recipientEmail);

            await client.SendMailAsync(message, cancellationToken);
            return new EmailSendOutcome(true, null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SMTP email delivery failed for subject {Subject}", subject);
            return new EmailSendOutcome(false, ex.Message);
        }
    }
}

public sealed class TrackedApplicantEmailService(
    IAppDbContext dbContext,
    ISmtpTransport smtpTransport,
    string publicBaseUrl = "http://localhost:3000") : IApplicantEmailService
{
    private const string LookupUrlPlaceholder = "{{LOOKUP_URL}}";

    public Task<EmailSendOutcome> SendApplicationSubmittedAsync(
        Guid clubId,
        Guid applicationId,
        string recipientEmail,
        string applicantName,
        string clubName,
        string campaignTitle,
        string rawLookupToken,
        CancellationToken cancellationToken = default)
    {
        var subject = $"[{clubName}] Application Received - {campaignTitle}";
        var safeTemplate = $"""
            Hello {applicantName},

            We have received your application for {campaignTitle} ({clubName}).
            You can check your application status securely using your personal link:
            {LookupUrlPlaceholder}

            Best regards,
            {clubName} Recruitment Team
            """;

        return DispatchAndTrackAsync(
            clubId,
            applicationId,
            recipientEmail,
            subject,
            safeTemplate,
            rawLookupToken,
            EmailTemplateType.APPLICATION_CONFIRMATION,
            deduplicationKey: $"app-confirm:{applicationId}",
            cancellationToken);
    }

    public Task<EmailSendOutcome> SendRound1ResultAsync(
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
        CancellationToken cancellationToken = default)
    {
        var templateType = isPassed ? EmailTemplateType.INTERVIEW_INVITATION : EmailTemplateType.ROUND1_RESULT;
        var subject = isPassed
            ? $"[{clubName}] Round 1 Passed - Book Your Interview ({campaignTitle})"
            : $"[{clubName}] Round 1 Result - {campaignTitle}";

        var safeTemplate = isPassed
            ? $"""
              Hello {applicantName},

              Congratulations! You passed Round 1 (Screening) for {campaignTitle} ({clubName}).
              Please book your interview slot before {bookingDeadlineUtc:yyyy-MM-dd HH:mm} UTC via:
              {LookupUrlPlaceholder}

              Best regards,
              {clubName} Recruitment Team
              """
            : $"""
              Hello {applicantName},

              Thank you for applying to {campaignTitle} ({clubName}).
              After careful review, we regret to inform you that your application was not selected for Round 2.

              Best regards,
              {clubName} Recruitment Team
              """;

        return DispatchAndTrackAsync(
            clubId,
            applicationId,
            recipientEmail,
            subject,
            safeTemplate,
            isPassed ? rawLookupToken : null,
            templateType,
            deduplicationKey,
            cancellationToken);
    }

    public Task<EmailSendOutcome> SendBookingConfirmationAsync(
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
        CancellationToken cancellationToken = default)
    {
        var actionWord = isRescheduled ? "Rescheduled" : "Confirmed";
        var templateType = isRescheduled
            ? EmailTemplateType.BOOKING_RESCHEDULED
            : EmailTemplateType.BOOKING_CONFIRMATION;

        var subject = $"[{clubName}] Interview Slot {actionWord} - {campaignTitle}";
        var safeTemplate = $"""
            Hello {applicantName},

            Your interview slot for {campaignTitle} ({clubName}) has been {actionWord.ToLowerInvariant()}:
            - Time (UTC): {slotStartUtc:yyyy-MM-dd HH:mm} - {slotEndUtc:HH:mm} UTC
            - Mode: {mode}
            - Location / Link: {locationOrLink}

            Best regards,
            {clubName} Recruitment Team
            """;

        return DispatchAndTrackAsync(
            clubId,
            applicationId,
            recipientEmail,
            subject,
            safeTemplate,
            rawLookupToken: null,
            templateType,
            deduplicationKey,
            cancellationToken);
    }

    public Task<EmailSendOutcome> SendFinalResultAsync(
        Guid clubId,
        Guid applicationId,
        string recipientEmail,
        string applicantName,
        string clubName,
        string campaignTitle,
        bool isPassed,
        string deduplicationKey,
        CancellationToken cancellationToken = default)
    {
        var subject = $"[{clubName}] Final Recruitment Result - {campaignTitle}";
        var safeTemplate = isPassed
            ? $"""
              Hello {applicantName},

              Congratulations! Welcome to {clubName} ({campaignTitle})!

              Best regards,
              {clubName} Recruitment Team
              """
            : $"""
              Hello {applicantName},

              Thank you for attending the interview for {campaignTitle} ({clubName}).
              We regret to inform you that you were not selected in this recruitment round.

              Best regards,
              {clubName} Recruitment Team
              """;

        return DispatchAndTrackAsync(
            clubId,
            applicationId,
            recipientEmail,
            subject,
            safeTemplate,
            rawLookupToken: null,
            EmailTemplateType.FINAL_RESULT,
            deduplicationKey,
            cancellationToken);
    }

    public async Task<EmailSendOutcome> RetryStoredDeliveryAsync(
        Guid emailDeliveryId,
        CancellationToken cancellationToken = default)
    {
        var delivery = await dbContext.EmailDeliveries
            .FirstOrDefaultAsync(d => d.Id == emailDeliveryId, cancellationToken)
            ?? throw new NotFoundException("Email delivery record not found.", "EMAIL_DELIVERY_NOT_FOUND");

        if (delivery.Status == EmailDeliveryStatus.SENT)
        {
            return new EmailSendOutcome(true, null);
        }

        string? freshRawToken = null;
        if (delivery.SafeBodyTemplate.Contains(LookupUrlPlaceholder, StringComparison.Ordinal))
        {
            freshRawToken = ApplicationTokenHelper.GenerateRawToken();
            var tokenHash = ApplicationTokenHelper.ComputeSha256Hex(freshRawToken);
            dbContext.ApplicationAccessTokens.Add(new ApplicationAccessToken
            {
                Id = Guid.NewGuid(),
                ApplicationId = delivery.ApplicationId,
                TokenHash = tokenHash,
                ExpiresAtUtc = DateTime.UtcNow.AddDays(60)
            });
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var renderedBody = RenderBody(delivery.SafeBodyTemplate, freshRawToken);
        var outcome = await smtpTransport.SendRawEmailAsync(
            delivery.RecipientEmail,
            delivery.Subject,
            renderedBody,
            cancellationToken);

        var utcNow = DateTime.UtcNow;
        delivery.AttemptCount++;
        delivery.LastAttemptAtUtc = utcNow;

        if (outcome.Succeeded)
        {
            delivery.Status = EmailDeliveryStatus.SENT;
            delivery.SentAtUtc = utcNow;
            delivery.LastError = null;
        }
        else
        {
            delivery.Status = EmailDeliveryStatus.FAILED;
            delivery.LastError = outcome.ErrorMessage;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return outcome;
    }

    private async Task<EmailSendOutcome> DispatchAndTrackAsync(
        Guid clubId,
        Guid applicationId,
        string recipientEmail,
        string subject,
        string safeBodyTemplate,
        string? rawLookupToken,
        EmailTemplateType templateType,
        string deduplicationKey,
        CancellationToken cancellationToken)
    {
        var delivery = await dbContext.EmailDeliveries
            .FirstOrDefaultAsync(d => d.DeduplicationKey == deduplicationKey, cancellationToken);

        if (delivery is { Status: EmailDeliveryStatus.SENT })
        {
            return new EmailSendOutcome(true, null);
        }

        var utcNow = DateTime.UtcNow;
        if (delivery is null)
        {
            delivery = new EmailDelivery
            {
                Id = Guid.NewGuid(),
                ClubId = clubId,
                ApplicationId = applicationId,
                RecipientEmail = recipientEmail,
                Subject = subject,
                SafeBodyTemplate = safeBodyTemplate,
                TemplateType = templateType,
                Status = EmailDeliveryStatus.PENDING,
                DeduplicationKey = deduplicationKey,
                AttemptCount = 0
            };
            dbContext.EmailDeliveries.Add(delivery);
        }

        var renderedBody = RenderBody(safeBodyTemplate, rawLookupToken);
        EmailSendOutcome outcome;
        try
        {
            outcome = await smtpTransport.SendRawEmailAsync(recipientEmail, subject, renderedBody, cancellationToken);
        }
        catch (Exception ex)
        {
            outcome = new EmailSendOutcome(false, ex.Message);
        }

        delivery.AttemptCount++;
        delivery.LastAttemptAtUtc = utcNow;
        if (outcome.Succeeded)
        {
            delivery.Status = EmailDeliveryStatus.SENT;
            delivery.SentAtUtc = utcNow;
            delivery.LastError = null;
        }
        else
        {
            delivery.Status = EmailDeliveryStatus.FAILED;
            delivery.LastError = outcome.ErrorMessage;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return outcome;
    }

    private string RenderBody(string safeBodyTemplate, string? rawLookupToken)
    {
        if (!safeBodyTemplate.Contains(LookupUrlPlaceholder, StringComparison.Ordinal))
        {
            return safeBodyTemplate;
        }

        var trackingUrl = $"{publicBaseUrl.TrimEnd('/')}/application-status#token={rawLookupToken ?? string.Empty}";
        return safeBodyTemplate.Replace(LookupUrlPlaceholder, trackingUrl, StringComparison.Ordinal);
    }
}
