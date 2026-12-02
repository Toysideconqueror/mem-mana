using ClubRecruitment.Application.DTOs.AccessControl;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IAccessControlService
{
    Task<IReadOnlyList<UserAdminDto>> ListUsersAsync(CancellationToken cancellationToken = default);
    Task<UserAdminDto> AssignRoleAsync(Guid userId, AssignUserRoleRequest request, CancellationToken cancellationToken = default);
}
