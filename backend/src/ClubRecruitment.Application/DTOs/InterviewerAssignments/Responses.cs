using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.InterviewerAssignments;

public sealed record InterviewerAssignmentResponse(
    Guid Id,
    Guid SlotId,
    Guid CampaignId,
    string ClubName,
    string CampaignTitle,
    DateTime SlotStartAtUtc,
    DateTime SlotEndAtUtc,
    InterviewMode Mode,
    string LocationOrLink,
    Guid InterviewerUserId,
    string InterviewerEmail,
    string InterviewerFullName,
    Guid? ApplicationId,
    bool IsActive,
    DateTime AssignedAtUtc);
