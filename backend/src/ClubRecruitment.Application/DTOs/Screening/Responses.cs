using ClubRecruitment.Domain.Entities.Screening;

namespace ClubRecruitment.Application.DTOs.Screening;

/// <summary>Staff view of an application's SCREENING result (the note is never shown to applicants).</summary>
public sealed record ScreeningResultResponse(
    Guid ApplicationId,
    RoundDecision Decision,
    string? Note,
    string? DecidedBy,
    DateTime? DecidedAt,
    bool IsPublished,
    DateTime? PublishedAt);

/// <summary>What this publish call changed. Calling it again publishes nothing new and sends no email.</summary>
public sealed record ScreeningPublishResponse(int PublishedCount, int PassCount, int FailCount, int InvitationCount);
