using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Common.Utilities;

public static class StaffPermissionGuard
{
    public static string NormalizeEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new BadRequestException("Email is required.", "EMAIL_REQUIRED");
        }

        return email.Trim().ToUpperInvariant();
    }

    public static async Task<AppUser> RequireActiveStaffAsync(
        IAppDbContext dbContext,
        ICurrentUserContext currentUserContext,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUserContext.UserId
            ?? throw new UnauthorizedException("Authentication is required.", "UNAUTHENTICATED");

        var user = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException("Staff account was not found.", "STAFF_NOT_FOUND");

        if (!user.IsActive)
        {
            throw new ForbiddenException("Staff account is inactive.", "STAFF_ACCOUNT_INACTIVE");
        }

        if (!user.IsSystemAdmin)
        {
            var normalizedEmail = user.NormalizedEmail ?? NormalizeEmail(user.Email ?? string.Empty);
            var hasAnyActiveClubPermission = await dbContext.ClubUserPermissions
                .AsNoTracking()
                .AnyAsync(
                    p => p.Status == ClubPermissionStatus.ACTIVE
                        && (p.UserId == user.Id || p.NormalizedEmail == normalizedEmail),
                    cancellationToken);

            if (!hasAnyActiveClubPermission)
            {
                throw new ForbiddenException("Staff permissions have been revoked or not granted.", "STAFF_PERMISSION_REVOKED");
            }
        }

        return user;
    }

    public static async Task<AppUser> RequireSystemAdminAsync(
        IAppDbContext dbContext,
        ICurrentUserContext currentUserContext,
        CancellationToken cancellationToken = default)
    {
        var user = await RequireActiveStaffAsync(dbContext, currentUserContext, cancellationToken);
        if (!user.IsSystemAdmin)
        {
            throw new ForbiddenException("System administrator permission is required.", "SYSTEM_ADMIN_REQUIRED");
        }

        return user;
    }

    public static async Task<IReadOnlyList<ClubRole>> GetActiveClubRolesAsync(
        IAppDbContext dbContext,
        AppUser user,
        Guid clubId,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = user.NormalizedEmail ?? NormalizeEmail(user.Email ?? string.Empty);

        return await dbContext.ClubUserPermissions
            .AsNoTracking()
            .Where(p => p.ClubId == clubId
                && p.Status == ClubPermissionStatus.ACTIVE
                && (p.UserId == user.Id || p.NormalizedEmail == normalizedEmail))
            .Select(p => p.Role)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public static async Task<AppUser> RequireClubRoleAsync(
        IAppDbContext dbContext,
        ICurrentUserContext currentUserContext,
        Guid clubId,
        IReadOnlyCollection<ClubRole> allowedRoles,
        CancellationToken cancellationToken = default)
    {
        var user = await RequireActiveStaffAsync(dbContext, currentUserContext, cancellationToken);
        if (user.IsSystemAdmin)
        {
            return user;
        }

        var activeRoles = await GetActiveClubRolesAsync(dbContext, user, clubId, cancellationToken);
        if (!activeRoles.Any(allowedRoles.Contains))
        {
            throw new ForbiddenException("You do not have permission for this club operation.", "CLUB_PERMISSION_DENIED");
        }

        return user;
    }

    public static async Task<IReadOnlyList<Guid>> GetAccessibleClubIdsAsync(
        IAppDbContext dbContext,
        AppUser user,
        CancellationToken cancellationToken = default)
    {
        if (user.IsSystemAdmin)
        {
            return await dbContext.Clubs.AsNoTracking().Select(c => c.Id).ToListAsync(cancellationToken);
        }

        var normalizedEmail = user.NormalizedEmail ?? NormalizeEmail(user.Email ?? string.Empty);

        return await dbContext.ClubUserPermissions
            .AsNoTracking()
            .Where(p => p.Status == ClubPermissionStatus.ACTIVE
                && (p.UserId == user.Id || p.NormalizedEmail == normalizedEmail))
            .Select(p => p.ClubId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }
}
