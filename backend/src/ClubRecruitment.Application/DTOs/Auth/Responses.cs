using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Auth;

public sealed record StaffClubRoleSummary(
    Guid ClubId,
    string ClubName,
    ClubRole Role);

public sealed record CurrentStaffResponse(
    Guid Id,
    string Email,
    string FullName,
    bool IsSystemAdmin,
    DateTime? LastLoginAtUtc,
    IReadOnlyList<StaffClubRoleSummary> ClubPermissions);

public sealed record GoogleLoginResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    CurrentStaffResponse User);
