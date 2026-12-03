using ClubRecruitment.Domain.Entities.Assignments;
using ClubRecruitment.Domain.Entities.Slots;

namespace ClubRecruitment.Application.DTOs.Assignments;

/// <summary>Staff view of an assignment. Status: ACTIVE, CANCELLED.</summary>
public sealed record AssignmentResponse(
    Guid Id,
    Guid SlotId,
    Guid PermissionId,
    string InterviewerEmail,
    AssignmentStatus Status,
    string AssignedBy,
    DateTime AssignedAt,
    string? CancelledBy,
    DateTime? CancelledAt)
{
    public static AssignmentResponse From(InterviewAssignment a) => new(
        a.Id, a.SlotId, a.PermissionId, a.InterviewerEmail, a.Status, a.AssignedBy, a.AssignedAt, a.CancelledBy,
        a.CancelledAt);
}

/// <summary>GET /api/me/schedule: one interview the caller is assigned to. No applicant data.</summary>
public sealed record ScheduleItemResponse(
    Guid AssignmentId,
    Guid SlotId,
    DateTime StartAt,
    DateTime EndAt,
    SlotMode Mode,
    string? Location,
    string? MeetUrl,
    Guid CampaignId,
    string CampaignTitle,
    Guid ClubId,
    string ClubName);
