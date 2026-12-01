using ClubRecruitment.Application.DTOs.AccessControl;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IAccessControlService
{
    Task<ClubPermissionResponse> GrantClubPermissionAsync(GrantClubPermissionRequest request, CancellationToken cancellationToken = default);
    Task<ClubPermissionResponse> RevokeClubPermissionAsync(Guid permissionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ClubPermissionResponse>> GetClubPermissionsAsync(Guid clubId, CancellationToken cancellationToken = default);
}
