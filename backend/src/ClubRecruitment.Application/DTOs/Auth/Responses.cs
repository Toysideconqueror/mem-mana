using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Auth;

public sealed record UserSummaryDto(
    Guid Id,
    string Email,
    string FullName,
    string? StudentCode,
    string? Phone,
    UserRole Role,
    Guid? ClubId,
    string? ClubName);

public sealed record AuthResponse(
    string AccessToken,
    UserSummaryDto User);
