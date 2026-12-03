using ClubRecruitment.Domain.Entities.StaffPermissions;

namespace ClubRecruitment.Application.DTOs.Staff;

/// <summary>GET /api/me: who is signed in and what they may manage.</summary>
public sealed record MeResponse(
    Guid Id,
    string Email,
    string? Name,
    bool IsSystemAdmin,
    IReadOnlyList<MeClubResponse> Clubs);

/// <summary>A club the staff member has active permissions in; roles: CLUB_MANAGER, RECRUITER, INTERVIEWER.</summary>
public sealed record MeClubResponse(Guid ClubId, string Name, IReadOnlyList<StaffRole> Roles);
