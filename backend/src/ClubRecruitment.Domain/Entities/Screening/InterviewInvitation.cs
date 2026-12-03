using ClubRecruitment.Domain.Entities.Applications;

namespace ClubRecruitment.Domain.Entities.Screening;

// Schema first (T11): Hưng's T14 booking only lets an application book while it has an ACTIVE invitation
// and BookingDeadline has not passed.

/// <summary>Stored and returned as ACTIVE, REVOKED.</summary>
public enum InvitationStatus
{
    Active,
    Revoked
}

/// <summary>
/// Created by T11 when a SCREENING PASS is published: the application may book an interview slot until
/// BookingDeadline. One per application (publishing again does not add another). Revoked, never deleted.
/// </summary>
public sealed class InterviewInvitation
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;

    /// <summary>The published SCREENING PASS this invitation comes from.</summary>
    public Guid RoundResultId { get; set; }
    public RoundResult RoundResult { get; set; } = null!;

    public DateTime BookingDeadline { get; set; }
    public InvitationStatus Status { get; set; } = InvitationStatus.Active;
    public required string CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? RevokedBy { get; set; }
    public DateTime? RevokedAt { get; set; }
}
