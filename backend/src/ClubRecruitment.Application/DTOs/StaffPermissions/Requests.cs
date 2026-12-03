using ClubRecruitment.Domain.Entities.StaffPermissions;

namespace ClubRecruitment.Application.DTOs.StaffPermissions;

/// <summary>POST /api/admin/clubs/{clubId}/managers. The email is validated and normalized by the service.</summary>
public sealed record GrantManagerRequest(string? Email);

/// <summary>POST /api/clubs/{clubId}/staff. Role is exactly RECRUITER or INTERVIEWER.</summary>
public sealed record GrantStaffRequest(string? Email, string? Role);
