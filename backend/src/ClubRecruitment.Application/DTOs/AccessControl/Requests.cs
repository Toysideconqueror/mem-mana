using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.AccessControl;

public sealed record AssignUserRoleRequest(
    UserRole Role,
    Guid? ClubId);
