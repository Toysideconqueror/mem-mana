using ClubRecruitment.Domain.Entities.Clubs;

namespace ClubRecruitment.Domain.Entities.StaffPermissions;

// Schema first (T4): Hưng's T5 sign-in and /api/me read this table. The grant/revoke API is the next PR.

/// <summary>Club-scoped staff role, stored and returned as CLUB_MANAGER, RECRUITER, INTERVIEWER.</summary>
public enum StaffRole
{
    ClubManager,
    Recruiter,
    Interviewer
}

public enum PermissionStatus
{
    Active,
    Revoked
}

/// <summary>
/// One role of one Gmail address in one club. Keyed by email, not by account: a staff member is granted
/// before their first sign-in creates the account. Revoking keeps the row (audit), it is never deleted.
/// </summary>
public sealed class ClubUserPermission
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public Club Club { get; set; } = null!;

    /// <summary>Normalized (trimmed, lowercase ASCII) Gmail address, the same form as the JWT email claim.</summary>
    public required string Email { get; set; }

    public StaffRole Role { get; set; }
    public PermissionStatus Status { get; set; } = PermissionStatus.Active;
    public required string GrantedBy { get; set; }
    public DateTime GrantedAt { get; set; }
    public string? RevokedBy { get; set; }
    public DateTime? RevokedAt { get; set; }
}
