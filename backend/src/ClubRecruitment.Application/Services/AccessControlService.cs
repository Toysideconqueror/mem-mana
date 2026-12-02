using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.AccessControl;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class AccessControlService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IAccessControlService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public Task<IReadOnlyList<UserAdminDto>> ListUsersAsync(CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");

    public Task<UserAdminDto> AssignRoleAsync(Guid userId, AssignUserRoleRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");
}
