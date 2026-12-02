using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.InterviewerAssignments;

public sealed record AssignmentDto(
    Guid Id,
    Guid InterviewSlotId,
    Guid InterviewerId,
    string InterviewerName,
    string InterviewerEmail);

public sealed record SlotApplicantDto(
    Guid ApplicationId,
    Guid ApplicantId,
    string ApplicantName,
    string ApplicantEmail,
    string? StudentCode,
    string Motivation,
    string? PortfolioUrl,
    ApplicationStatus Status,
    bool HasMyEvaluation);

public sealed record AssignedSlotDto(
    Guid SlotId,
    Guid CampaignId,
    string CampaignTitle,
    int RoundNumber,
    DateTime StartTimeUtc,
    DateTime EndTimeUtc,
    string Location,
    int Capacity,
    int BookedCount,
    IReadOnlyList<SlotApplicantDto> Applicants);
