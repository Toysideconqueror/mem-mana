using ClubRecruitment.Domain.Entities.EmailDeliveries;

namespace ClubRecruitment.Application.DTOs.EmailDeliveries;

/// <summary>Staff log of one automatic email. Never includes the body (it can hold a private status link).</summary>
public sealed record EmailDeliveryResponse(
    Guid Id,
    EmailType Type,
    string IdempotencyKey,
    string ToEmail,
    string Subject,
    EmailDeliveryStatus Status,
    int AttemptCount,
    string? LastError,
    Guid? ApplicationId,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? SentAt);
