using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Screening;

public sealed record ScreeningResultResponse(
    Guid Id,
    Guid ApplicationId,
    string ApplicantFullName,
    string StudentCode,
    Guid CampaignRoundId,
    RoundDecision Decision,
    string? InternalNote,
    Guid DecidedByUserId,
    DateTime DecidedAtUtc,
    bool IsPublished,
    DateTime? PublishedAtUtc,
    string? EmailNotificationError);

public sealed record PublishScreeningSummaryResponse(
    Guid CampaignId,
    int PublishedCount,
    int InvitedCount,
    int RejectedCount,
    int EmailSucceededCount,
    int EmailFailedCount);
