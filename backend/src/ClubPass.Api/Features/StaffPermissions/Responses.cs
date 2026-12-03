namespace ClubPass.Api.Features.StaffPermissions;

/// <summary>One grant, active or revoked. Role: CLUB_MANAGER, RECRUITER, INTERVIEWER; status: ACTIVE, REVOKED.</summary>
public sealed record StaffPermissionResponse(
    Guid Id,
    Guid ClubId,
    string Email,
    StaffRole Role,
    PermissionStatus Status,
    string GrantedBy,
    DateTime GrantedAt,
    string? RevokedBy,
    DateTime? RevokedAt)
{
    public static StaffPermissionResponse From(ClubUserPermission permission) => new(
        permission.Id,
        permission.ClubId,
        permission.Email,
        permission.Role,
        permission.Status,
        permission.GrantedBy,
        permission.GrantedAt,
        permission.RevokedBy,
        permission.RevokedAt);
}
