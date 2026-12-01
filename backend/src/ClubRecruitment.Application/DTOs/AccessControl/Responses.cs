using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.AccessControl;

public sealed record ClubPermissionResponse(
    Guid Id,
    Guid ClubId,
    Guid? UserId,
    string Email,
    string NormalizedEmail,
    ClubRole Role,
    ClubPermissionStatus Status,
    Guid GrantedByUserId,
    DateTime GrantedAtUtc,
    Guid? RevokedByUserId,
    DateTime? RevokedAtUtc);
