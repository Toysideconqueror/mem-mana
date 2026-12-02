using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.AccessControl;

public sealed record UserAdminDto(
    Guid Id,
    string Email,
    string FullName,
    string? StudentCode,
    string? Phone,
    UserRole Role,
    Guid? ClubId,
    string? ClubName,
    DateTime CreatedAtUtc);
