using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.AccessControl;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class AccessControlService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IAccessControlService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public async Task<IReadOnlyList<UserAdminDto>> ListUsersAsync(
        CancellationToken cancellationToken = default)
    {
        var users = await _dbContext.Users.AsNoTracking().Include(u => u.Club)
            .OrderBy(u => u.CreatedAtUtc).ThenBy(u => u.Email)
            .ToListAsync(cancellationToken);
        return users.Select(ToDto).ToList();
    }

    public async Task<UserAdminDto> AssignRoleAsync(
        Guid userId, AssignUserRoleRequest request, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.Role))
        {
            throw new BadRequestException("Unknown role.");
        }

        var user = await _dbContext.Users.Include(u => u.Club)
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        if (userId == _currentUser.UserId && request.Role != UserRole.Admin)
        {
            throw new BadRequestException("Admins cannot remove their own Admin role.");
        }

        if (request.Role is UserRole.ClubManager or UserRole.Interviewer)
        {
            if (request.ClubId is not { } clubId)
            {
                throw new BadRequestException("ClubId is required for ClubManager and Interviewer roles.");
            }

            user.Club = await _dbContext.Clubs.SingleOrDefaultAsync(c => c.Id == clubId, cancellationToken)
                ?? throw new NotFoundException("Club not found.");
            user.ClubId = clubId;
        }
        else
        {
            user.Club = null;
            user.ClubId = null;
        }

        user.Role = request.Role;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToDto(user);
    }

    private static UserAdminDto ToDto(User user) => new(
        user.Id, user.Email, user.FullName, user.StudentCode, user.Phone,
        user.Role, user.ClubId, user.Club?.Name, user.CreatedAtUtc);
}
