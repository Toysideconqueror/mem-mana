using ClubRecruitment.Domain.Entities.Slots;
using ClubRecruitment.Domain.Entities.StaffPermissions;

namespace ClubRecruitment.Domain.Entities.Assignments;

// Schema first (T13): Hưng's T16/T17 (evaluations) and the T8 interviewer filter read these rows.

/// <summary>Stored and returned as ACTIVE, CANCELLED.</summary>
public enum AssignmentStatus
{
    Active,
    Cancelled
}

/// <summary>
/// An INTERVIEWER assigned to an interview slot, through their club permission. Email is copied from the
/// permission so time conflicts are checked per person across clubs. Never deleted: cancel sets CANCELLED.
/// </summary>
public sealed class InterviewAssignment
{
    public Guid Id { get; set; }
    public Guid SlotId { get; set; }
    public InterviewSlot Slot { get; set; } = null!;
    public Guid PermissionId { get; set; }
    public ClubUserPermission Permission { get; set; } = null!;

    /// <summary>Normalized email of the interviewer (same as the permission's).</summary>
    public required string InterviewerEmail { get; set; }

    public AssignmentStatus Status { get; set; } = AssignmentStatus.Active;
    public required string AssignedBy { get; set; }
    public DateTime AssignedAt { get; set; }
    public string? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
}
