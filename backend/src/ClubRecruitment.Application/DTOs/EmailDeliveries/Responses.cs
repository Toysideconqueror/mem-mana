using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.EmailDeliveries;

public sealed record EmailDeliveryResponse(
    Guid Id,
    Guid ClubId,
    Guid ApplicationId,
    string RecipientEmail,
    string Subject,
    EmailTemplateType TemplateType,
    EmailDeliveryStatus Status,
    int AttemptCount,
    DateTime? LastAttemptAtUtc,
    DateTime? SentAtUtc,
    string? LastError);
